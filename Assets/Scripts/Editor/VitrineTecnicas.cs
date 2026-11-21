using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Vitrine de técnicas: escolha um Digimon e um alvo, abra a arena de teste (entra em Play numa cena vazia) e clique
/// numa técnica para ver o Digimon usando ela — com a mesma animação, efeitos e acerto da batalha de verdade.
/// Ninguém morre e o MP não acaba; a luta não anda sozinha. Ao sair do Play, a cena que estava aberta volta.
/// Menu: Tools > Digimon Nexus > Vitrine de técnicas.
/// </summary>
public class VitrineTecnicas : EditorWindow
{
    private const string ChaveMontar = "VitrineTecnicas.Montar";
    private const string ChaveCenaAnterior = "VitrineTecnicas.CenaAnterior";
    private const string ChaveAtacante = "VitrineTecnicas.Atacante";
    private const string ChaveAlvo = "VitrineTecnicas.Alvo";
    private const string ChaveNivel = "VitrineTecnicas.Nivel";
    private const string ChaveDistancia = "VitrineTecnicas.Distancia";

    private const float AlturaArena = 1.5f;

    private List<DigimonBase> _fichas = new List<DigimonBase>();
    private string _filtroAtacante = "", _filtroAlvo = "";
    private Vector2 _rolagem;

    // Arena (só existe em Play)
    private static GameObject _raiz;
    private static CriaturaArena _atacante, _alvo;
    private static readonly Queue<Tecnica> _fila = new Queue<Tecnica>();
    private static double _proximaDaFila;

    [MenuItem("Tools/Digimon Nexus/Vitrine de técnicas")]
    public static void Abrir() => GetWindow<VitrineTecnicas>("Vitrine de técnicas");

    private string Atacante { get => EditorPrefs.GetString(ChaveAtacante, "Agumon"); set => EditorPrefs.SetString(ChaveAtacante, value); }
    private string Alvo { get => EditorPrefs.GetString(ChaveAlvo, "Gabumon"); set => EditorPrefs.SetString(ChaveAlvo, value); }
    private int Nivel { get => EditorPrefs.GetInt(ChaveNivel, 20); set => EditorPrefs.SetInt(ChaveNivel, value); }
    private float Distancia { get => EditorPrefs.GetFloat(ChaveDistancia, 4f); set => EditorPrefs.SetFloat(ChaveDistancia, value); }

    private void OnEnable()
    {
        _fichas = Resources.LoadAll<DigimonBase>("Digimons").Where(f => f != null && f.Prefab != null)
            .GroupBy(f => f.name).Select(g => g.First()).OrderBy(f => f.name, System.StringComparer.OrdinalIgnoreCase).ToList();
        EditorApplication.update += Tick;
    }

    private void OnDisable() => EditorApplication.update -= Tick;

    // ------------------------------------------------------------ Play: montar a arena e tocar a fila

    private void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (SessionState.GetBool(ChaveMontar, false))
        {
            SessionState.SetBool(ChaveMontar, false);
            MontarArena();
            Repaint();
        }
        if (_fila.Count > 0 && _atacante != null && !_atacante.Agindo && EditorApplication.timeSinceStartup >= _proximaDaFila)
        {
            Usar(_fila.Dequeue());
            _proximaDaFila = EditorApplication.timeSinceStartup + 2.5;
            Repaint();
        }
    }

    [InitializeOnLoadMethod]
    private static void VoltarCenaAoSairDoPlay()
    {
        EditorApplication.playModeStateChanged += estado =>
        {
            if (estado != PlayModeStateChange.EnteredEditMode) return;
            var anterior = SessionState.GetString(ChaveCenaAnterior, "");
            if (string.IsNullOrEmpty(anterior)) return;
            SessionState.EraseString(ChaveCenaAnterior);
            if (System.IO.File.Exists(anterior)) EditorSceneManager.OpenScene(anterior, OpenSceneMode.Single);
        };
    }

    private void EntrarNaArena()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        SessionState.SetString(ChaveCenaAnterior, EditorSceneManager.GetActiveScene().path);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); // cena temporária (não é salva)
        SessionState.SetBool(ChaveMontar, true);
        EditorApplication.isPlaying = true;
    }

    private void MontarArena()
    {
        if (_raiz != null) Apagar(_raiz);
        _fila.Clear();
        var fa = CatalogoDigimon.Buscar(Atacante);
        var fb = CatalogoDigimon.Buscar(Alvo);
        if (fa == null || fb == null) { Debug.LogWarning("[Vitrine] Escolha o Digimon e o alvo."); return; }

        _raiz = new GameObject("VitrineArena");
        var chao = GameObject.CreatePrimitive(PrimitiveType.Plane);
        chao.name = "Chao";
        chao.transform.SetParent(_raiz.transform, false);
        chao.transform.localScale = Vector3.one * 4f;
        var rChao = chao.GetComponent<Renderer>();
        rChao.material.color = new Color(0.42f, 0.5f, 0.4f);

        if (Object.FindFirstObjectByType<Light>() == null)
        {
            var luz = new GameObject("Luz").AddComponent<Light>();
            luz.type = LightType.Directional;
            luz.transform.SetParent(_raiz.transform, false);
            luz.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }
        var cam = Camera.main;
        if (cam == null)
        {
            var goCam = new GameObject("Camera") { tag = "MainCamera" };
            goCam.transform.SetParent(_raiz.transform, false);
            cam = goCam.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.55f, 0.7f, 0.85f);
            goCam.AddComponent<AudioListener>();
        }

        var d = Mathf.Max(1f, Distancia);
        var pa = new GameObject("PontoAtacante").transform;
        pa.SetParent(_raiz.transform, false);
        pa.position = new Vector3(-d * 0.5f, 0f, 0f);
        var pb = new GameObject("PontoAlvo").transform;
        pb.SetParent(_raiz.transform, false);
        pb.position = new Vector3(d * 0.5f, 0f, 0f);

        DigimonVisual.FracaoPorTamanho(fa, fb, out var fra, out var frb);
        _atacante = DigimonVisual.Criar(fa, null, pa, AlturaArena * fra, _raiz.transform, AlturaArena);
        _alvo = DigimonVisual.Criar(fb, null, pb, AlturaArena * frb, _raiz.transform, AlturaArena);
        if (_atacante == null || _alvo == null) { Debug.LogWarning("[Vitrine] Não consegui criar os modelos."); return; }
        _atacante.transform.LookAt(new Vector3(_alvo.transform.position.x, _atacante.transform.position.y, _alvo.transform.position.z));
        _alvo.transform.LookAt(new Vector3(_atacante.transform.position.x, _alvo.transform.position.y, _atacante.transform.position.z));

        var nivel = Mathf.Clamp(Nivel, 1, 99);
        _atacante.Configurar(new Digimon(fa, nivel), _alvo, null);
        _alvo.Configurar(new Digimon(fb, nivel), _atacante, null);
        _atacante.doJogador = true;
        _atacante.Imortal = _alvo.Imortal = true;
        _atacante.podeLutar = _alvo.podeLutar = false; // a luta não anda sozinha

        CameraArena.Seguir(cam, _atacante.transform, _alvo.transform, AlturaArena);
    }

    private static void Apagar(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
    }

    private static void Usar(Tecnica t)
    {
        if (_atacante == null || t == null) return;
        _alvo?.RestaurarVitrine();
        _atacante.RestaurarVitrine();
        _atacante.UsarTecnicaDeTeste(t);
    }

    // ------------------------------------------------------------ Janela

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "Escolha o Digimon e o alvo, abra a arena de teste e clique numa técnica para ver o Digimon usando ela.\n" +
            "É a mesma animação, efeitos e acerto da batalha. Ninguém morre, o MP não acaba e a luta não anda sozinha.\n" +
            "Ao sair do Play, a cena que estava aberta volta.", MessageType.Info);

        Atacante = EscolherDigimon("Digimon", Atacante, ref _filtroAtacante);
        Alvo = EscolherDigimon("Alvo", Alvo, ref _filtroAlvo);
        Nivel = EditorGUILayout.IntSlider("Nível", Nivel, 1, 99);
        Distancia = EditorGUILayout.Slider("Distância entre eles", Distancia, 1f, 12f);

        EditorGUILayout.Space();
        if (!EditorApplication.isPlaying)
        {
            if (GUILayout.Button("Abrir arena de teste (entra em Play)", GUILayout.Height(32))) EntrarNaArena();
            EditorGUILayout.Space();
            Lista(CatalogoDigimon.Buscar(Atacante), false);
            return;
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Montar de novo (aplica Digimon, alvo, nível e distância)", GUILayout.Height(26))) MontarArena();
            if (GUILayout.Button("Inverter lados", GUILayout.Height(26), GUILayout.Width(110)))
            {
                var a = Atacante; Atacante = Alvo; Alvo = a;
                MontarArena();
            }
        }
        if (_atacante == null)
        {
            EditorGUILayout.HelpBox("A arena não está montada. Clique em \"Montar de novo\".", MessageType.Warning);
            if (GUILayout.Button("Sair do Play")) EditorApplication.isPlaying = false;
            return;
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Usar todas em sequência"))
            {
                _fila.Clear();
                foreach (var t in _atacante.Repertorio) _fila.Enqueue(t);
                _proximaDaFila = 0;
            }
            if (_fila.Count > 0 && GUILayout.Button($"Parar ({_fila.Count} na fila)", GUILayout.Width(150))) _fila.Clear();
            if (GUILayout.Button("Sair do Play", GUILayout.Width(100))) EditorApplication.isPlaying = false;
        }
        EditorGUILayout.Space();
        Lista(_atacante.Dados != null ? _atacante.Dados.Base : null, true);
    }

    // Fora do Play a lista fica guardada (as técnicas fora do tecnicas.txt são criadas de novo a cada consulta,
    // e as mudanças ainda não salvas se perderiam a cada repintura).
    private List<Tecnica> _listaFora;
    private string _listaForaDe;
    private readonly HashSet<string> _abertas = new HashSet<string>();
    private readonly HashSet<string> _naoSalvas = new HashSet<string>();

    private List<Tecnica> Tecnicas(DigimonBase ficha, bool naArena)
    {
        if (naArena && _atacante != null) return _atacante.Repertorio.ToList();
        var chave = ficha.name + "|" + Nivel;
        if (_listaFora == null || _listaForaDe != chave)
        {
            _listaFora = Tecnica.Repertorio(new Digimon(ficha, Mathf.Max(1, Nivel)));
            _listaForaDe = chave;
        }
        return _listaFora;
    }

    /// <summary>Lê os arquivos de novo (desfaz o que não foi salvo).</summary>
    private void Recarregar()
    {
        Tecnica.RecarregarTabela();
        _listaFora = null;
        _naoSalvas.Clear();
        if (EditorApplication.isPlaying) MontarArena();
    }

    private void Lista(DigimonBase ficha, bool podeUsar)
    {
        if (ficha == null) return;
        var tecnicas = Tecnicas(ficha, podeUsar);
        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField($"Técnicas de {ficha.name} ({tecnicas.Count})", EditorStyles.boldLabel);
            if (_naoSalvas.Count > 0)
            {
                if (GUILayout.Button($"Salvar todas ({_naoSalvas.Count})", GUILayout.Width(130)))
                    foreach (var t in tecnicas.Where(x => _naoSalvas.Contains(x.Nome)).ToList()) Salvar(ficha, t);
                if (GUILayout.Button("Desfazer", GUILayout.Width(70))) { Recarregar(); GUIUtility.ExitGUI(); }
            }
        }
        _rolagem = EditorGUILayout.BeginScrollView(_rolagem);
        foreach (var t in tecnicas)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(!podeUsar))
                        if (GUILayout.Button("Usar", GUILayout.Width(50), GUILayout.Height(34))) { _fila.Clear(); Usar(t); }
                    using (new EditorGUILayout.VerticalScope())
                    {
                        var titulo = (t.Basica ? "Golpe básico" : t.Nome) + (_naoSalvas.Contains(t.Nome) ? "  • não salvo" : "");
                        EditorGUILayout.LabelField(titulo, EditorStyles.boldLabel);
                        var detalhes = $"{Tecnica.NomeTipo(t.Tipo)} · {t.Atributo} · poder {t.Poder} · MP {t.CustoMP}";
                        if (t.Estilo != EstiloTecnica.Padrao) detalhes += $" · {t.Estilo}";
                        detalhes += t.DaTabela ? " · tecnicas.txt" : " · animacoes.txt";
                        EditorGUILayout.LabelField(detalhes, EditorStyles.miniLabel);
                        EscolherAnimacao(ficha, t);
                    }
                    if (t.Cor.HasValue)
                    {
                        var r = GUILayoutUtility.GetRect(18, 18, GUILayout.Width(18));
                        EditorGUI.DrawRect(r, t.Cor.Value);
                    }
                }
                var aberta = _abertas.Contains(t.Nome);
                var abrir = EditorGUILayout.Foldout(aberta, "Configurar", true);
                if (abrir != aberta) { if (abrir) _abertas.Add(t.Nome); else _abertas.Remove(t.Nome); }
                if (abrir) Configurar(ficha, t, podeUsar);
            }
        }
        EditorGUILayout.EndScrollView();
    }

    // ------------------------------------------------------------ Configurar a técnica

    /// <summary>Quantidade padrão de cada estilo (0 = o estilo não usa quantidade).</summary>
    private static int QtdPadrao(Tecnica t)
    {
        switch (t.Estilo)
        {
            case EstiloTecnica.Projetil: return 1;
            case EstiloTecnica.Rajada: return 5;
            case EstiloTecnica.Bolhas: return 5;
            case EstiloTecnica.Relampago: return 2;
            case EstiloTecnica.Chuva: return 6;
            case EstiloTecnica.Onda: return 3;
            case EstiloTecnica.Corte: return t.Poder >= 90 ? 3 : 2;
            case EstiloTecnica.Espinhos: return 2;
            case EstiloTecnica.Torpedo: return 1;
            case EstiloTecnica.Garras: return 2;
            case EstiloTecnica.Missil: return 1;
            case EstiloTecnica.Lasers: return 1;
            case EstiloTecnica.SeteEsferas: return 7;
            case EstiloTecnica.Sopro: return 1;
            case EstiloTecnica.Espiral: return 4;
            case EstiloTecnica.Penas: return 8;
            default: return 0;
        }
    }

    /// <summary>Partes coloridas de cada estilo (a 1ª é a Cor própria; as outras, Cor2 e Cor3).</summary>
    private static string[] PartesCor(Tecnica t)
    {
        switch (t.Estilo)
        {
            case EstiloTecnica.Bolhas: return new[] { "Cor das bolhas", "Cor do vapor" };
            case EstiloTecnica.Projetil:
            case EstiloTecnica.Rajada:
            case EstiloTecnica.EsferaGigante:
                return (t.Atributo == DigimonAttribute.Fire || t.Atributo == DigimonAttribute.Wind) && t.Estilo != EstiloTecnica.Rajada && t.Estilo != EstiloTecnica.EsferaGigante
                    ? new[] { "Cor da bola", "Cor do rastro" } : new[] { "Cor do disparo" };
            case EstiloTecnica.Torpedo: return new[] { "Cor do chifre", "Cor da fumaça", "Cor do estouro" };
            case EstiloTecnica.Raio: return new[] { "Cor do raio", "Cor do miolo" };
            case EstiloTecnica.Relampago: return new[] { "Cor do relâmpago", "Cor do miolo" };
            case EstiloTecnica.Corte: return new[] { "Cor do corte", "Cor do miolo" };
            case EstiloTecnica.Tremor: return new[] { "Cor do tremor", "Cor das pedras" };
            case EstiloTecnica.Garras: return new[] { "Cor das garras", "Cor da borda" };
            case EstiloTecnica.Congelante: return new[] { "Cor do raio", "Cor do gelo" };
            case EstiloTecnica.Missil: return new[] { "Cor do míssil", "Cor da fumaça", "Cor da explosão" };
            case EstiloTecnica.Lasers: return new[] { "Cor dos lasers", "Cor das explosões" };
            case EstiloTecnica.Portal: return new[] { "Cor do portal", "Cor do vórtice" };
            case EstiloTecnica.SeteEsferas: return new[] { "Cor das esferas", "Cor do rastro" };
            case EstiloTecnica.Detonacao: return new[] { "Cor da explosão", "Cor da onda de choque" };
            case EstiloTecnica.Espiral: return new[] { "Cor do fogo", "Cor do rastro (mola)" };
            case EstiloTecnica.Penas: return new[] { "Cor das penas", "Cor do rastro" };
            case EstiloTecnica.Chicote: return new[] { "Cor do golpe", "Cor do veneno" };
            case EstiloTecnica.Sopro: return new[] { "Cor do jato", "Cor do final", "Cor da fumaça" };
            default: return new[] { "Cor própria" };
        }
    }

    /// <summary>Tipos de impacto: padrão (""), nenhum e os efeitos prontos do catálogo VfxBatalha.</summary>
    private static List<string> OpcoesImpacto()
    {
        var lista = new List<string> { "", "nenhum" };
        var lib = VfxBatalha.Atual;
        if (lib != null)
            foreach (var it in lib.Itens)
                if (it != null && it.Prefab != null && !string.IsNullOrEmpty(it.Chave) && !lista.Contains(it.Chave)) lista.Add(it.Chave);
        return lista;
    }

    private static readonly string[] Tipos = { "Physical", "Magic", "Support" };

    private void Configurar(DigimonBase ficha, Tecnica t, bool naArena)
    {
        EditorGUI.indentLevel++;
        EditorGUI.BeginChangeCheck();
        var usaEstilo = !t.Basica && t.Tipo != TipoTecnica.Suporte && t.Estilo != EstiloTecnica.Padrao && t.Estilo != EstiloTecnica.Aura;
        if (t.Basica)
        {
            EditorGUILayout.HelpBox("O golpe básico não tem estilo: dá para mudar a animação, o alcance do acerto e se ele é de longe.", MessageType.None);
            t.FisicoDistancia = EditorGUILayout.Toggle(new GUIContent("Ataque a distância",
                "Ligado: o golpe básico desta espécie é disparado de longe (um tiro na cor do elemento), com dano físico (ATK x DEF). Ex.: Gargomon atirando."), t.FisicoDistancia);
        }
        else
        {
            EditorGUILayout.LabelField("Dados", EditorStyles.miniBoldLabel);
            var tipo = EditorGUILayout.Popup(new GUIContent("Tipo", "Physical = de perto (ATK x DEF); Magic = de longe (ATK+INT x SPI); Support = fortalece o próprio Digimon"),
                System.Array.IndexOf(Tipos, Tecnica.NomeTipo(t.Tipo)), Tipos);
            t.Tipo = Tecnica.LerTipo(Tipos[Mathf.Max(0, tipo)]);
            if (t.Tipo == TipoTecnica.Fisica)
                t.FisicoDistancia = EditorGUILayout.Toggle(new GUIContent("Física a distância",
                    "Ligado: o dano continua físico (ATK x DEF), mas a técnica é disparada de longe como uma Magic (ele não vai até o inimigo). Escolha um estilo de disparo (Projetil, Rajada, Missil...)."), t.FisicoDistancia);
            t.Atributo = (DigimonAttribute)EditorGUILayout.EnumPopup("Elemento", t.Atributo);
            t.Poder = EditorGUILayout.IntSlider(new GUIContent("Poder", "Força da técnica (golpe básico = 30; especiais 55 a 100)"), t.Poder, 0, 200);
            t.CustoMP = EditorGUILayout.IntSlider("Custo de MP", t.CustoMP, 0, 30);

            EditorGUILayout.LabelField("Visual", EditorStyles.miniBoldLabel);
            t.Estilo = (EstiloTecnica)EditorGUILayout.EnumPopup(new GUIContent("Estilo", "Como o ataque aparece e acerta (Padrão = disparo simples / golpe / aura)"), t.Estilo);
            if (t.Estilo == EstiloTecnica.Projetil || t.Estilo == EstiloTecnica.EsferaGigante || t.Estilo == EstiloTecnica.SeteEsferas)
            {
                // De onde sai: padrão (na frente do peito / acima da cabeça), da boca de verdade ou das pontas das caudas.
                string[] origens = { null, "boca", "caudas" };
                string[] rotulosOrigem = { "Padrão", "Boca", "Pontas das caudas" };
                var io = System.Math.Max(0, System.Array.IndexOf(origens, t.Origem));
                io = EditorGUILayout.Popup(new GUIContent("Sai de", "Boca = do focinho do modelo (ex.: Nova Blast do Greymon). Caudas = das pontas das caudas (Kyubimon)."), io, rotulosOrigem);
                t.Origem = origens[io];
            }
            // Uma cor por parte do efeito (bolha + vapor, chifre + fumaça + estouro, raio + miolo...).
            var partes = PartesCor(t);
            for (var i = 0; i < partes.Length; i++)
                using (new EditorGUILayout.HorizontalScope())
                {
                    var atual = i == 0 ? t.Cor : i == 1 ? t.Cor2 : t.Cor3;
                    var dica = i == 0 ? "Desligado = cor do elemento" : "Desligado = a cor padrão desta parte";
                    var tem = EditorGUILayout.Toggle(new GUIContent(partes[i], dica), atual.HasValue);
                    Color? nova = tem ? EditorGUILayout.ColorField(GUIContent.none, atual ?? Color.white, false, false, false, GUILayout.Width(60)) : (Color?)null;
                    if (i == 0) t.Cor = nova; else if (i == 1) t.Cor2 = nova; else t.Cor3 = nova;
                }
            t.Escala = EditorGUILayout.Slider(new GUIContent("Tamanho do efeito", "Tamanho do projétil, da esfera, do raio, do sopro, das agulhas... (1 = normal)"), t.Escala, 0.1f, 4f);
        }

        EditorGUILayout.LabelField("Acerto e ritmo", EditorStyles.miniBoldLabel);
        t.Area = EditorGUILayout.Slider(new GUIContent("Área / alcance do acerto", "Raio em que o golpe acerta: área no chão, abertura do sopro, largura do raio, alcance do golpe (1 = normal)"), t.Area, 0.1f, 5f);
        if (!t.Basica)
        {
            using (new EditorGUI.DisabledScope(!(usaEstilo || t.ADistancia)))
                t.Velocidade = EditorGUILayout.Slider(new GUIContent("Velocidade", "Velocidade do projétil, tornado, investida, meteoros, onda (1 = normal)"), t.Velocidade, 0.1f, 5f);
            using (new EditorGUI.DisabledScope(!(usaEstilo || t.ADistancia)))
                t.Carga = EditorGUILayout.Slider(new GUIContent("Tempo de preparação", "Quanto ele carrega antes de soltar (1 = normal; 0 = na hora)"), t.Carga, 0f, 5f);
            var dispara = t.Estilo == EstiloTecnica.Projetil || t.Estilo == EstiloTecnica.Rajada || t.Estilo == EstiloTecnica.EsferaGigante; // as bolhas flutuam do jeito delas
            using (new EditorGUI.DisabledScope(!dispara))
                t.Arco = EditorGUILayout.Slider(new GUIContent(dispara ? "Curva (parábola)" : "Curva (só disparos)", "Altura do arco do disparo em relação à distância: 0 = reto, 0,15 = parábola baixa, 0,5 = bem alta"), t.Arco, 0f, 1f);
            if (dispara)
            {
                var opcoesProj = OpcoesImpacto();
                var atualProj = string.IsNullOrEmpty(t.Projetil) ? 0 : System.Math.Max(0, opcoesProj.IndexOf(t.Projetil));
                if (!string.IsNullOrEmpty(t.Projetil) && atualProj == 0) { opcoesProj.Add(t.Projetil); atualProj = opcoesProj.Count - 1; }
                var rotulosProj = opcoesProj.Select(o => o == "" ? "Padrão (do elemento)" : o == "nenhum" ? "Nenhum (só a bola de energia)" : o).ToArray();
                var novoProj = EditorGUILayout.Popup(new GUIContent("Efeito do projétil", "Efeito pronto que voa junto com o disparo (ex.: meteoro = bola de meteoro do Pyro Sphere)"), atualProj, rotulosProj);
                t.Projetil = opcoesProj[novoProj] == "" ? null : opcoesProj[novoProj];
            }
            var temRastro = (dispara && t.Estilo != EstiloTecnica.Bolhas && (t.Atributo == DigimonAttribute.Fire || t.Atributo == DigimonAttribute.Wind)) || t.Estilo == EstiloTecnica.Lasers || t.Estilo == EstiloTecnica.SeteEsferas || t.Estilo == EstiloTecnica.Espiral || t.Estilo == EstiloTecnica.Penas;
            using (new EditorGUI.DisabledScope(!temRastro))
            {
                t.Rastro = EditorGUILayout.Slider(new GUIContent(temRastro ? "Largura do rastro" : "Rastro (só fogo, vento e lasers)", "Largura do rastro: fogo atrás da bola, rastros azuis dos mísseis/lasers (1 = normal; 0 = sem rastro)"), t.Rastro, 0f, 4f);
                if (t.Estilo != EstiloTecnica.Espiral) t.RastroComprimento = EditorGUILayout.Slider(new GUIContent("Comprimento do rastro", "Quanto o rastro se estende atrás da bola (1 = normal)"), t.RastroComprimento, 0.1f, 4f);
            }
            if (t.Estilo == EstiloTecnica.Sopro)
            {
                EditorGUILayout.LabelField("Sopro", EditorStyles.miniBoldLabel);
                t.Alcance = EditorGUILayout.Slider(new GUIContent("Alcance do jato", "Comprimento do sopro e até onde ele acerta (1 = até o alvo e um pouco além)"), t.Alcance, 0.2f, 4f);
                t.Duracao = EditorGUILayout.Slider(new GUIContent("Duração do jato", "Quanto tempo o sopro fica saindo (1 = o tempo da animação)"), t.Duracao, 0.2f, 4f);
                t.SaidaAltura = EditorGUILayout.Slider(new GUIContent("Altura da saída", "Sobe (+) ou desce (-) o ponto de onde o sopro sai, em alturas do Digimon"), t.SaidaAltura, -1f, 1f);
                t.SaidaFrente = EditorGUILayout.Slider(new GUIContent("Saída à frente", "Leva para frente (+) ou para trás (-) o ponto de onde o sopro sai"), t.SaidaFrente, -1f, 1f);
                t.SoproInicio = EditorGUILayout.Slider(new GUIContent("Tamanho inicial", "Espessura do jato saindo da boca (1 = normal)"), t.SoproInicio, 0.1f, 4f);
                t.SoproFim = EditorGUILayout.Slider(new GUIContent("Tamanho final", "Espessura do jato na ponta (1 = normal)"), t.SoproFim, 0.1f, 4f);
                t.SemFumaca = EditorGUILayout.Toggle(new GUIContent("Sem fumaça", "Tira a fumaça que sai junto com o jato"), t.SemFumaca);
                EditorGUILayout.LabelField("Tamanho = largura do jato · Área = abertura do cone · Quantidade = acertos durante o jato", EditorStyles.miniLabel);
            }
            if (t.Estilo == EstiloTecnica.Torpedo || t.Estilo == EstiloTecnica.Missil)
                t.SemFumaca = EditorGUILayout.Toggle(new GUIContent("Sem fumaça", "Tira a fumaça atrás do torpedo/míssil"), t.SemFumaca);
            if (t.Estilo == EstiloTecnica.Detonacao)
                t.Opacidade = EditorGUILayout.Slider(new GUIContent("Opacidade da explosão", "1 = normal; menos = mais transparente; mais de 1 = mais sólida"), t.Opacidade, 0.05f, 5f);
            if (t.Estilo == EstiloTecnica.Espiral)
            {
                EditorGUILayout.LabelField("Mola", EditorStyles.miniBoldLabel);
                t.RastroComprimento = EditorGUILayout.Slider(new GUIContent("Comprimento da mola", "Quanto da mola de fogo fica desenhada atrás da bola (1 = normal)"), t.RastroComprimento, 0.1f, 4f);
                t.Quantidade = EditorGUILayout.IntSlider(new GUIContent("Giros da mola (0 = padrão 4)", "Quantas voltas a bola dá até chegar no inimigo"), t.Quantidade, 0, 20);
                t.Diametro = EditorGUILayout.Slider(new GUIContent("Diâmetro da mola", "Largura das voltas da mola (1 = normal)"), t.Diametro, 0.1f, 4f);
                t.DiametroInicio = EditorGUILayout.Slider(new GUIContent("Diâmetro inicial", "Largura das voltas saindo da boca (1 = normal; 0 = começa em ponto)"), t.DiametroInicio, 0f, 4f);
                t.DiametroFim = EditorGUILayout.Slider(new GUIContent("Diâmetro final", "Largura das voltas chegando no inimigo (1 = normal; 0 = termina em ponto)"), t.DiametroFim, 0f, 4f);
            }
            if (t.Estilo == EstiloTecnica.Corte)
            {
                EditorGUILayout.LabelField("Corte", EditorStyles.miniBoldLabel);
                string[] formas = { null, "x", "diagonal", "vertical" };
                string[] nomes = { "Variado (diagonal, invertido, vertical, horizontal)", "Em X", "Diagonal", "Vertical" };
                var atual = System.Array.IndexOf(formas, t.Forma);
                var escolha = EditorGUILayout.Popup(new GUIContent("Tipo de corte", "Como os traços da lâmina aparecem no alvo"), Mathf.Max(0, atual), nomes);
                t.Forma = formas[escolha];
                t.Quantidade = EditorGUILayout.IntSlider(new GUIContent("Cortes (0 = padrão)", "Padrão: 2 (3 com poder 90+); no X são sempre 2"), t.Quantidade, 0, 8);
            }
            if (t.Estilo == EstiloTecnica.Investida)
            {
                EditorGUILayout.LabelField("Investida", EditorStyles.miniBoldLabel);
                var voadora = EditorGUILayout.Toggle(new GUIContent("Chute voador (pegando fogo)", "Pega fogo, pula alto e mergulha num chute voador no inimigo (Fire Rocket)"), t.Forma == "voadora");
                t.Forma = voadora ? "voadora" : (t.Forma == "voadora" ? null : t.Forma);
                if (voadora)
                {
                    t.QuadroPausa = EditorGUILayout.IntSlider(new GUIContent("Congelar no quadro (0 = não)", "A animação vai do quadro 0 até este no pulo e fica parada nele até acertar o inimigo"), t.QuadroPausa, 0, 120);
                    t.GiroFx = EditorGUILayout.Slider(new GUIContent("Inclinação do corpo", "1 = 55° (sem animação própria); 0 = a animação faz a pose"), t.GiroFx, 0f, 2f);
                }
            }
            if (t.Estilo == EstiloTecnica.Golpe)
            {
                EditorGUILayout.LabelField("Golpe", EditorStyles.miniBoldLabel);
                string[] formas = { null, "soco", "uppercut" };
                string[] nomes = { "Normal (bote com impacto)", "Soco com rastro", "Uppercut de fogo" };
                var atual = System.Array.IndexOf(formas, t.Forma);
                var escolha = EditorGUILayout.Popup(new GUIContent("Tipo de golpe", "Soco com rastro: rastro no punho e onda de choque no impacto"), Mathf.Max(0, atual), nomes);
                t.Forma = formas[escolha];
                if (t.Forma == "soco")
                    t.Quantidade = EditorGUILayout.IntSlider(new GUIContent("Socos (0 = padrão)", "Padrão: 1 (3 com poder 90+), alternando as mãos"), t.Quantidade, 0, 8);
            }
            if (t.Estilo == EstiloTecnica.Tornado)
            {
                EditorGUILayout.LabelField("Tornado", EditorStyles.miniBoldLabel);
                var emVolta = EditorGUILayout.Toggle(new GUIContent("Em volta do Digimon", "Ligado: o funil fica em volta dele, ele gira e avança girando contra o inimigo (Terrier Tornado). Desligado: o redemoinho sai e vai até o alvo."), t.Forma == "funil");
                t.Forma = emVolta ? "funil" : (t.Forma == "funil" ? null : t.Forma);
                if (emVolta)
                {
                    t.AlturaFx = EditorGUILayout.Slider(new GUIContent("Altura do tornado", "1 = um pouco mais alto que o Digimon"), t.AlturaFx, 0.2f, 4f);
                    t.Diametro = EditorGUILayout.Slider(new GUIContent("Largura", "Largura geral do funil (1 = normal)"), t.Diametro, 0.2f, 4f);
                    t.DiametroInicio = EditorGUILayout.Slider(new GUIContent("Largura embaixo", "Largura do funil no chão (1 = normal)"), t.DiametroInicio, 0.1f, 4f);
                    t.DiametroFim = EditorGUILayout.Slider(new GUIContent("Largura em cima", "Abertura do funil em cima (1 = normal)"), t.DiametroFim, 0.1f, 4f);
                    t.GiroFx = EditorGUILayout.Slider(new GUIContent("Giro", "Velocidade do giro do funil e do Digimon (1 = normal; 0 = parado)"), t.GiroFx, 0f, 4f);
                    t.Opacidade = EditorGUILayout.Slider(new GUIContent("Opacidade", "1 = normal; menos = mais transparente"), t.Opacidade, 0.05f, 2f);
                    EditorGUILayout.LabelField("Velocidade = rapidez do avanço · Tempo de preparação = girando no lugar · Área = distância do choque · Tamanho do efeito = tudo junto", EditorStyles.wordWrappedMiniLabel);
                }
            }
            var padrao = QtdPadrao(t);
            if (t.Estilo != EstiloTecnica.Espiral)
            using (new EditorGUI.DisabledScope(padrao == 0))
            {
                var rotulo = padrao == 0 ? "Quantidade (esse estilo não usa)" : $"Quantidade (0 = padrão {padrao})";
                t.Quantidade = EditorGUILayout.IntSlider(new GUIContent(rotulo, "Tiros da rajada, bolhas, meteoros, cortes, ondas de espinhos... O dano total é dividido entre eles."), t.Quantidade, 0, 20);
            }
        }
        // Impacto (todas as técnicas, inclusive o golpe básico).
        EditorGUILayout.LabelField("Impacto", EditorStyles.miniBoldLabel);
        var opcoesImpacto = OpcoesImpacto();
        var atualImpacto = string.IsNullOrEmpty(t.Impacto) ? 0 : System.Math.Max(0, opcoesImpacto.IndexOf(t.Impacto));
        if (!string.IsNullOrEmpty(t.Impacto) && atualImpacto == 0) { opcoesImpacto.Add(t.Impacto); atualImpacto = opcoesImpacto.Count - 1; }
        var rotulosImpacto = opcoesImpacto.Select(o => o == "" ? "Padrão (do elemento)" : o == "nenhum" ? "Nenhum" : o).ToArray();
        var novoImpacto = EditorGUILayout.Popup(new GUIContent("Tipo de impacto", "Efeito que aparece no alvo quando a técnica acerta"), atualImpacto, rotulosImpacto);
        t.Impacto = opcoesImpacto[novoImpacto] == "" ? null : opcoesImpacto[novoImpacto];
        using (new EditorGUILayout.HorizontalScope())
        {
            var temCorImpacto = EditorGUILayout.Toggle(new GUIContent("Cor do impacto", "Desligado = a cor da técnica / do elemento"), t.CorImpacto.HasValue);
            t.CorImpacto = temCorImpacto ? EditorGUILayout.ColorField(GUIContent.none, t.CorImpacto ?? Color.white, false, false, false, GUILayout.Width(60)) : (Color?)null;
        }
        using (new EditorGUI.DisabledScope(t.Impacto == "nenhum"))
            t.ImpactoTamanho = EditorGUILayout.Slider(new GUIContent("Tamanho do impacto", "1 = normal"), t.ImpactoTamanho, 0.1f, 4f);
        t.SomImpacto = EscolherSom(new GUIContent("Som do impacto", "Som quando o efeito / a partícula acerta o alvo. Padrão = golpe genérico pela força do acerto (fraco, médio, forte, crítico)."), t.SomImpacto, ficha, t, 2);
        // Som: o grito do Digimon e o efeito sonoro quando ele usa a técnica (Resources/Sons).
        EditorGUILayout.LabelField("Som", EditorStyles.miniBoldLabel);
        t.Voz = EscolherSom(new GUIContent("Grito (voz)", "Voz do Digimon ao usar a técnica. Padrão = o grito de especial da espécie (Sons/Digimon/<espécie>)."), t.Voz, ficha, t, 0);
        t.Som = EscolherSom(new GUIContent("Efeito sonoro", "Som do efeito ao usar a técnica. Padrão = o efeito de especial da espécie; sem ele, um 'whoosh' nos golpes de perto."), t.Som, ficha, t, 1);
        t.SomLoop = EscolherSom(new GUIContent("Som em loop", "Som contínuo enquanto o efeito dura (sopro, raio, tornado...). No Sopro ele só toca enquanto a partícula está saindo. Padrão = nenhum."), t.SomLoop, ficha, t, 3);
        if (EditorGUI.EndChangeCheck()) _naoSalvas.Add(t.Nome);

        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.Space(EditorGUI.indentLevel * 15);
            using (new EditorGUI.DisabledScope(!naArena))
                if (GUILayout.Button("Testar")) { _fila.Clear(); Usar(t); }
            if (GUILayout.Button("Valores normais"))
            {
                t.Escala = t.Area = t.Velocidade = t.Carga = 1f;
                t.Quantidade = 0;
                t.Arco = 0f;
                t.Rastro = t.RastroComprimento = 1f;
                t.Alcance = t.Duracao = 1f;
                t.SaidaAltura = t.SaidaFrente = 0f;
                t.SoproInicio = t.SoproFim = 1f;
                t.SemFumaca = false;
                t.ImpactoTamanho = 1f;
                t.Opacidade = 1f;
                t.Diametro = 1f;
                t.DiametroInicio = t.DiametroFim = 1f;
                t.AlturaFx = t.GiroFx = 1f;
                _naoSalvas.Add(t.Nome);
            }
            using (new EditorGUI.DisabledScope(!_naoSalvas.Contains(t.Nome)))
                if (GUILayout.Button("Salvar")) Salvar(ficha, t);
        }
        EditorGUI.indentLevel--;
    }

    // ------------------------------------------------------------ Som de cada técnica

    private readonly Dictionary<DigimonBase, List<string>> _sons = new Dictionary<DigimonBase, List<string>>();

    /// <summary>Lista dos sons (da espécie e os genéricos), com "Padrão" e "Nenhum", e um botão para ouvir.</summary>
    /// <param name="modo">0 = grito (voz), 1 = efeito ao usar, 2 = impacto (quando acerta), 3 = loop enquanto o efeito dura.</param>
    private string EscolherSom(GUIContent rotulo, string atual, DigimonBase ficha, Tecnica t, int modo)
    {
        if (!_sons.TryGetValue(ficha, out var lista))
        {
            lista = new List<string> { "", "-" };
            lista.AddRange(Sons.Todos(ficha));
            _sons[ficha] = lista;
        }
        var i = string.IsNullOrEmpty(atual) ? 0 : lista.IndexOf(atual);
        if (i < 0) { lista.Add(atual); i = lista.Count - 1; }
        // "Sons/Digimon/Agumon/ouch_tlk_1" → submenu "Agumon/ouch_tlk_1"; "Sons/Comum/strong_hit" → "Comum/strong_hit".
        var rotulos = lista.Select(s => s == "" ? (modo == 3 ? "Nenhum (padrão)" : modo == 2 ? "Padrão (golpe pela força)" : "Padrão (da espécie)") : s == "-" ? "Nenhum" :
            s.StartsWith(Sons.PastaDigimon) ? s.Substring(Sons.PastaDigimon.Length) : s.StartsWith("Sons/") ? s.Substring(5) : s).ToArray();
        string novo;
        using (new EditorGUILayout.HorizontalScope())
        {
            novo = lista[EditorGUILayout.Popup(rotulo, i, rotulos)];
            if (GUILayout.Button("▶", GUILayout.Width(28)))
            {
                if (novo == "-" || (modo == 3 && novo == "")) { }
                else if (novo != "") Ouvir(Sons.Clip(novo));
                else
                {
                    // Padrão: o que a batalha tocaria para essa técnica.
                    var lado = t.Tipo == TipoTecnica.Magica ? "side" : t.Tipo == TipoTecnica.Fisica ? "up" : "down";
                    var heavy = t.Nome != null && t.Nome.StartsWith("Heavy Strike", System.StringComparison.OrdinalIgnoreCase);
                    if (modo == 2) Ouvir(Sons.Clip("Sons/Comum/strong_hit"));
                    else if (modo == 0) { if (Tecnica.Especial(t.Nome)) Ouvir(Sons.DoDigimon(ficha, $"fx_special_attack_{lado}_dialog")); else Debug.Log("[Vitrine] Grito só nas técnicas especiais."); }
                    else Ouvir(heavy ? Sons.Clip("Sons/Comum/ironfisthit") : Sons.DoDigimon(ficha, $"fx_special_attack_{lado}_sfx"));
                }
            }
        }
        if (modo < 2 && Sons.DaEspecie(ficha).Length == 0 && i == 0)
            EditorGUILayout.HelpBox($"{ficha.name} ainda não tem sons próprios (Resources/Sons/Digimon/{ficha.name}). Escolha um genérico.", MessageType.None);
        return novo == "" ? null : novo;
    }

    /// <summary>Toca o clip (no Play pelo jogo; fora dele, pela prévia do editor).</summary>
    private static void Ouvir(AudioClip c)
    {
        if (c == null) { Debug.Log("[Vitrine] Sem som para tocar."); return; }
        if (Application.isPlaying) { Sons.Tocar(c); return; }
        var audioUtil = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
        var tocar = audioUtil?.GetMethod("PlayPreviewClip", (System.Reflection.BindingFlags)24, null, new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
        tocar?.Invoke(null, new object[] { c, 0, false });
    }

    /// <summary>Grava a técnica no arquivo dela (tecnicas.txt ou animacoes.txt).</summary>
    private void Salvar(DigimonBase ficha, Tecnica t)
    {
        var ok = t.DaTabela && !t.Basica ? SalvarTabela(ficha, t) : SalvarEspecie(ficha, t);
        if (!ok) return;
        _naoSalvas.Remove(t.Nome);
        Debug.Log($"[Vitrine] {ficha.name} · {t.Nome}: salvo no {(t.DaTabela && !t.Basica ? "tecnicas.txt" : "animacoes.txt")}.");
    }

    // ------------------------------------------------------------ Animação de cada técnica

    private const string Padrao = "Padrão";

    /// <summary>
    /// Lista com as animações do modelo do Digimon, para qualquer técnica (vale só para essa espécie).
    /// Técnicas do tecnicas.txt: vai para a coluna Animacao de lá. As outras (golpe básico, golpes da ficha,
    /// técnicas do elemento): vão para o animacoes.txt.
    /// </summary>
    private void EscolherAnimacao(DigimonBase ficha, Tecnica t)
    {
        var padrao = t.Tipo == TipoTecnica.Fisica ? "attack01" : t.Tipo == TipoTecnica.Suporte ? "attack02" : "special01 no 1º especial, special02 no 2º; attack02 se não tiver";
        var ctrl = Controller(ficha);
        if (ctrl == null) { EditorGUILayout.LabelField("Animação: o Digimon não tem Animator", EditorStyles.miniLabel); return; }
        var opcoes = new List<string> { Padrao };
        opcoes.AddRange(Clipes(ctrl));
        var atual = string.IsNullOrEmpty(t.Animacao) ? Padrao : t.Animacao;
        if (!opcoes.Contains(atual)) opcoes.Add(atual);
        var i = opcoes.IndexOf(atual);
        var rotulos = opcoes.Select(o => o == Padrao ? $"Padrão ({padrao})" : o).ToArray();
        var novo = EditorGUILayout.Popup("Animação", i, rotulos);
        if (novo == i) return;
        var escolha = opcoes[novo] == Padrao ? null : opcoes[novo];
        var existia = escolha == null || ctrl.layers[0].stateMachine.states.Any(s => s.state.name == escolha);
        if (escolha != null && !GarantirEstado(ctrl, escolha))
        {
            Debug.LogWarning($"[Vitrine] {ficha.name}: não achei a animação \"{escolha}\" no modelo.");
            return;
        }
        var naTabela = t.DaTabela && !t.Basica;
        var antes = t.Animacao;
        t.Animacao = escolha; // vale já na arena aberta
        if (!(naTabela ? SalvarTabela(ficha, t) : SalvarEspecie(ficha, t))) { t.Animacao = antes; return; }
        _naoSalvas.Remove(t.Nome); // a linha toda foi gravada (com os outros ajustes também)
        Debug.Log($"[Vitrine] {ficha.name} · {t.Nome}: animação {(escolha ?? "padrão")} (salvo no {(naTabela ? "tecnicas.txt" : "animacoes.txt")}).");
        // Estado novo no Animator: o Digimon que já está na arena só enxerga depois de montar de novo.
        if (!existia && EditorApplication.isPlaying) MontarArena();
    }

    private static UnityEditor.Animations.AnimatorController Controller(DigimonBase f)
    {
        if (f == null || f.Prefab == null) return null;
        var an = f.Prefab.GetComponentInChildren<Animator>();
        var ctrl = an != null ? an.runtimeAnimatorController as UnityEditor.Animations.AnimatorController : null;
        if (ctrl == null && f.Animator != null) ctrl = f.Animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
        return ctrl;
    }

    /// <summary>Animações do FBX do Digimon (o mesmo arquivo do idle), menos idle e move.</summary>
    private static List<string> Clipes(UnityEditor.Animations.AnimatorController ctrl)
    {
        var nomes = new List<string>();
        var sm = ctrl.layers[0].stateMachine;
        var idle = sm.defaultState != null ? sm.defaultState.motion as AnimationClip : null;
        if (idle != null)
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(idle)).OfType<AnimationClip>())
                if (!c.name.StartsWith("__preview") && c.name != "idle" && c.name != "move" && !nomes.Contains(c.name)) nomes.Add(c.name);
        // Estados feitos à mão (ex.: attack01 com a cópia limpa) também valem.
        foreach (var s in sm.states)
            if (s.state.name != "idle" && s.state.name != "move" && !nomes.Contains(s.state.name)) nomes.Add(s.state.name);
        nomes.Sort(System.StringComparer.OrdinalIgnoreCase);
        return nomes;
    }

    /// <summary>Cria o estado com o nome da animação (volta sozinho ao idle), se ele ainda não existir.</summary>
    private static bool GarantirEstado(UnityEditor.Animations.AnimatorController ctrl, string nome)
    {
        var sm = ctrl.layers[0].stateMachine;
        if (sm.states.Any(s => s.state.name == nome)) return true;
        var idle = sm.defaultState;
        var clipIdle = idle != null ? idle.motion as AnimationClip : null;
        if (clipIdle == null) return false;
        var clip = AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GetAssetPath(clipIdle)).OfType<AnimationClip>().FirstOrDefault(c => c.name == nome);
        if (clip == null) return false;
        var estado = sm.AddState(nome, new Vector3(600, 600 + sm.states.Length * 10));
        estado.motion = clip;
        var fim = estado.AddTransition(idle);
        fim.hasExitTime = true;
        fim.exitTime = 0.95f;
        fim.duration = 0.1f;
        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        return true;
    }

    private const string CaminhoTecnicas = "Assets/Resources/Digimons/tecnicas.txt";

    /// <summary>
    /// Regrava a linha "Especie|Nome|Tipo|Elemento|Poder|Custo|Estilo|Cor|Escala|Animacao|Ajustes" da técnica no tecnicas.txt.
    /// </summary>
    public static bool SalvarTabela(DigimonBase ficha, Tecnica t)
    {
        var linhas = System.IO.File.ReadAllLines(CaminhoTecnicas);
        var especie = CatalogoDigimon.Normalizar(ficha.name);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        for (var i = 0; i < linhas.Length; i++)
        {
            var l = linhas[i].Trim();
            if (l.Length == 0 || l.StartsWith("#")) continue;
            var c = l.Split('|').ToList();
            if (c.Count < 2 || CatalogoDigimon.Normalizar(c[0]) != especie || c[1].Trim() != t.Nome) continue;
            while (c.Count < 11) c.Add("");
            c[2] = Tecnica.NomeTipo(t.Tipo);
            c[3] = t.Atributo.ToString();
            c[4] = t.Poder.ToString();
            c[5] = t.CustoMP.ToString();
            c[6] = t.Estilo == EstiloTecnica.Padrao ? "" : t.Estilo.ToString();
            c[7] = t.Cor.HasValue ? "#" + ColorUtility.ToHtmlStringRGB(t.Cor.Value) : "";
            c[8] = Mathf.Approximately(t.Escala, 1f) ? "" : t.Escala.ToString("0.##", inv);
            c[9] = t.Animacao ?? "";
            c[10] = t.TextoAjustes(false);
            // Tira as colunas vazias do fim (fica como as outras linhas: "...|Estilo|Cor").
            while (c.Count > 8 && string.IsNullOrEmpty(c[c.Count - 1].Trim())) c.RemoveAt(c.Count - 1);
            linhas[i] = string.Join("|", c);
            System.IO.File.WriteAllText(CaminhoTecnicas, string.Join("\n", linhas) + "\n", new System.Text.UTF8Encoding(false));
            AssetDatabase.ImportAsset(CaminhoTecnicas);
            Tecnica.RecarregarTabela();
            return true;
        }
        Debug.LogWarning($"[Vitrine] Não achei \"{ficha.name}|{t.Nome}\" no tecnicas.txt.");
        return false;
    }

    /// <summary>
    /// Grava "Especie|Tecnica|Animacao|Ajustes" no animacoes.txt (técnicas fora do tecnicas.txt). Cria o arquivo;
    /// sem animação e sem ajustes, tira a linha.
    /// </summary>
    public static bool SalvarEspecie(DigimonBase ficha, Tecnica t)
    {
        var caminho = Tecnica.CaminhoAnimacoes;
        var linhas = System.IO.File.Exists(caminho)
            ? System.IO.File.ReadAllLines(caminho).ToList()
            : new List<string>();
        linhas.RemoveAll(l => l.TrimStart().StartsWith("#"));
        linhas.Insert(0, "# Animação e ajustes das técnicas que não estão no tecnicas.txt (golpe básico = Attack, golpes da ficha, técnicas do elemento).");
        linhas.Insert(1, "# Formato: Especie|Tecnica|Animacao|Ajustes (ex.: special01|area=1.5;vel=1.2;qtd=3;carga=0.8;estilo=Rajada;poder=60). Editado pela Vitrine de técnicas.");
        var chave = Tecnica.ChaveAnimacao(ficha.name, t.Nome);
        linhas.RemoveAll(l =>
        {
            var c = l.Trim().Split('|');
            return !l.TrimStart().StartsWith("#") && c.Length >= 2 && Tecnica.ChaveAnimacao(c[0], c[1]) == chave;
        });
        var ajustes = t.TextoAjustes(!t.Basica, t.Original);
        if (!string.IsNullOrEmpty(t.Animacao) || ajustes.Length > 0)
            linhas.Add($"{ficha.name}|{t.Nome.Trim()}|{t.Animacao ?? ""}" + (ajustes.Length > 0 ? "|" + ajustes : ""));
        System.IO.File.WriteAllText(caminho, string.Join("\n", linhas.Where(l => l.Trim().Length > 0)) + "\n", new System.Text.UTF8Encoding(false));
        AssetDatabase.ImportAsset(caminho);
        Tecnica.RecarregarTabela();
        return true;
    }


    /// <summary>Campo de busca + lista de Digimon que batem com a busca.</summary>
    private string EscolherDigimon(string rotulo, string atual, ref string filtro)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            filtro = EditorGUILayout.TextField(rotulo, filtro);
            var busca = filtro;
            var lista = _fichas.Where(f => string.IsNullOrEmpty(busca) || f.name.IndexOf(busca, System.StringComparison.OrdinalIgnoreCase) >= 0)
                .Select(f => f.name).ToList();
            if (!lista.Contains(atual)) lista.Insert(0, atual);
            var i = Mathf.Max(0, lista.IndexOf(atual));
            i = EditorGUILayout.Popup(i, lista.ToArray(), GUILayout.Width(180));
            return lista.Count > 0 ? lista[i] : atual;
        }
    }
}
