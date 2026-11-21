using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// Cena de cuidado do parceiro: um V-Pet em 3D e AR.
/// - Toque no chão para chamar o Digimon (no AR, ele aparece no chão de verdade; sem AR, num chão virtual).
/// - Alimentar (escolhe uma comida da Bag; o aviso diz quanto cada barra subiu), Treinar (minigame), Limpar e carinho tocando nele. Ele dorme sozinho das 23h às 8h.
/// - Barras de Fome, Energia, Humor e Amizade. Tudo fica salvo no perfil.
/// Aberta ao tocar na foto do parceiro na HUD do mapa.
/// </summary>
[DefaultExecutionOrder(-1000)] // o Awake desliga o AR antes da sessão de AR ligar
public class CenaCuidado : MonoBehaviour
{
    private bool _semAR; // cenário 3D comum (Settings: AR Care desligado)

    private void Awake()
    {
        _semAR = !PerfilJogador.Atual.cuidadoAR;
        if (_semAR) DesligarAR();
    }

    [Tooltip("Altura (metros) de um Digimon Rookie no AR. Os outros estágios são proporcionais.")]
    [SerializeField] private float alturaRookieMetros = 0.4f;

    private PerfilJogador _perfil;
    private DigimonSalvo _parceiro;
    private DigimonBase _ficha;
    private Camera _cam;
    private DigimonVirtual _pet;
    private float _inicio;
    private readonly List<GameObject> _cocos = new List<GameObject>();

    // UI
    private RectTransform _raiz;
    private TMP_Text _dica, _titulo, _amizadeTxt, _rotuloComida;
    private readonly Dictionary<string, (RectTransform fundo, RectTransform cheio, TMP_Text valor)> _barras =
        new Dictionary<string, (RectTransform, RectTransform, TMP_Text)>();
    private RectTransform _balao;
    private TMP_Text _balaoTexto;
    private Image _balaoIcone;
    private float _fimBalao;
    private float _proximoSalvar;
    private TreinoMinigame _treino;

    /// <summary>Onde o Tamer (a câmera) está, no chão.</summary>
    public Vector3 PosicaoTamer
    {
        get
        {
            var p = _cam != null ? _cam.transform.position : Vector3.zero;
            if (_pet != null) p.y = _pet.transform.position.y;
            return p;
        }
    }

    /// <summary>A música do mapa (Map_Scene toca o mesmo arquivo pelo AudioSource do Canvas).</summary>
    public const string MusicaMapa = "Musica/file_city";

    private void Start()
    {
        _inicio = Time.time;
        Sons.Musica(MusicaMapa, 0.5f); // a mesma música do mapa (File City)
        _cam = Camera.main;
        _perfil = PerfilJogador.Atual;
        _parceiro = _perfil.Parceiro;
        _ficha = _parceiro?.Ficha;
        CuidadoDigimon.Atualizar(_parceiro);
        TelaSettings.AplicarSom();
        MontarUI();
        if (_ficha == null) { _dica.text = "No partner chosen."; return; }
        StartCoroutine(TutorialCuidado());
        if (_semAR) { MontarCenarioSemAR(); return; }
        _dica.text = $"Point at the ground and tap to call {Nome}.";
        StartCoroutine(VerificarAR());
    }

    private string Nome => _ficha != null ? _ficha.Name.Trim() : "Digimon";

    // ------------------------------------------------------------ Sem AR (cenário 3D)

    /// <summary>Desliga a sessão de AR, a imagem da câmera e o rastreio do celular (a câmera fica parada).</summary>
    private static void DesligarAR()
    {
        foreach (var s in FindObjectsByType<ARSession>(FindObjectsInactive.Include, FindObjectsSortMode.None)) s.enabled = false;
        foreach (var b in FindObjectsByType<Behaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b == null) continue;
            var nome = b.GetType().Name;
            if (nome.Contains("TrackedPoseDriver") || nome.StartsWith("ARCamera") || nome.Contains("MeshManager") ||
                nome.Contains("OcclusionManager") || nome.Contains("ARMesh"))
                b.enabled = false;
        }
    }

    /// <summary>Monta o cenário no visual do mapa, coloca o Digimon no meio e a câmera olhando para ele.</summary>
    private void MontarCenarioSemAR()
    {
        _cam.transform.SetPositionAndRotation(new Vector3(0f, 0.85f, -2.0f), Quaternion.identity);
        _cam.transform.LookAt(new Vector3(0f, 0.22f, 0.2f));
        _cam.fieldOfView = 40f;
        _cam.nearClipPlane = 0.05f;
        CenarioDigital.Ambiente(_cam, 3f, 10f);
        CenarioDigital.Chao(Vector3.zero, 1.9f, 3f, new Vector2(12f, 12f));
        CenarioDigital.Particulas(Vector3.zero, 2.5f, 0.5f);
        _cameraFixa = true;
        Colocar(Vector3.zero);
        _dica.text = $"Tap {Nome} to pet it. Tap the ground to call it.";
    }

    /// <summary>Primeira vez na área de cuidado: o Jijimon explica as necessidades e a digivolução.</summary>
    private IEnumerator TutorialCuidado()
    {
        yield return new WaitForSeconds(_semAR ? 0.8f : 3f);
        while (_treino != null || TelaFigma.AlgumaAberta) yield return null;
        Tutoriais.Mostrar("cuidado");
    }

    /// <summary>Sem AR (editor ou aparelho sem suporte): monta um chão virtual e coloca o Digimon na frente.</summary>
    private IEnumerator VerificarAR()
    {
        yield return new WaitForSeconds(2.5f);
        var semAR = ARSession.state == ARSessionState.Unsupported || ARSession.state == ARSessionState.None ||
                    ARSession.state == ARSessionState.NeedsInstall;
#if UNITY_EDITOR
        semAR = semAR || ARSession.state < ARSessionState.SessionTracking;
#endif
        if (!semAR || _pet != null) yield break;
        var frente = Vector3.ProjectOnPlane(_cam.transform.forward, Vector3.up);
        if (frente.sqrMagnitude < 1e-4f) frente = Vector3.forward;
        var chao = _cam.transform.position + frente.normalized * 1.3f;
        chao.y = _cam.transform.position.y - 0.9f;
        ChaoVirtual(chao);
        // Sem AR a câmera não se move sozinha: o Colocar enquadra o Digimon.
        _cameraFixa = true;
        Colocar(chao);
    }

    // ------------------------------------------------------------ Enquadramento (sem AR)

    /// <summary>Sem AR: a câmera é nossa e enquadra o Digimon pelo tamanho dele.</summary>
    private bool _cameraFixa;
    /// <summary>Quanto da tela o Digimon ocupa: a faixa livre entre os painéis de cima e os botões de baixo.</summary>
    private const float FracaoAltura = 0.4f, FracaoLargura = 0.7f, DistanciaMinima = 2.3f;

    /// <summary>
    /// Afasta e mira a câmera para o Digimon inteiro caber na faixa livre do meio da tela (os grandes não ficam mais
    /// cortados nem atrás dos painéis). Mantém o lado de onde a câmera olha e uma vista um pouco de cima.
    /// </summary>
    private void Enquadrar()
    {
        if (_pet == null || _cam == null) return;
        var b = DigimonVisual.LimitesDaPose(_pet.gameObject, out var ok);
        if (!ok) return;
        var altura = Mathf.Max(b.size.y, 0.05f);
        var largura = Mathf.Max(Mathf.Max(b.size.x, b.size.z), 0.05f);
        var vfov = _cam.fieldOfView * Mathf.Deg2Rad;
        var hfov = 2f * Mathf.Atan(Mathf.Tan(vfov / 2f) * _cam.aspect);
        var dAltura = altura / FracaoAltura / (2f * Mathf.Tan(vfov / 2f));
        var dLargura = largura / FracaoLargura / (2f * Mathf.Tan(hfov / 2f));
        // Nunca mais perto que a vista antiga (~2,3 m): os pequenos ficam como eram, só os grandes afastam a câmera.
        var distancia = Mathf.Max(Mathf.Max(dAltura, dLargura) + largura * 0.5f, DistanciaMinima);

        var alvo = b.center;
        var deLado = _cam.transform.position - alvo;
        deLado.y = 0f;
        if (deLado.sqrMagnitude < 1e-4f) deLado = Vector3.back;
        var direcao = (deLado.normalized + Vector3.up * 0.32f).normalized; // de frente, um pouco de cima
        _cam.transform.position = alvo + direcao * distancia;
        _cam.transform.LookAt(alvo);
        _cam.nearClipPlane = Mathf.Min(0.05f, distancia * 0.05f);
        _cam.farClipPlane = Mathf.Max(_cam.farClipPlane, distancia * 6f);
    }

    private void ChaoVirtual(Vector3 centro)
    {
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = new Color(0.55f, 0.82f, 1f);
        var disco = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disco.name = "ChaoVirtual";
        disco.transform.position = centro - Vector3.up * 0.01f;
        disco.transform.localScale = new Vector3(4f, 0.01f, 4f);
        disco.GetComponent<Renderer>().material = Formas.MaterialSemLuz(new Color(0.47f, 0.85f, 0.55f));
    }

    // ------------------------------------------------------------ Colocar o Digimon

    private void Colocar(Vector3 chao)
    {
        var go = Instantiate(_ficha.Prefab);
        go.name = Nome + "_Cuidado";
        foreach (var c in go.GetComponents<WildDigimon>()) Destroy(c);
        foreach (var c in go.GetComponents<DigimonMapa>()) Destroy(c);
        foreach (var c in go.GetComponents<MapDigimon>()) Destroy(c);
        foreach (var c in go.GetComponents<CriaturaArena>()) Destroy(c);
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        var colisorNovo = go.GetComponentInChildren<Collider>() == null ? go.AddComponent<CapsuleCollider>() : null;
        // Modelo com os limites da malha errados no arquivo (zerados no Yokomon, deslocados no Agumon Black): sem isso
        // ele some e volta conforme a câmera do AR mexe. Só um Digimon na cena, então calcular sempre é barato.
        foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>()) s.updateWhenOffscreen = true;
        StartCoroutine(CorrigirLimitesDepois(go)); // peças escondidas com osso em escala 0 (ShineGreymon): sem "Invalid AABB"

        // Tamanho real pelo estágio, pés no chão, olhando para o Tamer.
        var altura = alturaRookieMetros * Proporcao(_ficha.Stage) * DigimonVisual.Ajuste(_ficha);
        var h = DigimonVisual.Altura(go);
        if (h > 0.0001f) go.transform.localScale *= altura / h;
        go.transform.position = chao;
        var olhar = _cam.transform.position - chao;
        olhar.y = 0;
        if (olhar.sqrMagnitude > 1e-4f) go.transform.rotation = Quaternion.LookRotation(olhar);
        if (colisorNovo != null) AjustarColisor(colisorNovo, go);

        // Sombra redonda no chão (deixa o modelo "pisando" no mundo real).
        var sombra = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(sombra.GetComponent<Collider>());
        sombra.name = "Sombra";
        sombra.transform.SetParent(go.transform, false);
        sombra.transform.localRotation = Quaternion.Euler(90, 0, 0);
        sombra.transform.localPosition = Vector3.up * 0.002f / Mathf.Max(0.0001f, go.transform.lossyScale.y);
        var tam = altura * 1.1f / Mathf.Max(0.0001f, go.transform.lossyScale.x);
        sombra.transform.localScale = new Vector3(tam, tam, 1f);
        sombra.GetComponent<Renderer>().material = Formas.MaterialSemLuz(Color.white, Formas.Sombra(), true);

        _pet = go.AddComponent<DigimonVirtual>();
        _pet.Iniciar(this, _parceiro, chao, altura);
        if (_cameraFixa) Enquadrar(); // sem AR: câmera no tamanho dele (também depois de digivolver)
        CriarCocos();
        _dica.text = "Tap your partner to pet it. Tap the ground to call it.";
        StartCoroutine(SumirDica(6f));
    }

    /// <summary>
    /// O colisor criado (o modelo não tinha) do tamanho do corpo de verdade. O padrão (raio 0,5 e altura 2 na escala
    /// do modelo) fica gigante num modelo com escala alta (Yokomon: ~37 m) e a câmera fica dentro dele, então o
    /// toque não acerta o Digimon e o carinho não funciona.
    /// </summary>
    private static void AjustarColisor(CapsuleCollider col, GameObject go)
    {
        var b = DigimonVisual.LimitesReais(go, out var ok);
        if (!ok || b.size.y <= 0.0001f) return;
        var escala = Mathf.Max(0.0001f, go.transform.lossyScale.y);
        col.direction = 1; // em pé
        col.center = go.transform.InverseTransformPoint(b.center);
        col.height = b.size.y / escala;
        // Um pouco mais largo que o corpo: mais fácil de acertar com o dedo.
        col.radius = Mathf.Max(b.size.x, b.size.z) * 0.6f / escala;
    }

    /// <summary>Um quadro depois de criar (o Animator já posou o modelo): corrige as peças com limites inválidos.</summary>
    private static System.Collections.IEnumerator CorrigirLimitesDepois(GameObject go)
    {
        yield return null;
        if (go != null) DigimonVisual.CorrigirLimitesInvalidos(go);
    }

    private static float Proporcao(DigimonStage e)
    {
        switch (e)
        {
            case DigimonStage.Fresh: return 0.55f;
            case DigimonStage.InTraining: return 0.7f;
            case DigimonStage.Rookie: return 1f;
            case DigimonStage.Champion: case DigimonStage.Armor: return 1.4f;
            case DigimonStage.Ultimate: return 1.8f;
            default: return 2.2f;
        }
    }

    private IEnumerator SumirDica(float depois)
    {
        yield return new WaitForSeconds(depois);
        if (_dica != null) _dica.text = "";
    }

    // ------------------------------------------------------------ Cocô (V-Pet!)

    private void CriarCocos()
    {
        foreach (var c in _cocos) if (c != null) Destroy(c);
        _cocos.Clear();
        if (_pet == null) return;
        for (var i = 0; i < _parceiro.cocos; i++)
        {
            var ang = (i * 97f + 40f) * Mathf.Deg2Rad;
            var pos = _pet.transform.position + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * _pet.Altura * (1.3f + i * 0.25f);
            _cocos.Add(Coco(pos, _pet.Altura * 0.28f));
        }
    }

    /// <summary>Montinho em espiral feito de três esferas rosas.</summary>
    private static GameObject Coco(Vector3 pos, float tamanho)
    {
        var raiz = new GameObject("Coco");
        raiz.transform.position = pos;
        var mat = Formas.MaterialSemLuz(new Color(1f, 0.5f, 0.78f));
        for (var i = 0; i < 3; i++)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(raiz.transform, false);
            var k = 1f - i * 0.3f;
            s.transform.localScale = new Vector3(tamanho * k, tamanho * k * 0.55f, tamanho * k);
            s.transform.localPosition = Vector3.up * tamanho * (0.15f + i * 0.3f);
            s.GetComponent<Renderer>().material = mat;
        }
        var col = raiz.AddComponent<SphereCollider>();
        col.radius = tamanho * 0.7f;
        col.center = Vector3.up * tamanho * 0.4f;
        return raiz;
    }

    // ------------------------------------------------------------ Toques

    private float _ultimoEsfregar;
    private float _proximaDigivolucao;

    /// <summary>Depois da digivolução: tira o modelo antigo e põe o novo no mesmo lugar.</summary>
    private void TrocarModelo(DigimonBase nova)
    {
        if (_pet == null || nova == null) return;
        var lugar = _pet.transform.position;
        Destroy(_pet.gameObject);
        _pet = null;
        _ficha = nova;
        Colocar(lugar);
        _pet.Comemorar();
        Coracoes(_pet.Topo, 5);
    }

    private void Update()
    {
        if (_ficha == null) return;
        // Trocou de parceiro no Storage (aberto pela barra de tarefas): recarrega o Care com o novo.
        // (ou o parceiro mudou de espécie por fora: Digi-Egg usado pela Bag, fusão de DNA)
        var trocou = _perfil.Parceiro != _parceiro || (_parceiro != null && _ficha != null && _parceiro.especie != _ficha.name);
        if (_perfil.Parceiro != null && trocou && !TelaFigma.AlgumaAberta && !TelaCarregamento.Carregando)
        {
            _perfil.Salvar();
            TelaCarregamento.Ir(Cenas.Cuidado);
            return;
        }
        TocarOuEsfregar();
        Pinca();
        AtualizarUI();
        // Digivolução: quando chega a hora, a animação toca e o modelo no AR é trocado.
        if (_pet != null && _treino == null && !TelaFigma.AlgumaAberta && Time.time > _proximaDigivolucao)
        {
            _proximaDigivolucao = Time.time + 3f;
            var nova = Digivolucao.Verificar(_parceiro);
            if (nova != null) TelaDigivolucao.Abrir(_parceiro, nova, f => { TrocarModelo(f); Tutoriais.Agendar("digivolucao"); });
        }
        if (_treino == null && !TelaFigma.AlgumaAberta) Tutoriais.MostrarAgendado();
        if (Time.time > _proximoSalvar)
        {
            _proximoSalvar = Time.time + 15f;
            _parceiro.ultimoCuidado = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            _perfil.Salvar();
        }
    }

    private void TocarOuEsfregar()
    {
        if (_treino != null || _cam == null) return;
        Vector2 pos;
        bool comecou, segurando;
        if (Input.touchCount == 1)
        {
            var t = Input.GetTouch(0);
            pos = t.position;
            comecou = t.phase == TouchPhase.Began;
            segurando = t.phase == TouchPhase.Moved;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId)) return;
        }
        else if (Input.touchCount == 0)
        {
            pos = Input.mousePosition;
            comecou = Input.GetMouseButtonDown(0);
            segurando = Input.GetMouseButton(0) && !comecou;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
        }
        else return;
        if (!comecou && !segurando) return;

        var raio = _cam.ScreenPointToRay(pos);
        var acerto = Physics.Raycast(raio, out var hit, 50f);

        // Tocar ou esfregar no Digimon = carinho.
        if (_pet != null && acerto && hit.collider.GetComponentInParent<DigimonVirtual>() == _pet)
        {
            if (comecou || Time.time - _ultimoEsfregar > 0.6f)
            {
                _ultimoEsfregar = Time.time;
                if (_pet.Carinho() > 0) AvisoNaTela.Mostrar($"Friendship +1 ({_parceiro.amizade})");
            }
            return;
        }
        if (!comecou) return;

        // Cocô: limpa um.
        if (acerto && hit.collider.name == "Coco")
        {
            _cocos.Remove(hit.collider.gameObject);
            Destroy(hit.collider.gameObject);
            _parceiro.cocos = Mathf.Max(0, _parceiro.cocos - 1);
            CuidadoDigimon.Mudar(ref _parceiro.humor, 5f);
            if (_parceiro.cocos == 0) { CuidadoDigimon.Amizade(_parceiro, 1); _pet?.Comemorar(); }
            return;
        }

        // Chão: na primeira vez coloca o Digimon; depois, chama ele até ali.
        var chao = acerto ? hit.point : PontoNoChaoVirtual(raio);
        if (chao == null) return;
        if (_pet == null) Colocar(chao.Value);
        else _pet.Chamar(chao.Value);
    }

    /// <summary>Sem malha do ambiente no ponto: usa um chão imaginário ~1,2 m abaixo do celular.</summary>
    private Vector3? PontoNoChaoVirtual(Ray raio)
    {
        var y = _pet != null ? _pet.transform.position.y : _cam.transform.position.y - 1.2f; // altura típica do celular
        var plano = new Plane(Vector3.up, new Vector3(0, y, 0));
        if (!plano.Raycast(raio, out var d) || d > 20f) return null;
        return raio.GetPoint(d);
    }

    /// <summary>Dois dedos: aumenta ou diminui o Digimon.</summary>
    private void Pinca()
    {
        if (_pet == null || Input.touchCount != 2) return;
        var a = Input.GetTouch(0);
        var b = Input.GetTouch(1);
        var antes = ((a.position - a.deltaPosition) - (b.position - b.deltaPosition)).magnitude;
        var agora = (a.position - b.position).magnitude;
        if (antes < 1f) return;
        var fator = Mathf.Clamp(agora / antes, 0.9f, 1.1f);
        _pet.ReescalarBase(fator);
    }

    // ------------------------------------------------------------ Botões

    private void Alimentar()
    {
        if (!PetPronto()) return;
        if (_pet.Dormindo) { _pet.Acordar(true); return; }
        if (CuidadoDigimon.Cheio(_parceiro)) { _pet.RecusarComida(); return; } // cheio: recusa sem abrir a escolha
        if (CuidadoDigimon.ComidasNaBag(_perfil) <= 0)
        {
            AvisoNaTela.Mostrar("No food in your Bag. Win battles or decode Encrypted Data to get more.");
            return;
        }
        PopupDigimon.Fechar(ChavePedido);
        TelaComida.Escolher(DarComida);
    }

    /// <summary>A comida escolhida no Feed: ele come e o aviso diz quanto cada barra subiu.</summary>
    private void DarComida(DefinicaoItem comida)
    {
        if (comida == null || _pet == null || _parceiro == null) return;
        switch (CuidadoDigimon.Comer(_perfil, _parceiro, comida))
        {
            case CuidadoDigimon.ResultadoComida.SemComida:
                AvisoNaTela.Mostrar($"No {comida.Nome} left.");
                break;
            case CuidadoDigimon.ResultadoComida.Cheio:
                _pet.RecusarComida();
                break;
            default:
                _perfil.Salvar();
                StartCoroutine(_pet.Comer());
                AvisoNaTela.Mostrar($"{Nome} ate the {comida.Nome}!" +
                    (string.IsNullOrEmpty(CuidadoDigimon.UltimoEfeito) ? "" : $"\n{CuidadoDigimon.UltimoEfeito}"));
                AtualizarUI();
                break;
        }
    }

    private void Treinar()
    {
        if (!PetPronto()) return;
        if (_pet.Dormindo) { _pet.Balao("Zzz..."); return; }
        var motivo = CuidadoDigimon.PodeTreinar(_parceiro);
        if (motivo != null)
        {
            AvisoNaTela.Mostrar($"{Nome} {motivo}.");
            return;
        }
        var custoTreino = TreinoMinigame.CustoBits(_parceiro);
        if (_perfil.bits < custoTreino)
        {
            AvisoNaTela.Mostrar($"Training costs {custoTreino} BIT. You have {_perfil.bits} BIT. Earn more from missions, raids and Encrypted Data.");
            return;
        }
        _treino = TreinoMinigame.Abrir(_raiz, _pet, _parceiro, Nome, () =>
        {
            _treino = null;
            _perfil.Salvar();
        });
    }

    private void Limpar()
    {
        if (!PetPronto()) return;
        var n = CuidadoDigimon.Limpar(_parceiro);
        CriarCocos();
        if (n > 0) { _pet.Comemorar(); AvisoNaTela.Mostrar("All clean!"); }
        else _pet.Balao("Already squeaky clean!");
    }

    private bool PetPronto()
    {
        if (_pet != null && _treino == null) return true;
        if (_pet == null) AvisoNaTela.Mostrar($"First tap the ground to call {Nome}.");
        return false;
    }

    /// <summary>Liga ou desliga o AR e recarrega a cena no outro modo (também muda em Settings).</summary>
    private void AlternarAR()
    {
        if (_treino != null || TelaCarregamento.Carregando) return;
        _perfil.cuidadoAR = _semAR; // estava sem AR: liga; estava com AR: desliga
        _perfil.Salvar();
        TelaCarregamento.Ir(Cenas.Cuidado);
    }

    private void Voltar()
    {
        _perfil.Salvar();
        TelaCarregamento.Ir(Cenas.Mapa);
    }

    private void OnApplicationPause(bool pausa)
    {
        if (pausa && _perfil != null) _perfil.Salvar();
    }

    // ------------------------------------------------------------ Balão, corações

    public void Balao(DigimonVirtual quem, string texto, Sprite icone)
    {
        if (TemaUI.Win95)
        {
            // Windows 95: a fala vira uma janelinha do Digimon acima da cabeça dele (fecha sozinha).
            if (!PopupDigimon.Aberta(ChavePedido))
                PopupDigimon.Mostrar("fala", _ficha, texto, 2.8f, PontoAcimaDoPet);
            return;
        }
        if (_balao == null) return;
        _balaoTexto.text = texto;
        _balaoIcone.sprite = icone;
        _balaoIcone.gameObject.SetActive(icone != null);
        _balaoTexto.rectTransform.offsetMin = new Vector2(icone != null ? 110f : 20f, 0);
        _fimBalao = Time.time + 2.8f;
        _balao.gameObject.SetActive(true);
    }

    private const string ChavePedido = "pedido";
    private float _proximoPedidoSujeira;

    /// <summary>Ponto da tela acima da cabeça do Digimon (null se ele não está à vista).</summary>
    private Vector3? PontoAcimaDoPet()
    {
        if (_pet == null || _cam == null) return null;
        var tela = _cam.WorldToScreenPoint(_pet.Topo);
        return tela.z > 0f ? tela : (Vector3?)null;
    }

    /// <summary>Ele vem pedir comida: balão (tema antigo) ou janela com "Feed" (Windows 95).</summary>
    public void PedirComida(DigimonVirtual quem)
    {
        if (!TemaUI.Win95) { Balao(quem, "Hungry!", Itens.Icone(Itens.Meat)); return; }
        PopupDigimon.Fechar("fala");
        PopupDigimon.Mostrar(ChavePedido, _ficha, $"I'm hungry! Can I have something to eat?\n<size=80%>Food in your Bag: {CuidadoDigimon.ComidasNaBag(_perfil)}</size>",
            60f, PontoAcimaDoPet, ("Feed", Alimentar), ("Later", null));
    }

    /// <summary>Reclama da sujeira: balão (tema antigo) ou janela com "Clean" (Windows 95).</summary>
    public void ReclamarSujeira(DigimonVirtual quem)
    {
        if (!TemaUI.Win95) { Balao(quem, "What a mess...", null); return; }
        if (Time.time < _proximoPedidoSujeira || PopupDigimon.Aberta(ChavePedido)) return;
        _proximoPedidoSujeira = Time.time + 25f;
        PopupDigimon.Fechar("fala");
        var n = _parceiro.cocos;
        PopupDigimon.Mostrar(ChavePedido, _ficha, $"This place is dirty... ({n} poop{(n == 1 ? "" : "s")})\nCan you clean it up?",
            60f, PontoAcimaDoPet, ("Clean", Limpar), ("Later", null));
    }

    public void Coracoes(Vector3 mundo, int quantos)
    {
        for (var i = 0; i < quantos; i++) StartCoroutine(Coracao(mundo, i * 0.12f));
    }

    private IEnumerator Coracao(Vector3 mundo, float atraso)
    {
        yield return new WaitForSeconds(atraso);
        var rt = FigmaUI.Ret(_raiz, "Coracao", 0, 0, 90, 90);
        rt.pivot = new Vector2(0.5f, 0.5f);
        var img = FigmaUI.Imagem(rt, Formas.Coracao(), new Color(1f, 0.35f, 0.55f));
        var lado = Random.Range(-60f, 60f);
        for (float k = 0; k < 1f; k += Time.deltaTime * 0.9f)
        {
            if (_cam == null) break;
            var tela = _cam.WorldToScreenPoint(mundo);
            rt.position = tela + new Vector3(lado * k, k * 260f, 0) * _raiz.lossyScale.x;
            rt.localScale = Vector3.one * (0.6f + Mathf.Sin(k * Mathf.PI) * 0.6f);
            img.color = new Color(1f, 0.35f, 0.55f, 1f - k * k);
            yield return null;
        }
        Destroy(rt.gameObject);
    }

    // ------------------------------------------------------------ Interface

    private void MontarUI()
    {
        _raiz = FigmaUI.Tela(transform, "UI_Cuidado", 100);

        // Painel de cima: nome, nível, jeito e as quatro barras.
        FigmaUI.CaixaVidro(_raiz, 40f, 40f, 949f, 470f);
        _titulo = FigmaUI.TextoEm(_raiz, 80f, 60f, 870f, 70f, "", 50f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left);
        _amizadeTxt = FigmaUI.TextoEm(_raiz, 80f, 125f, 870f, 50f, "", 32f, FigmaUI.Peso.Normal, TextAlignmentOptions.Left);
        _amizadeTxt.enableAutoSizing = true;
        _amizadeTxt.fontSizeMin = 20f;
        _amizadeTxt.fontSizeMax = 32f;
        Barra("HP", 180f, new Color(0.95f, 0.3f, 0.3f));
        Barra("Hunger", 240f, new Color(1f, 0.6f, 0.25f));
        Barra("Energy", 300f, new Color(0.35f, 0.85f, 0.4f));
        Barra("Mood", 360f, new Color(1f, 0.85f, 0.3f));
        Barra("Friendship", 420f, new Color(1f, 0.45f, 0.65f));

        _dica = FigmaUI.TextoEm(_raiz, 60f, 540f, 909f, 140f, "", 38f, FigmaUI.Peso.Negrito);
        _dica.textWrappingMode = TextWrappingModes.Normal;

        // Balão de fala que segue a cabeça do Digimon.
        _balao = FigmaUI.Ret(_raiz, "Balao", 0, 0, 520f, 110f);
        _balao.pivot = new Vector2(0.5f, 0f);
        var fundo = FigmaUI.Imagem(_balao, FigmaUI.Arredondado(), new Color(1f, 1f, 1f, 0.92f));
        fundo.type = Image.Type.Sliced;
        _balaoIcone = FigmaUI.Imagem(FigmaUI.Local(_balao, "Icone", 15f, 10f, 90f, 90f), null);
        _balaoIcone.preserveAspect = true;
        _balaoTexto = FigmaUI.Texto(_balao, "", 38f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center, false);
        FigmaUI.Esticar(_balaoTexto.rectTransform);
        _balaoTexto.color = new Color(0.1f, 0.2f, 0.35f);
        _balao.gameObject.SetActive(false);

        // Botões de baixo (padrão do Figma).
        var e = (FigmaUI.Largura - 2f * 430f - 30f) / 2f;
        _rotuloComida = Rotulo(FigmaUI.BotaoBack(_raiz, e, 1720f, Alimentar, "Feed", 430f / 395f));
        Rotulo(FigmaUI.BotaoBack(_raiz, e + 460f, 1720f, Treinar, "Train", 430f / 395f));
        // (sem botão de dormir: ele dorme sozinho quando o Tamer dorme, das 23h às 8h)
        Rotulo(FigmaUI.BotaoBack(_raiz, e, 1880f, Limpar, "Clean", 430f / 395f));
        // AR liga/desliga aqui mesmo (a cena recarrega no outro modo).
        Rotulo(FigmaUI.BotaoBack(_raiz, e + 460f, 1880f, AlternarAR, _semAR ? "AR: Off" : "AR: On", 430f / 395f));
        FigmaUI.BotaoBack(_raiz, (FigmaUI.Largura - 300f) / 2f, 2050f, Voltar, "Back", 300f / 395f);
    }

    private static TMP_Text Rotulo(Button b) => b.GetComponentInChildren<TMP_Text>();

    private void Barra(string nome, float y, Color cor)
    {
        FigmaUI.TextoEm(_raiz, 80f, y, 220f, 50f, nome, 32f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left);
        var fundo = FigmaUI.Barra(_raiz, 300f, y + 12f, 520f, 30f, 0f, out var cheio);
        cheio.GetComponent<Image>().color = cor;
        var valor = FigmaUI.TextoEm(_raiz, 835f, y, 120f, 50f, "", 32f, FigmaUI.Peso.Normal, TextAlignmentOptions.Right);
        _barras[nome] = (fundo, cheio, valor);
    }

    private void AtualizarUI()
    {
        if (_parceiro == null) return;
        _titulo.text = $"{Nome}  <size=36>DP {CrescimentoDigimon.DP(_parceiro)}</size>";
        var jeito = new Digimon(_ficha, 1).Personalidade;
        _amizadeTxt.text = $"{CuidadoDigimon.NivelAmizade(_parceiro.amizade)} · {jeito} nature · {Digivolucao.Dica(_parceiro)}" +
                           (_parceiro.cocos > 0 ? $" · poop: {_parceiro.cocos}" : "");
        void B(string n, float v)
        {
            var (fundo, cheio, valor) = _barras[n];
            FigmaUI.AtualizarBarra(fundo, cheio, v / 100f);
            valor.text = Mathf.RoundToInt(v).ToString();
        }
        B("HP", _parceiro.vida * 100f); // o que sobrou da última luta (cura com itens da Bag)
        _barras["HP"].valor.text = $"{CuidadoDigimon.HpAtual(_parceiro)}/{CuidadoDigimon.HpMaximo(_parceiro)}";
        B("Hunger", _parceiro.fome);
        B("Energy", _parceiro.energia);
        B("Mood", _parceiro.humor);
        B("Friendship", _parceiro.amizade);
        _rotuloComida.text = $"Feed ({CuidadoDigimon.ComidasNaBag(_perfil)})";

        if (_balao.gameObject.activeSelf)
        {
            if (Time.time > _fimBalao || _pet == null) _balao.gameObject.SetActive(false);
            else
            {
                var tela = _cam.WorldToScreenPoint(_pet.Topo);
                _balao.gameObject.SetActive(tela.z > 0);
                // Digimon grande: a cabeça fica lá em cima e o balão sumia atrás do painel de cima. Limita a altura
                // (o painel ocupa ~23% de cima da tela; o balão tem ~5%).
                tela.y = Mathf.Min(tela.y, Screen.height * 0.68f);
                _balao.position = tela + Vector3.up * 20f * _raiz.lossyScale.x;
            }
        }
    }
}

/// <summary>Atalho para falas simples sem ícone.</summary>
public static class DigimonVirtualExtensoes
{
    public static void Balao(this DigimonVirtual d, string texto)
    {
        var cena = Object.FindFirstObjectByType<CenaCuidado>();
        if (cena != null) cena.Balao(d, texto, null);
    }
}
