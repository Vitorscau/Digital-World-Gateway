using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Chocagem no tema Windows 95: a cena vira uma área de trabalho e abre a janela "Digitama.exe" com o fundo
/// digital (quadriculado, números binários, anéis e bolinhas — referência da arte "HELLO!!"). O ovo balança, clareia,
/// o bebê aparece (sprite) e uma caixa "HELLO!!" se abre por cima, como se ele estivesse falando.
/// </summary>
public static class ChocagemWin95
{
    private const float LarguraJanela = 920f, AlturaJanela = 960f; // quase quadrada

    public static IEnumerator Rodar(RectTransform raiz, Digitamas.Tipo tipo, Action<RectTransform> aoTerminar)
    {
        // Área de trabalho (cobre a cena 3D) com dois ícones de enfeite.
        var desktop = FigmaUI.Ret(raiz, "AreaDeTrabalho", 0, 0, 1, 1);
        FigmaUI.TelaCheia(desktop);
        FigmaUI.Imagem(desktop, null, Win95UI.Desktop).raycastTarget = true;
        IconeDeMesa(raiz, 30f, 0f, "computador", "My Computer");
        IconeDeMesa(raiz, FigmaUI.Largura - 250f, 0f, "lixeira", "Recycle Bin");

        // Janela com o fundo digital.
        var janela = FigmaUI.Ret(raiz, "Janela", (FigmaUI.Largura - LarguraJanela) / 2f, 220f, LarguraJanela, AlturaJanela);
        var conteudo = FigmaUI.Janela(janela, "Digitama.exe", null, 50f);
        var titulo = janela.Find("Titulo/TextoTitulo").GetComponent<TMP_Text>();
        var tela = FigmaUI.Local(conteudo, "Tela", 0, 0, 1, 1);
        FigmaUI.Esticar(tela);
        tela.offsetMin = new Vector2(4f, 4f);
        tela.offsetMax = new Vector2(-4f, -4f);
        FundoDigital(tela, false); // só o quadriculado e o binário: rodas, anéis e treliças são 3D
        var efeitos = tela.gameObject.AddComponent<EfeitosDigitais>(); // dados (quadradinhos) subindo

        // Estúdio 3D (longe da cena, com câmera própria): o ovo e depois o bebê, renderizados com fundo
        // transparente por cima do fundo digital da janela.
        var estudio = new Estudio3D();
        estudio.Cenario(tipo.Fresh.GetHashCode()); // rodas-gigantes, anéis e treliças se mexendo atrás do ovo
        var imagem = new GameObject("Cena3D", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        imagem.rectTransform.SetParent(tela, false);
        FigmaUI.Esticar(imagem.rectTransform);
        imagem.texture = estudio.Textura;
        imagem.raycastTarget = false;
        var ovo = estudio.Colocar(Digitamas.Criar(tipo, estudio.Palco).transform, 0.85f);

        // Balança cada vez mais forte (três vezes).
        yield return new WaitForSeconds(0.6f);
        for (var vez = 1; vez <= 3; vez++)
        {
            efeitos.Intensidade = vez; // cada balanço solta mais dados
            StartTremer(janela, vez);
            for (float t = 0; t < 0.8f; t += Time.deltaTime)
            {
                ovo.localRotation = Quaternion.Euler(0, Time.time * 20f, Mathf.Sin(t * 28f) * 7f * vez);
                yield return null;
            }
            ovo.localRotation = Quaternion.Euler(0, Time.time * 20f, 0);
            yield return new WaitForSeconds(0.45f);
        }

        // Clarão dentro da janela.
        var clarao = FigmaUI.Local(tela, "Clarao", 0, 0, 1, 1);
        FigmaUI.Esticar(clarao);
        var c = FigmaUI.Imagem(clarao, Win95UI.Liso, new Color(1, 1, 1, 0));
        var escala = ovo.localScale;
        for (float t = 0; t < 1f; t += Time.deltaTime * 3f)
        {
            ovo.localScale = new Vector3(escala.x * (1f + t * 0.25f), escala.y * (1f - t * 0.2f), escala.z * (1f + t * 0.25f));
            c.color = new Color(1, 1, 1, t);
            yield return null;
        }
        c.color = Color.white;
        ovo.gameObject.SetActive(false);
        efeitos.Explodir(); // estouro de quadradinhos saindo do centro
        efeitos.Intensidade = 1;

        // O bebê em 3D (o modelo do Digimon, animado), olhando para a câmera.
        var ficha = CatalogoDigimon.Buscar(tipo.Fresh);
        var nome = ficha != null ? ficha.Name.Trim() : tipo.Fresh;
        Transform bebe = null;
        if (ficha != null && ficha.Prefab != null)
        {
            var go = UnityEngine.Object.Instantiate(ficha.Prefab, estudio.Palco);
            foreach (var col in go.GetComponentsInChildren<Collider>()) col.enabled = false;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>()) mb.enabled = false; // sem a IA do mapa
            var anim = go.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.enabled = true;
                anim.applyRootMotion = false;
                if (anim.runtimeAnimatorController == null && ficha.Animator != null) anim.runtimeAnimatorController = ficha.Animator.runtimeAnimatorController;
            }
            bebe = estudio.Colocar(go.transform, 0.62f);
            bebe.localRotation = Quaternion.Euler(0, 180f, 0); // de frente para a câmera
        }
        clarao.SetAsLastSibling();
        titulo.text = nome;
        yield return new WaitForSeconds(0.25f);
        for (float t = 1; t > 0f; t -= Time.deltaTime * 1.4f)
        {
            c.color = new Color(1, 1, 1, t);
            yield return null;
        }
        c.color = new Color(1, 1, 1, 0);

        // Pulinho de alegria.
        if (bebe != null)
        {
            var base0 = bebe.localPosition;
            for (var p = 0; p < 2; p++)
            for (float t = 0; t < 1f; t += Time.deltaTime * 3f)
            {
                bebe.localPosition = base0 + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.25f;
                yield return null;
            }
            bebe.localPosition = base0;
        }
        // "HELLO!!" (caixa de mensagem por cima da janela, como na referência).
        // Um pouco abaixo e à direita da janela do Digimon (sem cobrir ele).
        var ola = FigmaUI.Ret(raiz, "Hello", (FigmaUI.Largura - 760f) / 2f + 90f, 220f + AlturaJanela - 90f, 760f, 240f);
        var miolo = FigmaUI.Janela(ola, "HELLO!!", null, 46f);
        for (var i = 0; i < 3; i++)
        {
            var b = FigmaUI.Local(ola.Find("Titulo"), "Botao" + i, 0, 0, 40f, 36f);
            b.anchorMin = b.anchorMax = new Vector2(1f, 0.5f);
            b.pivot = new Vector2(1f, 0.5f);
            b.anchoredPosition = new Vector2(-4f - (2 - i) * 42f - (i < 2 ? 4f : 0f), 0f);
            FigmaUI.Imagem(b, Win95UI.Elevado);
            var t = FigmaUI.Texto(b, i == 0 ? "_" : i == 1 ? "□" : "x", 26f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center, false);
            FigmaUI.Esticar(t.rectTransform);
        }
        var txt = FigmaUI.Texto(miolo, "<b>HELLO!!</b>", 54f, FigmaUI.Peso.Negrito, TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(txt.rectTransform);
        txt.rectTransform.offsetMin = new Vector2(40f, 0f);
        yield return Aparecer(ola);
        yield return new WaitForSeconds(1.2f);
        aoTerminar?.Invoke(raiz);
    }

    /// <summary>A janela treme um pouco (mais forte a cada balanço do ovo).</summary>
    private static void StartTremer(RectTransform janela, int forca)
    {
        var host = janela.gameObject.GetComponent<Tremor>();
        if (host == null) host = janela.gameObject.AddComponent<Tremor>();
        host.Tremer(0.5f, 3f * forca);
    }

    private static IEnumerator Aparecer(RectTransform rt)
    {
        for (float t = 0; t < 1f; t += Time.deltaTime * 5f)
        {
            rt.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, t);
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    private static void IconeDeMesa(RectTransform raiz, float x, float y, string icone, string nome)
    {
        var lado = 32f * Win95UI.Pixel;
        var cel = FigmaUI.Ret(raiz, "Icone_" + nome, x, y, 220f, 230f);
        var img = FigmaUI.Local(cel, "Imagem", (220f - lado) / 2f, 10f, lado, lado);
        FigmaUI.Imagem(img, Win95UI.Icone(icone)).preserveAspect = true;
        var t = FigmaUI.Texto(cel, nome, 28f, FigmaUI.Peso.Normal, TextAlignmentOptions.Top, false);
        t.color = Color.white;
        var r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
        r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(0f, -(lado + 18f));
        r.sizeDelta = new Vector2(220f, 70f);
    }

    // ------------------------------------------------------------ Fundo digital

    /// <summary>Quadriculado branco, números binários cinza-claros, anéis verde-azulados e bolinhas azuis e rosas.</summary>
    public static void FundoDigital(RectTransform tela, bool decoracao = true)
    {
        tela.gameObject.AddComponent<RectMask2D>();
        var grade = FigmaUI.Local(tela, "Grade", 0, 0, 1, 1);
        FigmaUI.Esticar(grade);
        var g = FigmaUI.Imagem(grade, Quadriculado());
        g.type = Image.Type.Tiled;

        var binario = FigmaUI.Texto(tela, Binario(), 104f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft, false);
        binario.color = new Color(0.82f, 0.82f, 0.84f, 1f);
        binario.textWrappingMode = TextWrappingModes.Normal;
        binario.lineSpacing = -10f;
        FigmaUI.Esticar(binario.rectTransform);
        binario.rectTransform.offsetMin = new Vector2(-30f, 0f);

        if (!decoracao) return;
        Anel(tela, new Vector2(0f, 30f), 720f, 34f, new Color(0.36f, 0.72f, 0.68f, 0.9f));
        Anel(tela, new Vector2(-380f, -420f), 520f, 26f, new Color(0.55f, 0.60f, 0.85f, 0.7f));
        Anel(tela, new Vector2(420f, -380f), 460f, 26f, new Color(0.95f, 0.55f, 0.72f, 0.75f));
        var azul = new Color(0.55f, 0.75f, 0.92f, 0.85f);
        var rosa = new Color(0.95f, 0.55f, 0.75f, 0.85f);
        Bola(tela, new Vector2(-330f, 380f), 110f, azul);
        Bola(tela, new Vector2(-380f, 200f), 90f, azul);
        Bola(tela, new Vector2(-400f, 20f), 100f, azul);
        Bola(tela, new Vector2(40f, 470f), 80f, rosa);
        Bola(tela, new Vector2(60f, 290f), 70f, rosa);
        Bola(tela, new Vector2(-30f, -260f), 70f, rosa);
        Bola(tela, new Vector2(400f, 480f), 60f, azul);
    }

    private static string Binario()
    {
        var r = new System.Random(95);
        var sb = new System.Text.StringBuilder();
        for (var l = 0; l < 12; l++)
        {
            for (var b = 0; b < 3; b++)
            {
                for (var i = 0; i < 8; i++) sb.Append(r.Next(2));
                sb.Append(' ');
            }
            sb.Append('\n');
        }
        return sb.ToString();
    }

    private static void Anel(RectTransform pai, Vector2 centro, float diametro, float grossura, Color cor)
    {
        var rt = FigmaUI.Local(pai, "Anel", 0, 0, diametro, diametro);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = centro;
        FigmaUI.Imagem(rt, Circulo(grossura / diametro), cor);
    }

    private static void Bola(RectTransform pai, Vector2 centro, float diametro, Color cor)
    {
        var rt = FigmaUI.Local(pai, "Bola", 0, 0, diametro, diametro);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = centro;
        FigmaUI.Imagem(rt, Circulo(0f), cor);
    }

    private static Sprite _quadriculado;
    private static readonly System.Collections.Generic.Dictionary<int, Sprite> _circulos = new System.Collections.Generic.Dictionary<int, Sprite>();

    private static Sprite Quadriculado()
    {
        if (_quadriculado != null) return _quadriculado;
        const int n = 8;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        for (var y = 0; y < n; y++)
        for (var x = 0; x < n; x++)
            t.SetPixel(x, y, x == n - 1 || y == n - 1 ? new Color(0.88f, 0.88f, 0.9f) : Color.white);
        t.Apply();
        _quadriculado = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f / Win95UI.Pixel);
        return _quadriculado;
    }

    /// <summary>Círculo cheio (espessura 0) ou anel (espessura = fração do diâmetro).</summary>
    private static Sprite Circulo(float espessura)
    {
        var chave = Mathf.RoundToInt(espessura * 1000f);
        if (_circulos.TryGetValue(chave, out var s)) return s;
        const int n = 256;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var r = n / 2f;
        var dentro = espessura > 0f ? r * (1f - 2f * espessura) : -1f;
        for (var y = 0; y < n; y++)
        for (var x = 0; x < n; x++)
        {
            var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
            var a = Mathf.Clamp01(r - d) * (dentro < 0f ? 1f : Mathf.Clamp01(d - dentro));
            t.SetPixel(x, y, new Color(1, 1, 1, a));
        }
        t.Apply();
        s = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        _circulos[chave] = s;
        return s;
    }
}

/// <summary>
/// Mini estúdio 3D para mostrar modelos dentro de uma janela da interface: fica longe da cena (embaixo do chão), tem
/// câmera própria e renderiza numa textura com fundo transparente. Some junto com a cena.
/// </summary>
public class Estudio3D
{
    public readonly Transform Palco;
    public readonly RenderTexture Textura;
    private readonly Camera _cam;
    private readonly Transform _raiz;

    /// <summary>Cenário 3D de fundo (rodas-gigantes, anéis e treliças se mexendo) atrás do palco.</summary>
    public void Cenario(int semente) =>
        CenarioDigital95.Montar(_raiz, _raiz.position + new Vector3(0f, 0.3f, 0f), 2.6f, 2.4f, 7f, semente, 5, 5, 9);

    public Estudio3D(int tamanho = 1024)
    {
        var raiz = new GameObject("Estudio3D").transform;
        raiz.position = new Vector3(0f, -600f, 0f);
        Palco = new GameObject("Palco").transform;
        Palco.SetParent(raiz, false);
        Textura = new RenderTexture(tamanho, tamanho, 24, RenderTextureFormat.ARGB32) { name = "Estudio3D" };
        _cam = new GameObject("Camera").AddComponent<Camera>();
        _cam.transform.SetParent(raiz, false);
        _cam.clearFlags = CameraClearFlags.SolidColor;
        _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        _cam.fieldOfView = 30f;
        _cam.nearClipPlane = 0.05f;
        _cam.farClipPlane = 30f;
        _cam.targetTexture = Textura;
        _cam.depth = -50f;
        _cam.transform.localPosition = new Vector3(0f, 0.75f, -3.4f);
        _cam.transform.LookAt(raiz.position + new Vector3(0f, 0.45f, 0f));
        _cam.gameObject.AddComponent<CameraSemNevoa>();
        _raiz = raiz;
        // Luz própria (a cena pode estar escura ou longe).
        var luz = new GameObject("Luz").AddComponent<Light>();
        luz.transform.SetParent(raiz, false);
        luz.type = LightType.Directional;
        luz.intensity = 1.1f;
        luz.transform.rotation = Quaternion.Euler(35f, -25f, 0f);
    }

    /// <summary>Põe o objeto no palco com <paramref name="altura"/> de altura, centralizado e com os pés no chão.</summary>
    public Transform Colocar(Transform t, float altura)
    {
        t.SetParent(Palco, false);
        t.localPosition = Vector3.zero;
        t.localScale = Vector3.one;
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return t;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        if (b.size.y > 0.0001f) t.localScale = Vector3.one * (altura / b.size.y);
        b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        t.position += new Vector3(Palco.position.x - b.center.x, Palco.position.y - b.min.y, Palco.position.z - b.center.z);
        return t;
    }
}

/// <summary>Quadradinhos de dados (ciano, rosa, azul e branco) subindo dentro de uma janela; <see cref="Explodir"/> solta um estouro do centro.</summary>
public class EfeitosDigitais : MonoBehaviour
{
    public int Intensidade = 1;
    private float _proximo;
    private static readonly Color[] Cores =
    {
        new Color(0.36f, 0.78f, 0.74f), new Color(0.95f, 0.5f, 0.72f), new Color(0.5f, 0.7f, 0.95f), Color.white, new Color(0.6f, 0.9f, 0.4f),
    };

    private void Update()
    {
        if (Time.time < _proximo) return;
        _proximo = Time.time + 0.18f / Mathf.Max(1, Intensidade);
        var rt = (RectTransform)transform;
        var w = rt.rect.width;
        var h = rt.rect.height;
        StartCoroutine(Subir(new Vector2(UnityEngine.Random.Range(-w / 2f, w / 2f), -h / 2f - 20f), new Vector2(UnityEngine.Random.Range(-20f, 20f), UnityEngine.Random.Range(120f, 260f)), 4f));
    }

    public void Explodir()
    {
        for (var i = 0; i < 40; i++)
        {
            var a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * UnityEngine.Random.Range(250f, 700f);
            StartCoroutine(Subir(new Vector2(0f, -60f), v, 1.4f));
        }
    }

    private IEnumerator Subir(Vector2 inicio, Vector2 velocidade, float vida)
    {
        var q = new GameObject("Dado", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        q.SetParent(transform, false);
        q.anchorMin = q.anchorMax = new Vector2(0.5f, 0.5f);
        var lado = UnityEngine.Random.Range(10f, 30f);
        q.sizeDelta = new Vector2(lado, lado);
        var img = q.GetComponent<Image>();
        img.sprite = Win95UI.Liso;
        img.raycastTarget = false;
        var cor = Cores[UnityEngine.Random.Range(0, Cores.Length)];
        for (float t = 0; t < vida; t += Time.deltaTime)
        {
            q.anchoredPosition = inicio + velocidade * t;
            var a = t < 0.2f ? t / 0.2f : 1f - Mathf.InverseLerp(vida * 0.6f, vida, t);
            img.color = new Color(cor.r, cor.g, cor.b, a * 0.9f);
            yield return null;
        }
        Destroy(q.gameObject);
    }
}

/// <summary>Treme um retângulo da interface por um tempo (e volta ao lugar).</summary>
public class Tremor : MonoBehaviour
{
    private Vector2 _base;
    private float _ate, _forca;
    private bool _ativo;

    public void Tremer(float duracao, float forca)
    {
        var rt = (RectTransform)transform;
        if (!_ativo) _base = rt.anchoredPosition;
        _ativo = true;
        _ate = Time.time + duracao;
        _forca = forca;
    }

    private void LateUpdate()
    {
        if (!_ativo) return;
        var rt = (RectTransform)transform;
        if (Time.time >= _ate)
        {
            rt.anchoredPosition = _base;
            _ativo = false;
            return;
        }
        rt.anchoredPosition = _base + UnityEngine.Random.insideUnitCircle * _forca;
    }
}
