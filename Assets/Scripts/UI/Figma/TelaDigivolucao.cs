using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sequência de digivolução em 3D, no estilo da abertura do anime (Adventure):
/// 1. a forma antiga em cima de um disco de luz, dentro do cilindro com o nome dela girando: "X digivolve to...";
/// 2. a energia na cor do elemento sobe do disco, o cilindro acelera e o Digimon pisca em silhueta branca;
/// 3. as silhuetas da forma antiga e da nova se alternam cada vez mais rápido;
/// 4. clarão branco: a espécie muda, o cilindro passa a ter o nome novo e a câmera sobe dos pés à cabeça;
/// 5. a câmera se afasta, sai uma chuva de dados e o nome novo "bate" na tela.
/// O cenário, o Digimon e o cilindro de nomes são os da janela "New Digimon discovered!" (<see cref="TelaDescoberta"/>).
/// Ao terminar, a espécie do parceiro já mudou.
/// </summary>
public class TelaDigivolucao : TelaFigma
{
    private const int Camada = 31;           // a mesma camada dos retratos (só as câmeras deles a desenham)
    private const float RaioCilindro = 1.3f;
    private const float AlturaVelha = 1f, AlturaNova = 1.3f;

    private DigimonSalvo _d;
    private DigimonBase _velha, _nova;
    private Action<DigimonBase> _aoTerminar;
    private Color _corElemento = Color.cyan;

    // Estúdio 3D
    private GameObject _estudio;
    private Transform _raiz;
    private Camera _cam;
    private RenderTexture _textura;
    private GameObject _modeloVelho, _modeloNovo;
    private List<Transform> _faixas = new List<Transform>();
    private Transform _disco, _aura;
    private Material _matDisco, _matAura, _matSilhueta;
    private readonly List<(Transform t, Material m, float vel, float fase)> _energia = new List<(Transform, Material, float, float)>();
    private readonly Dictionary<Renderer, Material[]> _materiaisOriginais = new Dictionary<Renderer, Material[]>();
    private float _forcaEnergia;   // 0 = parado, 1 = energia subindo a todo vapor
    private float _tremor;         // tremor da câmera
    private Vector3 _camPos, _camAlvo;

    // Interface
    private Image _clarao, _brilhoTela;
    private TMP_Text _titulo, _subtitulo, _texto, _nome;

    /// <summary>Só uma digivolução por vez (evita abrir duas se o perfil mudar no meio).</summary>
    public static bool Acontecendo { get; private set; }

    public static void Abrir(DigimonSalvo d, DigimonBase nova, Action<DigimonBase> aoTerminar = null)
    {
        if (d == null || nova == null || Acontecendo) return;
        var tela = Abrir<TelaDigivolucao>();
        tela._d = d;
        tela._velha = d.Ficha;
        tela._nova = nova;
        tela._aoTerminar = aoTerminar;
        tela._corElemento = CorDoElemento(nova.Atribute);
        Acontecendo = true;
        tela.StartCoroutine(tela.Animar());
    }

    protected override void Construir()
    {
        Titulo = "Digivolution";
        var preto = FigmaUI.Ret(Raiz, "Preto", 0, 0, 1, 1);
        FigmaUI.TelaCheia(preto);
        FigmaUI.Imagem(preto, null, Color.black).raycastTarget = true; // bloqueia toques no que está atrás

        // A cena 3D ocupa a tela toda (a textura é criada na proporção da tela em Animar).
        var foto = FigmaUI.Ret(Raiz, "Cena3D", 0, 0, 1, 1);
        FigmaUI.TelaCheia(foto);
        foto.gameObject.AddComponent<RawImage>().raycastTarget = false;

        // Brilho na cor do elemento por cima da cena (a "energia" tingindo a tela, como no anime).
        var brilho = FigmaUI.Ret(Raiz, "BrilhoTela", 0, 0, 1, 1);
        FigmaUI.TelaCheia(brilho);
        _brilhoTela = FigmaUI.Imagem(brilho, Formas.Brilho(), new Color(1, 1, 1, 0));
        _brilhoTela.rectTransform.localScale = new Vector3(1.6f, 1.2f, 1f);

        _titulo = FigmaUI.TextoEm(Raiz, 0, 110f, FigmaUI.Largura, 110f, "DIGIVOLUTION", 96f, FigmaUI.Peso.Negrito);
        var digicode = Fonte("digicode_bold");
        if (digicode != null) _titulo.font = digicode;
        _subtitulo = FigmaUI.TextoEm(Raiz, 0, 225f, FigmaUI.Largura, 60f, "Digivolution", 44f, FigmaUI.Peso.Negrito);
        _texto = FigmaUI.TextoEm(Raiz, 60f, 1640f, 909f, 140f, "", 54f, FigmaUI.Peso.Negrito);
        _texto.textWrappingMode = TextWrappingModes.Normal;
        _nome = FigmaUI.TextoEm(Raiz, 0, 1760f, FigmaUI.Largura, 150f, "", 110f, FigmaUI.Peso.Negrito);
        foreach (var t in new[] { _titulo, _subtitulo, _texto, _nome })
        {
            t.color = Color.white;
            t.outlineWidth = 0.18f; // contorno escuro: lê sobre o clarão e sobre a energia
            t.outlineColor = new Color32(0, 0, 0, 200);
        }
        _clarao = FigmaUI.Imagem(Cheia("Clarao"), null, new Color(1, 1, 1, 0));
    }

    private RectTransform Cheia(string nome)
    {
        var rt = FigmaUI.Ret(Raiz, nome, 0, 0, 1, 1);
        FigmaUI.TelaCheia(rt);
        return rt;
    }

    private static readonly Dictionary<string, TMP_FontAsset> _fontes = new Dictionary<string, TMP_FontAsset>();

    /// <summary>Fonte de Resources/Fontes como fonte do TextMeshPro (criada uma vez, dinâmica).</summary>
    private static TMP_FontAsset Fonte(string nome)
    {
        if (_fontes.TryGetValue(nome, out var f) && f != null) return f;
        var ttf = Resources.Load<Font>("Fontes/" + nome);
        f = ttf != null ? TMP_FontAsset.CreateFontAsset(ttf) : null;
        _fontes[nome] = f;
        return f;
    }

    // ------------------------------------------------------------ Estúdio 3D

    private void MontarEstudio()
    {
        var cor = _corElemento;
        _estudio = new GameObject("EstudioDigivolucao");
        _estudio.transform.position = new Vector3(400f, -1000f, 0f);
        _raiz = _estudio.transform;

        var alto = 1600;
        var largo = Mathf.Clamp(Mathf.RoundToInt(alto * (float)Screen.width / Mathf.Max(1, Screen.height)), 600, 2400);
        _textura = new RenderTexture(largo, alto, 24, TelaDescoberta.FormatoSemAlfa) { name = "Digivolucao", antiAliasing = 2 };
        _textura.Create();
        Raiz.Find("Cena3D").GetComponent<RawImage>().texture = _textura;

        _cam = new GameObject("Camera").AddComponent<Camera>();
        _cam.transform.SetParent(_raiz, false);
        _cam.cullingMask = 1 << Camada;
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = Color.Lerp(cor, Color.black, 0.85f);
        _cam.fieldOfView = 46f;
        _cam.nearClipPlane = 0.05f;
        _cam.farClipPlane = 60f;
        _cam.targetTexture = _textura;
        _cam.gameObject.AddComponent<CameraSemNevoa>();
        foreach (var c in Camera.allCameras)
            if (c != _cam && c.GetComponentInParent<RetratoVivo>() == null) c.cullingMask &= ~(1 << Camada);

        var luz = new GameObject("Luz").AddComponent<Light>();
        luz.transform.SetParent(_raiz, false);
        luz.type = LightType.Directional;
        luz.intensity = 1.1f;
        luz.cullingMask = 1 << Camada;
        luz.transform.rotation = Quaternion.Euler(30f, -30f, 0f);
        var contorno = new GameObject("LuzContorno").AddComponent<Light>();
        contorno.transform.SetParent(_raiz, false);
        contorno.type = LightType.Directional;
        contorno.color = Color.Lerp(cor, Color.white, 0.35f);
        contorno.intensity = 1.2f;
        contorno.cullingMask = 1 << Camada;
        contorno.transform.rotation = Quaternion.Euler(20f, 160f, 0f);

        TelaDescoberta.MontarFundo(_raiz, Color.Lerp(cor, Color.black, 0.35f));

        // Disco de luz branca no chão, embaixo do Digimon.
        _matDisco = Formas.MaterialSemLuz(new Color(1, 1, 1, 0.5f), Formas.Brilho().texture, true);
        _disco = Quad("Disco", _matDisco);
        _disco.localPosition = new Vector3(0f, 0.015f, 0f);
        _disco.localRotation = Quaternion.Euler(90f, 0f, 0f);
        _disco.localScale = Vector3.one * 2.2f;

        // Aura atrás do Digimon novo (aparece no fim).
        _matAura = Formas.MaterialSemLuz(new Color(cor.r, cor.g, cor.b, 0f), Formas.Brilho().texture, true);
        _aura = Quad("Aura", _matAura);
        _aura.localPosition = new Vector3(0f, AlturaNova * 0.55f, 0.6f);
        _aura.localScale = Vector3.one * 3.2f;

        // Riscos de energia subindo do disco (na cor do elemento, mais claros).
        var claro = Color.Lerp(cor, Color.white, 0.6f);
        for (var i = 0; i < 70; i++)
        {
            var m = Formas.MaterialSemLuz(new Color(claro.r, claro.g, claro.b, 0f), null, true);
            var risco = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(risco.GetComponent<Collider>());
            risco.name = "Energia";
            risco.transform.SetParent(_raiz, false);
            var ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            var dist = UnityEngine.Random.Range(0.25f, 1.15f);
            risco.transform.localPosition = new Vector3(Mathf.Sin(ang) * dist, UnityEngine.Random.Range(0f, 3f), Mathf.Cos(ang) * dist);
            var largura = UnityEngine.Random.Range(0.005f, 0.014f);
            risco.transform.localScale = new Vector3(largura, UnityEngine.Random.Range(0.2f, 0.6f), largura);
            var r = risco.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _energia.Add((risco.transform, m, UnityEngine.Random.Range(1.2f, 3.2f), UnityEngine.Random.Range(0f, 10f)));
        }

        _modeloVelho = TelaDescoberta.MontarDigimon(_velha, _raiz, AlturaVelha);
        _modeloNovo = TelaDescoberta.MontarDigimon(_nova, _raiz, AlturaNova);
        if (_modeloNovo != null) _modeloNovo.SetActive(false);
        _matSilhueta = Formas.MaterialSemLuz(Color.white);
        _faixas = TelaDescoberta.MontarCilindro(_raiz, _velha, _corElemento, RaioCilindro);
        NaCamada(_estudio);
        Mirar(Orbita(-25f, 4.8f, 2.1f), new Vector3(0f, 0.55f, 0f));
    }

    private Transform Quad(string nome, Material m)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(q.GetComponent<Collider>());
        q.name = nome;
        q.transform.SetParent(_raiz, false);
        var r = q.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return q.transform;
    }

    private static void NaCamada(GameObject go)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Camada;
    }

    /// <summary>Ponto em volta do Digimon: ângulo (0 = de frente), distância e altura.</summary>
    private static Vector3 Orbita(float graus, float dist, float altura)
    {
        var a = graus * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(a) * dist, altura, -Mathf.Cos(a) * dist);
    }

    private void Mirar(Vector3 pos, Vector3 alvo)
    {
        _camPos = pos;
        _camAlvo = alvo;
    }

    /// <summary>Troca os materiais do modelo pela silhueta branca (ou devolve os originais).</summary>
    private void Silhueta(GameObject go, bool branca)
    {
        if (go == null) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!_materiaisOriginais.TryGetValue(r, out var originais))
            {
                originais = r.sharedMaterials;
                _materiaisOriginais[r] = originais;
            }
            if (!branca) { r.sharedMaterials = originais; continue; }
            var brancos = new Material[originais.Length];
            for (var i = 0; i < brancos.Length; i++) brancos[i] = _matSilhueta;
            r.sharedMaterials = brancos;
        }
    }

    private void TrocarCilindro(DigimonBase ficha)
    {
        foreach (var f in _faixas) if (f != null) Destroy(f.gameObject);
        _faixas = TelaDescoberta.MontarCilindro(_raiz, ficha, _corElemento, RaioCilindro);
        foreach (var f in _faixas) NaCamada(f.gameObject);
    }

    private void VelocidadeCilindro(float k)
    {
        foreach (var f in _faixas)
        {
            if (f == null) continue;
            var g = f.GetComponent<Girar>();
            if (g != null) g.Multiplicador = k;
        }
    }

    // ------------------------------------------------------------ Movimento

    private void Update()
    {
        if (_cam == null) return;
        var t = Time.unscaledTime;
        var dt = Time.unscaledDeltaTime;

        // Câmera: segue o alvo com suavidade e treme com a energia.
        var tremor = new Vector3(Mathf.PerlinNoise(t * 18f, 0f) - 0.5f, Mathf.PerlinNoise(0f, t * 18f) - 0.5f, 0f) * _tremor * 0.08f;
        _cam.transform.localPosition = Vector3.Lerp(_cam.transform.localPosition, _camPos, 1f - Mathf.Exp(-dt * 6f)) ;
        _cam.transform.LookAt(_raiz.position + _camAlvo + tremor);

        // Energia subindo do disco.
        var cor = Color.Lerp(_corElemento, Color.white, 0.6f);
        foreach (var (tr, m, vel, fase) in _energia)
        {
            var p = tr.localPosition;
            p.y += vel * dt * (0.4f + _forcaEnergia * 1.6f);
            if (p.y > 3.2f) p.y = 0f;
            tr.localPosition = p;
            var a = _forcaEnergia * Mathf.Clamp01(1f - p.y / 3.2f) * (0.6f + 0.4f * Mathf.Sin(t * 7f + fase));
            var c = new Color(cor.r, cor.g, cor.b, a);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }

        // O disco pulsa e cresce com a energia.
        if (_disco != null)
        {
            var pulso = 1f + Mathf.Sin(t * 8f) * 0.05f * _forcaEnergia;
            _disco.localScale = Vector3.one * (2.2f + _forcaEnergia * 1.4f) * pulso;
            var a = 0.45f + _forcaEnergia * 0.55f;
            Cor(_matDisco, new Color(1f, 1f, Mathf.Lerp(1f, 0.85f, _forcaEnergia), a));
        }
        if (_aura != null) _aura.rotation = Quaternion.LookRotation(_aura.position - _cam.transform.position);

        // A tela tinge na cor do elemento.
        var ct = _corElemento;
        _brilhoTela.color = new Color(ct.r, ct.g, ct.b, _forcaEnergia * (0.35f + 0.1f * Mathf.Sin(t * 5f)));
    }

    /// <summary>
    /// O ajuste de contraste do Windows 95 acha que o fundo é cinza e escurece os textos; aqui eles ficam brancos
    /// (sobre a cena 3D escura).
    /// </summary>
    private void LateUpdate()
    {
        foreach (var t in new[] { _titulo, _subtitulo, _texto, _nome })
            if (t != null && (t.color.r < 0.99f || t.color.g < 0.99f)) t.color = new Color(1f, 1f, 1f, t.color.a);
    }

    private static void Cor(Material m, Color c)
    {
        if (m == null) return;
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
    }

    // ------------------------------------------------------------ Sequência

    private static string Nome(DigimonBase f) => f != null ? f.Name.Trim() : "?";

    /// <summary>Anima um valor de 0 a 1 em <paramref name="duracao"/> segundos (tempo real), chamando <paramref name="passo"/>.</summary>
    private static IEnumerator Durante(float duracao, Action<float> passo)
    {
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / duracao)
        {
            passo(t);
            yield return null;
        }
        passo(1f);
    }

    private static float Suave(float k) => k * k * (3f - 2f * k);

    private IEnumerator Animar()
    {
        MontarEstudio();
        _cam.transform.localPosition = _camPos;
        _texto.text = $"{Nome(_velha)} digivolve to...";
        _nome.text = "";

        // 1. Abertura: sai do preto, a câmera gira devagar em volta da forma antiga no disco de luz.
        _clarao.color = Color.black;
        yield return Durante(2.4f, k =>
        {
            _clarao.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(k * 2.5f));
            Mirar(Orbita(Mathf.Lerp(-25f, 0f, Suave(k)), 4.8f, 2.1f), new Vector3(0f, 0.55f, 0f));
        });
        _clarao.color = new Color(1, 1, 1, 0);

        // 2. A energia sobe, o cilindro acelera e o Digimon começa a brilhar.
        var piscadas = 0f;
        yield return Durante(3f, k =>
        {
            _forcaEnergia = Suave(k);
            _tremor = k * 0.6f;
            VelocidadeCilindro(1f + k * 4f);
            Mirar(Orbita(Mathf.Lerp(0f, 12f, k), Mathf.Lerp(4.8f, 3.7f, Suave(k)), Mathf.Lerp(2.1f, 1.45f, k)), new Vector3(0f, 0.6f, 0f));
            // Pisca em branco cada vez mais vezes.
            piscadas += Time.unscaledDeltaTime * Mathf.Lerp(1.5f, 9f, k);
            Silhueta(_modeloVelho, k > 0.25f && Mathf.Repeat(piscadas, 1f) < Mathf.Lerp(0.2f, 0.7f, k));
        });
        Silhueta(_modeloVelho, true);

        // 3. Silhuetas: a forma antiga e a nova se alternam, cada vez mais rápido.
        Silhueta(_modeloNovo, true);
        var intervalo = 0.32f;
        for (var i = 0; i < 16; i++)
        {
            var nova = i % 2 == 1;
            if (_modeloVelho != null) _modeloVelho.SetActive(!nova);
            if (_modeloNovo != null) _modeloNovo.SetActive(nova);
            _tremor = 0.6f + i * 0.03f;
            Mirar(Orbita(12f - i * 0.8f, Mathf.Lerp(3.7f, 3.2f, i / 15f), 1.45f), new Vector3(0f, 0.7f, 0f));
            yield return new WaitForSecondsRealtime(intervalo);
            intervalo = Mathf.Max(0.05f, intervalo * 0.82f);
        }

        // 4. Clarão: no auge, a espécie muda.
        yield return Durante(0.18f, k => _clarao.color = new Color(1, 1, 1, k));
        Digivolucao.Aplicar(_d, _nova);
        Sons.Tocar("Sons/Comum/able_to_evolve", 0.8f);
        Sons.Digimon(_nova, "intro", 0.9f); // a forma nova se apresenta
        if (_modeloVelho != null) _modeloVelho.SetActive(false);
        if (_modeloNovo != null) { _modeloNovo.SetActive(true); Silhueta(_modeloNovo, false); }
        TrocarCilindro(_nova);
        VelocidadeCilindro(1.6f);
        _forcaEnergia = 0.35f;
        _tremor = 0f;
        _texto.text = "";
        _titulo.gameObject.SetActive(false);
        _subtitulo.gameObject.SetActive(false);

        // A câmera vai para os pés e sobe até a cabeça (com o nome novo girando em volta).
        var baixo = new Vector3(0.35f, 0.12f, -2.1f);
        var cima = new Vector3(-0.15f, AlturaNova * 0.95f, -2.3f);
        _camPos = baixo;
        _camAlvo = new Vector3(0f, 0.12f, 0f);
        _cam.transform.localPosition = baixo;
        _cam.transform.LookAt(_raiz.position + _camAlvo);
        yield return Durante(3f, k =>
        {
            _clarao.color = new Color(1, 1, 1, 1f - Mathf.Clamp01(k * 3f));
            var s = Suave(k);
            _camPos = Vector3.Lerp(baixo, cima, s);
            _cam.transform.localPosition = _camPos; // aqui a câmera vai junto (sem atraso)
            _camAlvo = new Vector3(0f, Mathf.Lerp(0.12f, AlturaNova * 0.9f, s), 0f);
        });

        // 5. Se afasta para o plano inteiro: chuva de dados, aura e o nome novo batendo na tela.
        Cor(_matAura, new Color(_corElemento.r, _corElemento.g, _corElemento.b, 0f));
        StartCoroutine(Estilhacos(60));
        yield return Durante(1.1f, k =>
        {
            Mirar(Orbita(Mathf.Lerp(-10f, 0f, k), 4.6f, 1.5f), new Vector3(0f, 0.75f, 0f));
            Cor(_matAura, new Color(_corElemento.r, _corElemento.g, _corElemento.b, 0.7f * k));
            _forcaEnergia = Mathf.Lerp(0.35f, 0.15f, k);
        });
        StartCoroutine(GirarDevagar());

        _nome.text = $"{Nome(_nova)}!";
        yield return Durante(0.25f, k =>
        {
            _nome.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, k);
            _nome.alpha = k;
        });
        _texto.text = $"{Nome(_velha)} digivolved into";
        yield return new WaitForSecondsRealtime(0.9f);

        if (TemaUI.Win95)
        {
            // Tema Windows 95: o resultado e o OK numa janela (o nome que "bateu" na tela dá lugar a ela).
            _texto.gameObject.SetActive(false);
            _nome.gameObject.SetActive(false);
            var janela = FigmaUI.Ret(Raiz, "JanelaResultado", (FigmaUI.Largura - 740f) / 2f, 1660f, 740f, 440f);
            var miolo = FigmaUI.Janela(janela, "Digivolution complete", null, 52f);
            var icone = FigmaUI.Local(miolo, "Icone", 34f, 40f, 32f * Win95UI.Pixel, 32f * Win95UI.Pixel);
            FigmaUI.Imagem(icone, Win95UI.Icone("cd")).preserveAspect = true;
            var t = FigmaUI.Texto(miolo, $"{Nome(_velha)} digivolved into\n<size=160%><b>{Nome(_nova)}!</b></size>", 34f, FigmaUI.Peso.Normal,
                TextAlignmentOptions.TopLeft, false);
            FigmaUI.Esticar(t.rectTransform);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.rectTransform.offsetMin = new Vector2(34f + 32f * Win95UI.Pixel + 30f, 130f);
            t.rectTransform.offsetMax = new Vector2(-30f, -40f);
            var ok = FigmaUI.Local(miolo, "OK", 0, 0, 260f, 86f);
            ok.anchorMin = ok.anchorMax = new Vector2(0.5f, 0f);
            ok.pivot = new Vector2(0.5f, 0f);
            ok.anchoredPosition = new Vector2(0f, 26f);
            FigmaUI.BotaoWin95(ok, "OK", 34f, Concluir);
            yield break;
        }
        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 1950f, Concluir, "OK");
    }

    /// <summary>Depois da revelação, a câmera continua girando bem devagar em volta do Digimon novo.</summary>
    private IEnumerator GirarDevagar()
    {
        var inicio = Time.unscaledTime;
        while (true)
        {
            var g = Mathf.Sin((Time.unscaledTime - inicio) * 0.35f) * 18f;
            Mirar(Orbita(g, 4.6f, 1.5f), new Vector3(0f, 0.75f, 0f));
            yield return null;
        }
    }

    /// <summary>Pedaços de dados (quadradinhos na cor do elemento e brancos) saindo do Digimon e caindo devagar.</summary>
    private IEnumerator Estilhacos(int quantos)
    {
        var lista = new List<(Transform t, Material m, Vector3 vel, Vector3 giro)>();
        for (var i = 0; i < quantos; i++)
        {
            var cor = i % 3 == 0 ? Color.white : Color.Lerp(_corElemento, Color.white, UnityEngine.Random.Range(0.1f, 0.6f));
            var m = Formas.MaterialSemLuz(cor, null, true);
            var q = Quad("Estilhaco", m);
            q.GetComponent<Renderer>().sharedMaterial.SetFloat("_Cull", 0f); // as duas faces
            q.gameObject.layer = Camada;
            q.localPosition = new Vector3(0f, AlturaNova * UnityEngine.Random.Range(0.3f, 0.9f), 0f);
            q.localScale = Vector3.one * UnityEngine.Random.Range(0.03f, 0.09f);
            q.localRotation = UnityEngine.Random.rotation;
            var dir = UnityEngine.Random.onUnitSphere;
            dir.y = Mathf.Abs(dir.y) * 0.8f + 0.2f;
            lista.Add((q, m, dir * UnityEngine.Random.Range(1.2f, 3.2f), UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(90f, 400f)));
        }
        for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 3.5f)
        {
            var dt = Time.unscaledDeltaTime;
            for (var i = 0; i < lista.Count; i++)
            {
                var (t, m, vel, giro) = lista[i];
                if (t == null) continue;
                vel *= 1f - dt * 1.8f;              // freia no ar
                vel += Vector3.down * dt * 0.6f;    // e cai devagar, como penas
                lista[i] = (t, m, vel, giro);
                t.localPosition += vel * dt;
                t.Rotate(giro * dt, Space.Self);
                var c = m.color;
                c.a = 1f - k * k;
                Cor(m, c);
            }
            yield return null;
        }
        foreach (var (t, _, _, _) in lista) if (t != null) Destroy(t.gameObject);
    }

    private static Color CorDoElemento(DigimonAttribute a)
    {
        switch (a)
        {
            case DigimonAttribute.Fire: return new Color(1f, 0.45f, 0.1f);
            case DigimonAttribute.Water: return new Color(0.25f, 0.65f, 1f);
            case DigimonAttribute.Plant: return new Color(0.35f, 0.9f, 0.3f);
            case DigimonAttribute.Electric: return new Color(1f, 0.9f, 0.2f);
            case DigimonAttribute.Earth: return new Color(0.85f, 0.6f, 0.3f);
            case DigimonAttribute.Wind: return new Color(0.5f, 1f, 0.85f);
            case DigimonAttribute.Light: return new Color(1f, 0.95f, 0.6f);
            case DigimonAttribute.Dark: return new Color(0.6f, 0.25f, 0.9f);
            case DigimonAttribute.Steel: return new Color(0.75f, 0.8f, 0.86f);
            default: return new Color(0.3f, 0.85f, 1f);
        }
    }

    private void Concluir()
    {
        var nova = _nova;
        var aoTerminar = _aoTerminar;
        Fechar();
        aoTerminar?.Invoke(nova);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Acontecendo = false;
        if (_estudio != null) Destroy(_estudio);
        if (_textura != null) { _textura.Release(); Destroy(_textura); }
    }
}
