using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Início do jogo no estilo Digimon World: o Tamer escolhe um entre vários Digitamas (cada ovo choca um
/// Digimon Fresh diferente), o ovo choca e o bebê vira o primeiro parceiro. Depois, vai para o mapa.
/// A cena é montada toda por código (câmera, luz, ninho, ovos e interface).
/// </summary>
public class CenaDigitama : MonoBehaviour
{
    private const float RaioCarrossel = 2.3f;

    private Camera _cam;
    private Transform _carrossel;
    private readonly List<Transform> _ovos = new List<Transform>();
    private int _atual;
    private float _anguloAlvo, _angulo;
    private bool _chocando;

    private RectTransform _raiz;
    private TMP_Text _titulo, _subtitulo, _descricao;
    private GameObject _controles, _confirmacao, _final;
    private Image _clarao;

    [Tooltip("Música de fundo (a mesma do mapa).")]
    [SerializeField] private AudioClip musica;
    [SerializeField, Range(0f, 1f)] private float volumeMusica = 0.5f;

    private Transform _anelLuz;
    private TMP_Text _contador, _textoConfirmacao;
    private bool _sorteando;

    // Paleta do mapa (tema "Original" do MapaLivre).
    private static readonly Color CorBorda = Hex("#F0F8C0");

    private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;

    private void Start()
    {
        TelaSettings.AplicarSom();
        if (musica != null)
        {
            var som = gameObject.AddComponent<AudioSource>();
            som.clip = musica;
            som.loop = true;
            som.volume = volumeMusica;
            som.Play();
        }
        MontarMundo();
        MontarUI();
        Selecionar(0, true);
        // Jogo novo: o Jijimon se apresenta, pede o nome do Tamer e explica o jogo antes da escolha do ovo.
        if (!PerfilJogador.Atual.introducaoFeita) StartCoroutine(Introducao());
    }

    // ------------------------------------------------------------ Introdução (Jijimon)

    private bool _introducao;

    /// <summary>
    /// Jogo novo: o Jijimon aparece grande na frente (diálogo), se apresenta, pede o nome do Tamer e explica o jogo,
    /// com os Digitamas ao fundo. Depois a interface da escolha aparece.
    /// </summary>
    private IEnumerator Introducao()
    {
        _introducao = true;
        var canvasUI = _raiz.parent.gameObject;
        canvasUI.SetActive(false);

        var perfil = PerfilJogador.Atual;
        var falas = Dialogo.Carregar("introducao");
        var dialogo = Dialogo.Criar("Jijimon", CatalogoDigimon.Buscar("Jijimon"));
        yield return dialogo.RodarFalas(falas);
        // O arquivo de falas sem "@nome": pede o nome mesmo assim.
        if (!falas.Exists(f => f.PedirNome)) yield return dialogo.PedirNome(perfil.nome, n => { perfil.nome = n; perfil.Salvar(); });
        dialogo.Fechar();
        perfil.introducaoFeita = true;
        perfil.Salvar();

        canvasUI.SetActive(true);
        _introducao = false;
    }

    // ------------------------------------------------------------ Mundo 3D

    private void MontarMundo()
    {
        _cam = Camera.main;
        if (_cam == null)
        {
            _cam = new GameObject("Main Camera").AddComponent<Camera>();
            _cam.tag = "MainCamera";
        }
        if (_cam.GetComponent<AudioListener>() == null) _cam.gameObject.AddComponent<AudioListener>();
        _cam.fieldOfView = 40f;
        _cam.transform.position = new Vector3(0f, 2.1f, -5.2f);
        _cam.transform.LookAt(new Vector3(0f, 0.15f, 0.9f));
        // Céu, névoa e chão no visual do mapa, com a rotatória em volta do carrossel.
        CenarioDigital.Ambiente(_cam);
        CenarioDigital.Chao(new Vector3(0f, 0f, RaioCarrossel), RaioCarrossel);

        // Luz de destaque no ovo da frente e um anel de luz girando no chão embaixo dele.
        var foco = new GameObject("Foco").AddComponent<Light>();
        foco.type = LightType.Spot;
        foco.color = new Color(1f, 0.95f, 0.8f);
        foco.intensity = 2.5f; // fraco: com o cel shading, luz forte vira um círculo no ovo
        foco.range = 6f;
        foco.spotAngle = 40f;
        foco.transform.position = new Vector3(0f, 3.2f, -0.6f);
        foco.transform.LookAt(new Vector3(0f, 0.3f, 0f));
        var anel = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(anel.GetComponent<Collider>());
        anel.name = "AnelDeLuz";
        anel.transform.position = new Vector3(0f, 0.012f, 0f);
        anel.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        anel.transform.localScale = Vector3.one * 1.25f;
        anel.GetComponent<Renderer>().material = Formas.MaterialSemLuz(new Color(CorBorda.r, CorBorda.g, CorBorda.b, 0.95f), Formas.Anel().texture, true);
        _anelLuz = anel.transform;

        // Dados flutuando (partículas subindo devagar).
        CenarioDigital.Particulas(new Vector3(0f, 0f, RaioCarrossel));

        _carrossel = new GameObject("Carrossel").transform;
        _carrossel.position = new Vector3(0, 0, RaioCarrossel);
        var n = Digitamas.Todos.Length;
        for (var i = 0; i < n; i++)
        {
            var apoio = new GameObject("Apoio_" + i).transform;
            apoio.SetParent(_carrossel, false);
            var ang = -i * 360f / n; // o próximo ovo fica à direita (o ">" e o arraste para a esquerda trazem ele)
            apoio.localPosition = Quaternion.Euler(0, ang, 0) * new Vector3(0, 0, -RaioCarrossel);
            var ovo = Digitamas.Criar(Digitamas.Todos[i], apoio);
            ovo.transform.localScale = Vector3.one * 0.55f;
            ovo.transform.localPosition = Vector3.zero;
            _ovos.Add(ovo.transform);
        }
    }

    private static Material Material(Color cor)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        m.color = cor;
        return m;
    }

    private void Update()
    {
        if (_anelLuz != null)
        {
            _anelLuz.rotation = Quaternion.Euler(90f, Time.time * 40f, 0f);
            _anelLuz.localScale = Vector3.one * (1.2f + Mathf.Sin(Time.time * 3f) * 0.06f);
        }
        // Carrossel gira até o ovo escolhido ficar na frente.
        _angulo = Mathf.LerpAngle(_angulo, _anguloAlvo, Time.deltaTime * 6f);
        _carrossel.rotation = Quaternion.Euler(0, _angulo, 0);
        for (var i = 0; i < _ovos.Count; i++)
        {
            if (_ovos[i] == null) continue;
            var escolhido = i == _atual;
            var alvo = escolhido ? 0.62f : 0.48f;
            var s = Mathf.Lerp(_ovos[i].localScale.x, alvo, Time.deltaTime * 6f);
            _ovos[i].localScale = Vector3.one * s;
            if (!_chocando)
            {
                // Balança de leve (o escolhido balança mais) e gira para mostrar a estampa.
                var balanco = Mathf.Sin(Time.time * (escolhido ? 3f : 1.5f) + i) * (escolhido ? 6f : 2f);
                _ovos[i].localRotation = Quaternion.Euler(0, Time.time * 20f + i * 70f, balanco);
            }
        }
        if (!_chocando && !_sorteando && !_introducao) Toques();
    }

    private Vector2 _inicioArraste;
    private bool _arrastando;

    private void Toques()
    {
        var sobreUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (Input.touchCount > 0 && EventSystem.current != null) sobreUI = EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
        if (Input.GetMouseButtonDown(0) && !sobreUI) { _inicioArraste = Input.mousePosition; _arrastando = true; }
        if (!Input.GetMouseButtonUp(0) || !_arrastando) return;
        _arrastando = false;
        var delta = (Vector2)Input.mousePosition - _inicioArraste;
        if (Mathf.Abs(delta.x) > Screen.width * 0.08f)
        {
            Selecionar(_atual + (delta.x < 0 ? 1 : -1));
            return;
        }
        // Toque num ovo: escolhe ele.
        if (Physics.Raycast(_cam.ScreenPointToRay(Input.mousePosition), out var hit, 50f))
        {
            var i = _ovos.IndexOf(hit.collider.transform);
            if (i >= 0) Selecionar(i);
        }
    }

    public void Selecionar(int i, bool imediato = false)
    {
        var n = Digitamas.Todos.Length;
        _atual = (i % n + n) % n;
        // Ângulo que traz o ovo para a frente (ângulo contínuo, sem dar a volta inteira).
        var alvo = _atual * 360f / n;
        _anguloAlvo = _angulo + Mathf.DeltaAngle(_angulo, alvo);
        if (imediato) _angulo = _anguloAlvo;
        var especie = Digitamas.Todos[_atual].Fresh;
        _descricao.text = NomeDoFresh(especie);
        if (_contador != null) _contador.text = $"Digitama {_atual + 1} of {n}";
        // Retrato do bebê (sprite de pixel ou, sem ele, o retrato 3D), elemento e para quem digivolve.
        var ficha = CatalogoDigimon.Buscar(especie);
        if (_spriteOvo != null)
        {
            var temSprite = ficha != null && SpritesDigimon.Mostrar(_spriteOvo, ficha);
            _spriteOvo.gameObject.SetActive(temSprite);
            _fotoOvo.texture = !temSprite && ficha != null ? RetratoDigimon.Obter(ficha, 256) : null;
            _fotoOvo.enabled = _fotoOvo.texture != null;
        }
    }

    private Image _spriteOvo;
    private RawImage _fotoOvo;

    private static string NomeDoFresh(string especie)
    {
        var ficha = CatalogoDigimon.Buscar(especie);
        return ficha != null && !string.IsNullOrWhiteSpace(ficha.Name) ? ficha.Name.Trim() : especie;
    }

    // ------------------------------------------------------------ Interface

    private void MontarUI()
    {
        _raiz = FigmaUI.Tela(transform, "UI_Digitama", 100);
        _titulo = FigmaUI.TextoEm(_raiz, 0, 140f, FigmaUI.Largura, 100f, "Choose your Digitama", 76f, FigmaUI.Peso.Negrito);
        _subtitulo = FigmaUI.TextoEm(_raiz, 60f, 250f, 909f, 120f, "Each egg holds a different Digimon.\nIt will be your first partner.", 36f, FigmaUI.Peso.Normal);
        _subtitulo.textWrappingMode = TextWrappingModes.Normal;
        if (TemaUI.Win95) _titulo.color = _subtitulo.color = Color.white; // em cima do céu escuro da cena

        _controles = new GameObject("Controles", typeof(RectTransform));
        _controles.transform.SetParent(_raiz, false);
        FigmaUI.Esticar((RectTransform)_controles.transform);
        // Painel de vidro com a sprite do Digimon do ovo, o nome, o contador e as setas.
        var vidro = FigmaUI.CaixaVidro(_controles.transform, 50f, 1430f, 929f, 330f);
        // Fundo escuro (azul-petróleo do céu do mapa) para o texto aparecer sobre o chão verde.
        var corFundo = CenarioDigital.CorCeu * 0.55f;
        corFundo.a = 0.85f;
        var fundoPainel = FigmaUI.Imagem(FigmaUI.Ret(_controles.transform, "FundoPainel", 50f, 1430f, 929f, 330f), FigmaUI.Arredondado(), corFundo);
        fundoPainel.type = Image.Type.Sliced;
        fundoPainel.raycastTarget = false;
        vidro.SetAsLastSibling();
        if (TemaUI.Win95)
        {
            // Tema Windows 95: o painel é uma janela; o "Digitama 1 of 13" vai na barra de título.
            var janela = FigmaUI.Ret(_controles.transform, "Janela", 50f, 1430f, 929f, 330f);
            FigmaUI.Janela(janela, "Digitama", null, 52f);
            var icone = FigmaUI.Local(janela, "Icone", 12f, 10f, 44f, 44f);
            FigmaUI.Imagem(icone, Win95UI.Icone("ovo")).preserveAspect = true;
            _contador = janela.Find("Titulo/TextoTitulo").GetComponent<TMP_Text>();
            _contador.rectTransform.offsetMin = new Vector2(60f, 0f);
            Destroy(vidro.gameObject);
        }
        else
        {
            _contador = FigmaUI.TextoEm(_controles.transform, 50f, 1450f, 929f, 46f, "", 32f, FigmaUI.Peso.Normal);
            _contador.color = new Color(1f, 1f, 1f, 0.8f);
        }
        // Sprite do bebê (ou, sem sprite, o retrato 3D) em cima do nome.
        var retrato = FigmaUI.Ret(_controles.transform, "Retrato", (FigmaUI.Largura - 130f) / 2f, 1495f, 130f, 130f);
        _spriteOvo = FigmaUI.Imagem(retrato, null);
        _spriteOvo.preserveAspect = true;
        _spriteOvo.raycastTarget = false;
        _fotoOvo = FigmaUI.Ret(_controles.transform, "Foto", (FigmaUI.Largura - 130f) / 2f, 1495f, 130f, 130f).gameObject.AddComponent<RawImage>();
        _fotoOvo.raycastTarget = false;
        _descricao = FigmaUI.TextoEm(_controles.transform, 300f, 1625f, 429f, 110f, "", 58f, FigmaUI.Peso.Negrito);
        _descricao.textWrappingMode = TextWrappingModes.NoWrap;
        _descricao.enableAutoSizing = true;
        _descricao.fontSizeMin = 30f;
        _descricao.fontSizeMax = 58f;
        Seta(_controles.transform, 70f, "<", -1);
        Seta(_controles.transform, FigmaUI.Largura - 70f - 230f, ">", 1);
        FigmaUI.BotaoLargo(_controles.transform, 87f, 1800f, "Choose this egg", Confirmar);
        // Destino: a roleta gira e para num ovo qualquer.
        FigmaUI.BotaoBack(_controles.transform, (FigmaUI.Largura - 395f) / 2f, 1965f, () => StartCoroutine(Destino()), "Fate");

        _confirmacao = new GameObject("Confirmacao", typeof(RectTransform));
        _confirmacao.transform.SetParent(_raiz, false);
        FigmaUI.Esticar((RectTransform)_confirmacao.transform);
        if (TemaUI.Win95)
        {
            // Pergunta numa janela de confirmação do Windows 95.
            var j = FigmaUI.Ret(_confirmacao.transform, "Janela", 50f, 1380f, 929f, 470f);
            FigmaUI.Janela(j, "Confirm", null, 52f);
        }
        else
        {
            var fundoConfirmacao = FigmaUI.Imagem(FigmaUI.Ret(_confirmacao.transform, "FundoPainel", 50f, 1430f, 929f, 420f), FigmaUI.Arredondado(), corFundo);
            fundoConfirmacao.type = Image.Type.Sliced;
            fundoConfirmacao.raycastTarget = false;
        }
        _textoConfirmacao = FigmaUI.TextoEm(_confirmacao.transform, 60f, 1460f, 909f, 180f, "", 52f, FigmaUI.Peso.Negrito);
        _textoConfirmacao.textWrappingMode = TextWrappingModes.Normal;
        FigmaUI.BotaoBack(_confirmacao.transform, 107f, 1680f, () => StartCoroutine(Chocar()), "Yes");
        FigmaUI.BotaoBack(_confirmacao.transform, 527f, 1680f, () => { _confirmacao.SetActive(false); _controles.SetActive(true); }, "No");
        _confirmacao.SetActive(false);

        _final = new GameObject("Final", typeof(RectTransform));
        _final.transform.SetParent(_raiz, false);
        FigmaUI.Esticar((RectTransform)_final.transform);
        _final.SetActive(false);

        var clarao = FigmaUI.Ret(_raiz, "Clarao", 0, 0, 1, 1);
        FigmaUI.TelaCheia(clarao);
        _clarao = FigmaUI.Imagem(clarao, null, new Color(1, 1, 1, 0));
    }

    private void Seta(Transform pai, float x, string rotulo, int passo)
    {
        var b = FigmaUI.BotaoBack(pai, x, 1545f, () => Selecionar(_atual + passo), rotulo, 230f / 395f);
        b.GetComponentInChildren<TMP_Text>().fontSize = 60f;
    }

    public void Confirmar() => Confirmar("Hatch this Digitama?");

    private void Confirmar(string pergunta)
    {
        _textoConfirmacao.text = pergunta;
        _controles.SetActive(false);
        _confirmacao.SetActive(true);
    }

    /// <summary>Roleta: os ovos passam cada vez mais devagar até parar num ovo sorteado.</summary>
    public IEnumerator Destino()
    {
        if (_sorteando || _chocando) yield break;
        _sorteando = true;
        _controles.SetActive(false);
        var n = Digitamas.Todos.Length;
        var sorteado = Random.Range(0, n);
        // Pelo menos duas voltas inteiras antes de parar no sorteado.
        var passos = n * 2 + ((sorteado - _atual) % n + n) % n;
        for (var i = 1; i <= passos; i++)
        {
            Selecionar(_atual + 1);
            var t = i / (float)passos;
            yield return new WaitForSeconds(Mathf.Lerp(0.05f, 0.42f, t * t * t));
        }
        yield return new WaitForSeconds(0.6f);
        _sorteando = false;
        Confirmar($"Fate has chosen {NomeDoFresh(Digitamas.Todos[_atual].Fresh)}!\nHatch this Digitama?");
    }

    // ------------------------------------------------------------ Chocar

    public IEnumerator Chocar()
    {
        if (TemaUI.Win95)
        {
            yield return ChocarWin95();
            yield break;
        }
        _chocando = true;
        _confirmacao.SetActive(false);
        _titulo.text = "";
        _subtitulo.gameObject.SetActive(false);
        var tipo = Digitamas.Todos[_atual];
        var ovo = _ovos[_atual];

        // Os outros ovos somem; o escolhido fica no centro.
        for (var i = 0; i < _ovos.Count; i++)
            if (i != _atual) _ovos[i].parent.gameObject.SetActive(false);
        ovo.localRotation = Quaternion.identity;

        // Balança cada vez mais forte (três vezes), como nos V-Pets.
        for (var vez = 1; vez <= 3; vez++)
        {
            for (float t = 0; t < 0.9f; t += Time.deltaTime)
            {
                ovo.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 30f) * 7f * vez);
                yield return null;
            }
            ovo.localRotation = Quaternion.identity;
            yield return new WaitForSeconds(0.5f);
        }

        // Estica, achata e... clarão!
        var escala = ovo.localScale;
        for (float t = 0; t < 1f; t += Time.deltaTime * 3f)
        {
            ovo.localScale = new Vector3(escala.x * (1f + t * 0.25f), escala.y * (1f - t * 0.2f), escala.z * (1f + t * 0.25f));
            _clarao.color = new Color(1, 1, 1, t);
            yield return null;
        }
        _clarao.color = Color.white;
        var lugar = ovo.parent.position;
        ovo.gameObject.SetActive(false);

        // Nasce o Digimon Fresh.
        var ficha = CatalogoDigimon.Buscar(tipo.Fresh);
        GameObject bebe = null;
        if (ficha != null && ficha.Prefab != null)
        {
            bebe = Instantiate(ficha.Prefab);
            foreach (var c in bebe.GetComponentsInChildren<Collider>()) c.enabled = false;
            foreach (var ps in bebe.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
            var h = DigimonVisual.Altura(bebe);
            if (h > 0.0001f) bebe.transform.localScale *= 0.75f / h;
            bebe.transform.position = lugar + Vector3.up * 0.05f;
            var olhar = _cam.transform.position - lugar;
            olhar.y = 0;
            bebe.transform.rotation = Quaternion.LookRotation(olhar);
            var anim = bebe.GetComponentInChildren<Animator>();
            if (anim != null) { anim.enabled = true; anim.applyRootMotion = false; }
        }
        yield return new WaitForSeconds(0.25f);
        for (float t = 1; t > 0f; t -= Time.deltaTime * 1.2f)
        {
            _clarao.color = new Color(1, 1, 1, t);
            yield return null;
        }
        _clarao.color = new Color(1, 1, 1, 0);

        // Pulinho de alegria.
        if (bebe != null)
        {
            var base0 = bebe.transform.position;
            for (var p = 0; p < 2; p++)
            for (float t = 0; t < 1f; t += Time.deltaTime * 3f)
            {
                bebe.transform.position = base0 + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.25f;
                yield return null;
            }
            bebe.transform.position = base0;
        }

        Registrar(tipo.Fresh);
        var nome = ficha != null ? ficha.Name.Trim() : tipo.Fresh;
        _final.SetActive(true);
        FigmaUI.TextoEm(_final.transform, 0, 160f, FigmaUI.Largura, 100f, $"{nome} hatched!", 80f, FigmaUI.Peso.Negrito);
        FigmaUI.TextoEm(_final.transform, 60f, 1480f, 909f, 220f,
            "This is your new partner.\nFeed it, train it and pet it: how you care for it decides what it will digivolve into.",
            38f, FigmaUI.Peso.Normal).textWrappingMode = TextWrappingModes.Normal;
        FigmaUI.BotaoLargo(_final.transform, 87f, 1800f, "Start your adventure", () => TelaCarregamento.Ir(Cenas.Mapa));
    }

    /// <summary>
    /// Tema Windows 95: a chocagem acontece numa janela na área de trabalho (<see cref="ChocagemWin95"/>) e
    /// termina com o "HELLO!!" do bebê; depois, o texto do novo parceiro e o botão para começar.
    /// </summary>
    private IEnumerator ChocarWin95()
    {
        _chocando = true;
        _confirmacao.SetActive(false);
        _controles.SetActive(false);
        _titulo.gameObject.SetActive(false);
        _subtitulo.gameObject.SetActive(false);
        var tipo = Digitamas.Todos[_atual];
        yield return ChocagemWin95.Rodar(_raiz, tipo, null);
        Registrar(tipo.Fresh);
        _final.SetActive(true);
        _final.transform.SetAsLastSibling();
        // Janela com o texto do novo parceiro e o botão para começar.
        var janela = FigmaUI.Ret(_final.transform, "JanelaFinal", 50f, 1420f, 929f, 560f);
        var miolo = FigmaUI.Janela(janela, "Welcome, Tamer!", null, 52f);
        var icone = FigmaUI.Local(miolo, "Icone", 30f, 36f, 32f * Win95UI.Pixel, 32f * Win95UI.Pixel);
        FigmaUI.Imagem(icone, Win95UI.Icone("computador")).preserveAspect = true;
        var texto = FigmaUI.Texto(miolo,
            "This is your new partner.\nFeed it, train it and pet it: how you care for it decides what it will digivolve into.",
            34f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft, false);
        FigmaUI.Esticar(texto.rectTransform);
        texto.textWrappingMode = TextWrappingModes.Normal;
        texto.rectTransform.offsetMin = new Vector2(30f + 32f * Win95UI.Pixel + 30f, 170f);
        texto.rectTransform.offsetMax = new Vector2(-30f, -36f);
        var botao = FigmaUI.Local(miolo, "Comecar", 0, 0, 640f, 110f);
        botao.anchorMin = botao.anchorMax = new Vector2(0.5f, 0f);
        botao.pivot = new Vector2(0.5f, 0f);
        botao.anchoredPosition = new Vector2(0f, 34f);
        FigmaUI.BotaoWin95(botao, "Start your adventure", 38f, () => TelaCarregamento.Ir(Cenas.Mapa));
    }

    /// <summary>O bebê entra na coleção como parceiro e o início fica marcado como feito.</summary>
    private static void Registrar(string especie)
    {
        var p = PerfilJogador.Atual;
        var d = p.AdicionarNaColecao(especie, 1);
        d.fome = 60f;
        d.humor = 80f;
        d.energia = 100f;
        p.parceiroId = d.id;
        p.inicioFeito = true;
        p.Salvar();
    }
}
