using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Janela "New Digimon discovered!": ao voltar ao mapa depois de lutar contra uma espécie que o Tamer ainda não
/// conhecia. Mostra o Digimon em 3D (animado) num cenário 3D na cor do elemento dele, com um cilindro de faixas girando
/// em volta com o nome em várias línguas (inglês, Digicode, japonês, coreano, russo e grego).
/// Quem marca a espécie nova é o <see cref="Encontro"/> (antes de registrar no Digidex).
/// </summary>
public class TelaDescoberta : MonoBehaviour
{
    /// <summary>Espécie descoberta na última luta (mostrada quando o mapa abrir).</summary>
    public static DigimonBase Pendente;

    private const int Camada = 31;          // a mesma camada dos retratos (só as câmeras deles a desenham)
    private const float Raio = 1.3f;        // raio do cilindro de nomes (envolve o Digimon)

    private DigimonBase _ficha;
    private GameObject _estudio;
    private RenderTexture _textura;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene cena, LoadSceneMode modo)
    {
        if (cena.name != Cenas.Mapa || Pendente == null) return;
        var f = Pendente;
        Pendente = null;
        Mostrar(f);
    }

    /// <summary>Abre a janela para <paramref name="ficha"/> (espera as outras telas fecharem).</summary>
    public static void Mostrar(DigimonBase ficha)
    {
        if (ficha == null) return;
        new GameObject("TelaDescoberta").AddComponent<TelaDescoberta>()._ficha = ficha;
    }

    private IEnumerator Start()
    {
        // Espera o mapa aparecer e as outras janelas (Status Up, recompensa, diálogo) fecharem.
        yield return new WaitForSecondsRealtime(1f);
        while (TelaCarregamento.Carregando || TelaFigma.Aberta != null || Dialogo.Aberto ||
               FindAnyObjectByType<TelaNivelParceiro>() != null)
            yield return new WaitForSecondsRealtime(0.3f);
        Montar();
    }

    // ------------------------------------------------------------ Janela

    private void Montar()
    {
        var go = new GameObject("UI_Descoberta", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 420;
        UIResponsiva.ConfigurarEscala(go.GetComponent<CanvasScaler>(), new Vector2(1080, 1920));
        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));

        var veu = new GameObject("Veu", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        veu.SetParent(go.transform, false);
        veu.anchorMin = Vector2.zero;
        veu.anchorMax = Vector2.one;
        veu.offsetMin = veu.offsetMax = Vector2.zero;
        veu.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

        const float w = 900f, h = 1180f;
        var janela = new GameObject("Janela", typeof(RectTransform)).GetComponent<RectTransform>();
        janela.SetParent(go.transform, false);
        janela.anchorMin = janela.anchorMax = janela.pivot = new Vector2(0.5f, 0.5f);
        janela.sizeDelta = new Vector2(w, h);
        janela.anchoredPosition = new Vector2(0f, 30f);
        var miolo = FigmaUI.Janela(janela, "New Digimon discovered!", Fechar, 58f);
        janela.gameObject.AddComponent<ContrasteWin95>();

        // Tela 3D (quadrada) com moldura afundada.
        var lado = w - 6f * Win95UI.Pixel - 60f;
        var moldura = FigmaUI.Local(miolo, "Moldura", 30f, 26f, lado, lado);
        FigmaUI.Imagem(moldura, Win95UI.MolduraAfundada);
        var foto = FigmaUI.Local(moldura, "Foto", 0, 0, 1, 1);
        FigmaUI.Esticar(foto);
        foto.offsetMin = new Vector2(2f * Win95UI.Pixel, 2f * Win95UI.Pixel);
        foto.offsetMax = new Vector2(-2f * Win95UI.Pixel, -2f * Win95UI.Pixel);
        var img = foto.gameObject.AddComponent<RawImage>();
        img.raycastTarget = false;
        img.texture = MontarEstudio();

        var nome = _ficha.Name.Trim();
        var texto = FigmaUI.Texto(FigmaUI.Local(miolo, "Texto", 30f, 26f + lado + 18f, lado, 120f),
            $"<b>{nome}</b> was added to your Digidex!", 38f, FigmaUI.Peso.Normal, TextAlignmentOptions.Center, false);
        FigmaUI.Esticar(texto.rectTransform);
        texto.textWrappingMode = TextWrappingModes.Normal;

        var ok = FigmaUI.Local(miolo, "OK", 0, 0, 280f, 90f);
        ok.anchorMin = ok.anchorMax = ok.pivot = new Vector2(0.5f, 0f);
        ok.anchoredPosition = new Vector2(0f, 26f);
        FigmaUI.BotaoWin95(ok, "OK", 36f, Fechar);

        StartCoroutine(Entrar(janela));
    }

    private static IEnumerator Entrar(RectTransform janela)
    {
        for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 0.25f)
        {
            janela.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        janela.localScale = Vector3.one;
    }

    private void Fechar() => Destroy(gameObject);

    private void OnDestroy()
    {
        if (_estudio != null) Destroy(_estudio);
        if (_textura != null) { _textura.Release(); Destroy(_textura); }
    }

    // ------------------------------------------------------------ Estúdio 3D

    /// <summary>
    /// Textura da cena 3D sem canal alfa: as peças transparentes (letras, brilhos) apagariam o alfa e o fundo da
    /// interface apareceria por trás delas (riscos pretos).
    /// </summary>
    public static RenderTextureFormat FormatoSemAlfa =>
        SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGB111110Float) ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.RGB565;

    private Texture MontarEstudio()
    {
        var cor = TelaStorage.CorForteDoElemento(_ficha);
        cor.a = 1f;
        _estudio = new GameObject("EstudioDescoberta");
        _estudio.transform.position = new Vector3(-200f, -1000f, 0f);
        var raiz = _estudio.transform;

        _textura = new RenderTexture(1024, 1024, 24, FormatoSemAlfa) { name = "Descoberta", antiAliasing = 2 };
        _textura.Create();
        var cam = new GameObject("Camera").AddComponent<Camera>();
        cam.transform.SetParent(raiz, false);
        cam.cullingMask = 1 << Camada;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.Lerp(cor, Color.black, 0.55f);
        cam.fieldOfView = 33f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 60f;
        cam.targetTexture = _textura;
        cam.transform.localPosition = new Vector3(0f, 1.05f, -4.7f);
        cam.transform.LookAt(raiz.position + new Vector3(0f, 0.72f, 0f));
        cam.gameObject.AddComponent<CameraSemNevoa>();
        foreach (var c in Camera.allCameras)
            if (c != cam && c.GetComponentInParent<RetratoVivo>() == null) c.cullingMask &= ~(1 << Camada);

        var luz = new GameObject("Luz").AddComponent<Light>();
        luz.transform.SetParent(raiz, false);
        luz.type = LightType.Directional;
        luz.intensity = 1.1f;
        luz.cullingMask = 1 << Camada;
        luz.transform.rotation = Quaternion.Euler(30f, -30f, 0f);
        // Luz de contorno na cor do elemento, por trás: separa o Digimon do fundo.
        var contorno = new GameObject("LuzContorno").AddComponent<Light>();
        contorno.transform.SetParent(raiz, false);
        contorno.type = LightType.Directional;
        contorno.color = Color.Lerp(cor, Color.white, 0.35f);
        contorno.intensity = 0.9f;
        contorno.cullingMask = 1 << Camada;
        contorno.transform.rotation = Quaternion.Euler(20f, 160f, 0f);

        MontarFundo(raiz, cor);
        MontarDigimon(_ficha, raiz, 1.25f);
        MontarCilindro(raiz, _ficha, cor);
        foreach (var t in _estudio.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Camada;
        return _textura;
    }

    /// <summary>Cenário 3D na cor do elemento: céu em degradê, chão escuro com anéis de dados girando, sombra, blocos
    /// flutuando e feixes de luz ao fundo.</summary>
    public static void MontarFundo(Transform raiz, Color cor)
    {
        var rnd = new System.Random(7);
        float A(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        // Céu: degradê do claro (alto) ao escuro (horizonte).
        var ceu = new GameObject("Ceu").transform;
        ceu.SetParent(raiz, false);
        ceu.localPosition = new Vector3(0f, 2.5f, 10f);
        var malha = new Mesh { name = "CeuDegrade" };
        malha.vertices = new[] { new Vector3(-14f, -7f, 0f), new Vector3(14f, -7f, 0f), new Vector3(-14f, 8f, 0f), new Vector3(14f, 8f, 0f) };
        var baixo = Color.Lerp(cor, Color.black, 0.75f);
        var alto = Color.Lerp(cor, Color.white, 0.1f);
        malha.colors = new[] { baixo, baixo, alto, alto };
        malha.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        ceu.gameObject.AddComponent<MeshFilter>().sharedMesh = malha;
        var shaderCeu = Resources.Load<Shader>("Shaders/CeuSemNevoa");
        ceu.gameObject.AddComponent<MeshRenderer>().sharedMaterial = shaderCeu != null ? new Material(shaderCeu) : Formas.MaterialSemLuz(alto);

        // Chão escuro e grande (a borda vira o horizonte) e a sombra embaixo do Digimon.
        var chao = Peca(raiz, PrimitiveType.Cylinder, Color.Lerp(cor, Color.black, 0.82f));
        chao.localPosition = new Vector3(0f, -0.02f, 2f);
        chao.localScale = new Vector3(11f, 0.01f, 11f);
        var sombra = Peca(raiz, PrimitiveType.Cylinder, Color.Lerp(cor, Color.black, 0.94f));
        sombra.localPosition = new Vector3(0f, -0.008f, 0f);
        sombra.localScale = new Vector3(1.1f, 0.004f, 0.85f);

        // Anéis de traços no chão, girando para lados alternados.
        float[] raios = { 0.85f, Raio + 0.05f, 2.2f };
        for (var r = 0; r < raios.Length; r++)
        {
            var anel = new GameObject("Anel_" + r).transform;
            anel.SetParent(raiz, false);
            anel.gameObject.AddComponent<Girar>().Configurar(Vector3.up, (r % 2 == 0 ? 1f : -1f) * (14f - r * 3f));
            var tracos = 20 + r * 12;
            var corAnel = Color.Lerp(cor, Color.white, 0.5f - r * 0.12f);
            for (var i = 0; i < tracos; i++)
            {
                if (i % 7 == 6) continue; // falhas no anel, estilo dados
                var ang = i * Mathf.PI * 2f / tracos;
                var traco = Peca(anel, PrimitiveType.Cube, corAnel);
                traco.localPosition = new Vector3(Mathf.Sin(ang) * raios[r], 0f, Mathf.Cos(ang) * raios[r]);
                traco.localRotation = Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f);
                traco.localScale = new Vector3(raios[r] * 2f * Mathf.PI / tracos * 0.6f, 0.006f, 0.04f);
            }
        }

        // Blocos de dados flutuando e girando, atrás e dos lados.
        for (var i = 0; i < 46; i++)
        {
            var bloco = Peca(raiz, PrimitiveType.Cube, Color.Lerp(cor, i % 3 == 0 ? Color.white : Color.black, A(0.05f, 0.45f)));
            var ang = A(-1.5f, 1.5f);
            var dist = A(3.2f, 8f);
            bloco.localPosition = new Vector3(Mathf.Sin(ang) * dist, A(0.2f, 4.2f), Mathf.Cos(ang) * dist);
            bloco.localScale = Vector3.one * A(0.06f, 0.3f);
            bloco.localRotation = Quaternion.Euler(A(0, 360), A(0, 360), A(0, 360));
            bloco.gameObject.AddComponent<Girar>().Configurar(new Vector3(A(-1, 1), A(-1, 1), A(-1, 1)).normalized, A(20f, 70f));
            bloco.gameObject.AddComponent<Flutuar>().Configurar(A(0.05f, 0.18f), A(0.4f, 1.1f), A(0f, 6f));
        }
        // Feixes de luz finos ao fundo.
        for (var i = 0; i < 8; i++)
        {
            var pilar = Peca(raiz, PrimitiveType.Cube, Color.Lerp(cor, Color.white, A(0.3f, 0.7f)));
            var ang = A(-1.1f, 1.1f);
            var dist = A(4f, 7.5f);
            var altura = A(3f, 8f);
            pilar.localPosition = new Vector3(Mathf.Sin(ang) * dist, altura / 2f - 0.1f, Mathf.Cos(ang) * dist);
            pilar.localScale = new Vector3(0.035f, altura, 0.035f);
            pilar.gameObject.AddComponent<Flutuar>().Configurar(A(0.1f, 0.3f), A(0.3f, 0.7f), A(0f, 6f));
        }
    }

    public static Transform Peca(Transform pai, PrimitiveType tipo, Color cor)
    {
        var go = GameObject.CreatePrimitive(tipo);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(pai, false);
        var r = go.GetComponent<Renderer>();
        r.sharedMaterial = Formas.MaterialSemLuz(cor);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    /// <summary>O Digimon animado, com <paramref name="altura"/> de altura, pés no chão, no centro e de frente para a câmera.</summary>
    public static GameObject MontarDigimon(DigimonBase ficha, Transform raiz, float altura)
    {
        if (ficha == null || ficha.Prefab == null) return null;
        var go = Instantiate(ficha.Prefab, raiz);
        foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
        var anim = go.GetComponentInChildren<Animator>();
        if (anim != null)
        {
            anim.enabled = true;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (anim.runtimeAnimatorController == null && ficha.Animator != null) anim.runtimeAnimatorController = ficha.Animator.runtimeAnimatorController;
        }
        // Altura 1, pés no chão, no centro, de frente para a câmera.
        var t = go.transform;
        t.localPosition = Vector3.zero;
        t.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var b = RetratoDigimon.LimitesReais(go, out var ok);
        if (ok && b.size.y > 1e-6f)
        {
            t.localScale *= altura / b.size.y;
            b = RetratoDigimon.LimitesReais(go, out ok);
            if (ok) t.position += new Vector3(raiz.position.x - b.center.x, raiz.position.y - b.min.y, raiz.position.z - b.center.z);
        }
        return go;
    }

    // ------------------------------------------------------------ Cilindro de nomes

    private static readonly Dictionary<string, TMP_FontAsset> _fontes = new Dictionary<string, TMP_FontAsset>();

    private static TMP_FontAsset Fonte(string nome)
    {
        if (string.IsNullOrEmpty(nome)) return EstiloUI.Atual != null ? EstiloUI.Atual.FonteNegrito : null;
        if (_fontes.TryGetValue(nome, out var f) && f != null) return f;
        var ttf = Resources.Load<Font>("Fontes/" + nome);
        f = ttf != null ? TMP_FontAsset.CreateFontAsset(ttf) : null;
        _fontes[nome] = f;
        return f;
    }

    /// <summary>Faixas empilhadas, cada uma com o nome numa língua repetido em volta do Digimon, girando para lados alternados.</summary>
    public static List<Transform> MontarCilindro(Transform raiz, DigimonBase ficha, Color cor, float raio = Raio)
    {
        var lista = new List<Transform>();
        var nome = ficha.Name.Trim();
        var (kana, hangul) = NomesEmLinguas.Japones(nome);
        var faixas = new List<(string texto, string fonte)>
        {
            (nome.ToUpperInvariant(), null),
            (nome.ToUpperInvariant(), "digicode_bold"),
            (kana, "noto_cjk_nomes"),
            (hangul, "noto_cjk_nomes"),
            (NomesEmLinguas.EmCirilico(nome), "noto_cjk_nomes"),
            (NomesEmLinguas.EmGrego(nome), "noto_cjk_nomes"),
        };
        var corTexto = Color.Lerp(Color.white, cor, 0.35f);
        const float passo = 0.25f;
        for (var i = 0; i < faixas.Count; i++)
        {
            var (texto, nomeFonte) = faixas[i];
            if (string.IsNullOrWhiteSpace(texto)) continue;
            var faixa = new GameObject("Faixa_" + i).transform;
            faixa.SetParent(raiz, false);
            lista.Add(faixa);
            faixa.localPosition = new Vector3(0f, 0.12f + i * passo, 0f);
            faixa.localRotation = Quaternion.Euler(0f, i * 37f, 0f);
            faixa.gameObject.AddComponent<Girar>().Configurar(Vector3.up, (i % 2 == 0 ? 1f : -1f) * (16f + i * 2.5f));

            var t = new GameObject("Nome", typeof(RectTransform)).AddComponent<TextMeshPro>();
            t.transform.SetParent(faixa, false);
            var f = Fonte(nomeFonte);
            if (f != null) t.font = f;
            t.fontSize = 1.7f;
            t.alignment = TextAlignmentOptions.MidlineLeft;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.rectTransform.sizeDelta = new Vector2(1f, 0.3f);
            t.color = Color.white;
            // Repete o nome até dar a volta no cilindro (com um separador entre as repetições).
            var unidade = texto + "  •  ";
            var largura = t.GetPreferredValues(unidade).x;
            var vezes = Mathf.Max(1, Mathf.RoundToInt(2f * Mathf.PI * raio / Mathf.Max(0.01f, largura)));
            t.text = string.Concat(System.Linq.Enumerable.Repeat(unidade, vezes));
            t.gameObject.AddComponent<TextoCilindro>().Configurar(t, i % 2 == 0 ? Color.white : corTexto, raio);
        }
        return lista;
    }
}

/// <summary>
/// Faixa de nome do cilindro: dobra o texto em volta do eixo (cada letra na curvatura, dando a volta inteira) e apaga
/// o lado de trás, para não aparecer espelhado atrás do Digimon. Copia a malha do TextMeshPro para uma malha própria
/// (o TMP refaria a malha reta se o atlas da fonte mudasse).
/// </summary>
public class TextoCilindro : MonoBehaviour
{
    private TMP_Text _texto;
    private Color _cor;
    private float _raio;
    private Mesh _malha;
    private float[] _angulo;
    private Color32[] _cores;
    private Camera _cam;

    /// <summary>Transparência geral da faixa (para aparecer e sumir aos poucos).</summary>
    public float Alfa = 1f;

    public void Configurar(TMP_Text texto, Color cor, float raio)
    {
        _texto = texto;
        _cor = cor;
        _raio = raio;
    }

    private void Start()
    {
        if (_texto == null) return;
        _texto.ForceMeshUpdate();
        var origem = _texto.textInfo.meshInfo[0];
        var n = _texto.textInfo.characterCount;
        if (n == 0) return;

        // Largura total (do começo da primeira letra ao fim da última, mais o espaço que fecha a volta).
        float min = float.MaxValue, max = float.MinValue;
        for (var c = 0; c < n; c++)
        {
            var ch = _texto.textInfo.characterInfo[c];
            min = Mathf.Min(min, ch.origin);
            max = Mathf.Max(max, ch.xAdvance);
        }
        var largura = Mathf.Max(0.01f, max - min);

        // A malha do TMP tem os vértices de todas as letras (o array pode ter sobras zeradas no fim).
        var fonte = origem.mesh;
        var posicoes = fonte.vertices;
        var qtd = posicoes.Length;
        var vert = new Vector3[qtd];
        _angulo = new float[qtd];
        for (var v = 0; v < qtd; v++)
        {
            var p = posicoes[v];
            var ang = (p.x - min) / largura * Mathf.PI * 2f;
            _angulo[v] = ang;
            vert[v] = new Vector3(Mathf.Sin(ang) * _raio, p.y, -Mathf.Cos(ang) * _raio);
        }

        _malha = new Mesh { name = "NomeCurvo" };
        _malha.vertices = vert;
        var uv0 = new List<Vector4>();
        var uv1 = new List<Vector4>();
        fonte.GetUVs(0, uv0);
        fonte.GetUVs(1, uv1);
        if (uv0.Count == qtd) _malha.SetUVs(0, uv0);
        if (uv1.Count == qtd) _malha.SetUVs(1, uv1);
        _cores = new Color32[qtd];
        _malha.colors32 = _cores;
        _malha.triangles = fonte.triangles;
        _malha.bounds = new Bounds(Vector3.zero, new Vector3(_raio * 2.2f, 1f, _raio * 2.2f));

        var material = _texto.fontSharedMaterial;
        _texto.enabled = false;
        var mr = GetComponent<MeshRenderer>();
        if (mr == null) mr = gameObject.AddComponent<MeshRenderer>();
        var mf = GetComponent<MeshFilter>();
        if (mf == null) mf = gameObject.AddComponent<MeshFilter>();
        mf.sharedMesh = _malha;
        mr.sharedMaterial = material;
        mr.enabled = true;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void LateUpdate()
    {
        if (_malha == null) return;
        if (_cam == null) _cam = transform.root.GetComponentInChildren<Camera>();
        if (_cam == null) return;
        // Cada letra: visível quando a face dela aponta para a câmera; some quando vai para trás do Digimon.
        var eixo = transform.position;
        var paraCamera = _cam.transform.position - eixo;
        paraCamera.y = 0f;
        paraCamera.Normalize();
        var cor32 = (Color32)_cor;
        for (var v = 0; v < _cores.Length; v++)
        {
            var ang = _angulo[v];
            var fora = transform.TransformDirection(new Vector3(Mathf.Sin(ang), 0f, -Mathf.Cos(ang)));
            var frente = Vector3.Dot(fora, paraCamera);
            var a = Mathf.Clamp01((frente + 0.15f) * 1.6f);
            // Bem na frente do Digimon fica translúcido (não cobre o rosto dele).
            a *= Mathf.Lerp(1f, 0.4f, Mathf.Clamp01((frente - 0.55f) / 0.4f));
            cor32.a = (byte)(Mathf.Clamp01(a * 0.95f * Alfa) * 255f);
            _cores[v] = cor32;
        }
        _malha.colors32 = _cores;
    }

    private void OnDestroy()
    {
        if (_malha != null) Destroy(_malha);
    }
}
