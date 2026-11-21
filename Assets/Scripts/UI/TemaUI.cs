using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tema da interface. Windows 95 é o padrão; o tema azul antigo continua disponível (Settings ou
/// <see cref="Win95"/> = false). A escolha vale a partir da próxima tela montada (as telas são montadas por código).
/// </summary>
public static class TemaUI
{
    private const string Chave = "temaUI";
    private static bool? _win95;

    /// <summary>Troca o tema e recarrega a cena atual com o novo visual (as telas são montadas de novo).</summary>
    public static void Trocar()
    {
        Win95 = !Win95;
        EstiloUI.Recarregar();
        TelaCarregamento.Descartar();
        FiltroCRT.Aplicar(); // o filtro de monitor antigo só existe no tema Windows 95
        TelaCarregamento.Ir(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }

    public static bool Win95
    {
        get
        {
            _win95 ??= PlayerPrefs.GetInt(Chave, 1) == 1;
            return _win95.Value;
        }
        set
        {
            _win95 = value;
            PlayerPrefs.SetInt(Chave, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }
}

/// <summary>
/// Peças do tema Windows 95 (Figma "Digimon World Gateway 95 UI"), geradas por código: bordas em relevo
/// (para fora: botões e janelas; para dentro: campos), linha gravada, barra de título e blocos da barra de progresso.
/// Um pixel do Windows 95 = <see cref="Pixel"/> unidades da tela do Figma (1029 x 2228), como nas maquetes.
/// </summary>
public static class Win95UI
{
    /// <summary>Tamanho de um pixel do Windows 95 na tela do jogo (barra de título de 18 px = 42 nas maquetes).</summary>
    public const float Pixel = 2.4f;

    public static readonly Color Cinza = Hex("#C0C0C0");
    public static readonly Color CinzaClaro = Hex("#DFDFDF");
    public static readonly Color CinzaEscuro = Hex("#808080");
    public static readonly Color Preto = Hex("#0A0A0A");
    public static readonly Color Branco = Hex("#FFFFFF");
    public static readonly Color Azul = Hex("#000080");
    public static readonly Color AzulInativo = Hex("#808080");
    public static readonly Color Desktop = Hex("#008080");
    public static readonly Color Texto = Hex("#000000");
    public static readonly Color TextoDesabilitado = Hex("#808080");

    private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;

    private static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();

    /// <summary>Para fora (botão, janela): borda clara em cima/esquerda e escura embaixo/direita, miolo cinza.</summary>
    public static Sprite Elevado => Bisel("Elevado", Branco, CinzaClaro, CinzaEscuro, Preto, Cinza);

    /// <summary>Só a borda em relevo, com o meio vazado (molduras por cima de imagens).</summary>
    public static Sprite Moldura => Bisel("Moldura", Branco, CinzaClaro, CinzaEscuro, Preto, Color.clear);

    /// <summary>Borda afundada com o meio vazado (inside_04 do Figma: moldura em volta de ícones e fotos).</summary>
    public static Sprite MolduraAfundada => Bisel("MolduraAfundada", CinzaEscuro, Preto, CinzaClaro, Branco, Color.clear);

    /// <summary>Botão apertado: o relevo invertido.</summary>
    public static Sprite Pressionado => Bisel("Pressionado", Preto, CinzaEscuro, CinzaClaro, Branco, Cinza);

    /// <summary>Campo (texto, lista, retrato): afundado, miolo branco.</summary>
    public static Sprite Afundado => Bisel("Afundado", CinzaEscuro, Preto, CinzaClaro, Branco, Branco);

    /// <summary>Área afundada com miolo cinza (barra de status, moldura de retrato).</summary>
    public static Sprite AfundadoCinza => Bisel("AfundadoCinza", CinzaEscuro, Preto, CinzaClaro, Branco, Cinza);

    /// <summary>Borda fina afundada (1 px), como os campos da barra de status e o relógio da barra de tarefas.</summary>
    public static Sprite AfundadoFino => Bisel1("AfundadoFino", CinzaEscuro, Branco, Cinza);

    /// <summary>Quadrado liso branco (para pintar com qualquer cor): o "arredondado" do tema azul vira canto reto.</summary>
    public static Sprite Liso => Gerar("Liso", 4, 4, (x, y) => Color.white, 1);

    /// <summary>Nada (decorações do tema azul que não existem no Windows 95).</summary>
    public static Sprite Vazio => Gerar("Vazio", 2, 2, (x, y) => Color.clear, 0);

    /// <summary>Linha gravada de 2 px (cinza escuro em cima, branco embaixo).</summary>
    public static Sprite Linha => Gerar("Linha", 4, 2, (x, y) => y == 1 ? CinzaEscuro : Branco, 0);

    /// <summary>Bloco da barra de progresso (azul com 1 px de folga à direita), para repetir lado a lado.</summary>
    public static Sprite Bloco => Gerar("Bloco", 4, 6, (x, y) => x < 3 ? Azul : Color.clear, 0);

    /// <summary>Fundo do botão com foco (contorno preto por dentro).</summary>
    public static Sprite Foco => Gerar("Foco", 8, 8, (x, y) => x == 0 || y == 0 || x == 7 || y == 7 ? Preto : Cinza, 1);

    /// <summary>Fundo lilás quadriculado das janelas de e-mail (para repetir lado a lado).</summary>
    public static Sprite FundoCarta => Gerar("FundoCarta", 12, 12, (x, y) =>
        x == 11 || y == 11 ? (Color)new Color32(0xBC, 0xBC, 0xD8, 0xFF) : new Color32(0xD6, 0xD6, 0xEA, 0xFF), 0);

    private static readonly Dictionary<string, Sprite> _icones = new Dictionary<string, Sprite>();

    /// <summary>Ícone do Windows 95 (Resources/UI/Win95: aviso, erro, computador, globo, pasta, dos...), ou null.</summary>
    public static Sprite Icone(string nome)
    {
        if (string.IsNullOrEmpty(nome)) return null;
        if (_icones.TryGetValue(nome, out var s)) return s;
        s = Resources.Load<Sprite>("UI/Win95/" + nome);
        _icones[nome] = s;
        return s;
    }

    private static readonly Dictionary<Sprite, Sprite> _glifos = new Dictionary<Sprite, Sprite>();

    /// <summary>
    /// Só o desenho branco de dentro de um botão do tema azul (ex.: o boneco do botão Profile dentro do hexágono),
    /// em preto, para colocar num botão do Windows 95. O contorno branco de fora (ligado ao fundo transparente) e o
    /// azul ficam de fora. A textura original não precisa ser legível (é copiada pela placa de vídeo).
    /// </summary>
    public static Sprite Glifo(Sprite origem)
    {
        if (origem == null) return null;
        if (_glifos.TryGetValue(origem, out var pronto)) return pronto;
        var tex = origem.texture;
        var r = origem.textureRect;
        var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(tex, rt);
        var ativo = RenderTexture.active;
        RenderTexture.active = rt;
        int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
        var copia = new Texture2D(w, h, TextureFormat.RGBA32, false);
        copia.ReadPixels(new Rect(r.x, r.y, w, h), 0, 0);
        copia.Apply();
        RenderTexture.active = ativo;
        RenderTexture.ReleaseTemporary(rt);

        var px = copia.GetPixels();
        bool Branco(Color c) => c.a > 0.5f && Mathf.Min(c.r, Mathf.Min(c.g, c.b)) > 0.8f;
        bool Azul(Color c) => c.a > 0.5f && !Branco(c);
        // Fundo de fora: tudo que não é azul e está ligado à borda (transparente e o contorno branco).
        var fora = new bool[w * h];
        var fila = new Queue<int>();
        for (var x = 0; x < w; x++) { fila.Enqueue(x); fila.Enqueue((h - 1) * w + x); }
        for (var y = 0; y < h; y++) { fila.Enqueue(y * w); fila.Enqueue(y * w + w - 1); }
        while (fila.Count > 0)
        {
            var i = fila.Dequeue();
            if (fora[i] || Azul(px[i])) continue;
            fora[i] = true;
            int x = i % w, y = i / w;
            if (x > 0) fila.Enqueue(i - 1);
            if (x < w - 1) fila.Enqueue(i + 1);
            if (y > 0) fila.Enqueue(i - w);
            if (y < h - 1) fila.Enqueue(i + w);
        }
        for (var i = 0; i < px.Length; i++)
            px[i] = !fora[i] && Branco(px[i]) ? new Color(0f, 0f, 0f, px[i].a) : Color.clear;
        copia.SetPixels(px);
        copia.Apply();
        var s = Sprite.Create(copia, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), origem.pixelsPerUnit);
        s.name = origem.name + "_glifo";
        _glifos[origem] = s;
        return s;
    }

    /// <summary>
    /// Transforma uma imagem-botão do tema azul (ex.: hexágono da HUD, aba de Missões) num botão do Windows 95 por
    /// cima dela: a imagem original fica invisível (continua recebendo o toque e definindo o tamanho) e ganha um
    /// botão em relevo com o desenho em preto.
    /// </summary>
    public static void VirarBotao(UnityEngine.UI.Image img, float margem = 0.2f)
    {
        if (img == null || img.transform.Find("Win95Botao") != null) return;
        var glifo = Glifo(img.sprite);
        img.color = new Color(1f, 1f, 1f, 0f);
        var fundo = new GameObject("Win95Botao", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
        fundo.SetParent(img.transform, false);
        fundo.anchorMin = Vector2.zero;
        fundo.anchorMax = Vector2.one;
        fundo.offsetMin = new Vector2(4f, 4f);
        fundo.offsetMax = new Vector2(-4f, -4f);
        var f = fundo.GetComponent<UnityEngine.UI.Image>();
        f.sprite = Elevado;
        f.type = UnityEngine.UI.Image.Type.Sliced;
        f.raycastTarget = false;
        fundo.gameObject.AddComponent<EscalaBisel>(); // a imagem original costuma estar ampliada: a borda fica fina igual
        var g = new GameObject("Glifo", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<RectTransform>();
        g.SetParent(fundo, false);
        g.anchorMin = new Vector2(margem, margem);
        g.anchorMax = new Vector2(1f - margem, 1f - margem);
        g.offsetMin = g.offsetMax = Vector2.zero;
        var gi = g.GetComponent<UnityEngine.UI.Image>();
        gi.sprite = glifo;
        gi.preserveAspect = true;
        gi.raycastTarget = false;
        // Aperta como no Windows 95.
        var b = img.GetComponent<UnityEngine.UI.Button>();
        if (b != null)
        {
            b.targetGraphic = f;
            b.transition = UnityEngine.UI.Selectable.Transition.SpriteSwap;
            var e = b.spriteState;
            e.pressedSprite = Pressionado;
            b.spriteState = e;
        }
    }

    /// <summary>true se o sprite é uma das peças com borda deste tema (para fatiar em vez de esticar).</summary>
    public static bool EhPeca(Sprite s) => s != null && s.border != Vector4.zero && _cache.ContainsValue(s);

    // ------------------------------------------------------------ Geração

    /// <summary>
    /// Relevo de 2 px: externo (cima/esquerda e baixo/direita) e interno (idem), com o miolo.
    /// Textura 6x6 com borda de 2 para fatiar.
    /// </summary>
    private static Sprite Bisel(string nome, Color externoCE, Color internoCE, Color internoBD, Color externoBD, Color miolo) =>
        Gerar(nome, 6, 6, (x, y) =>
        {
            // y = 0 embaixo. Baixo/direita primeiro: os cantos de cima-direita e baixo-esquerda ficam com a cor de baixo.
            if (x == 5 || y == 0) return externoBD;
            if (x == 0 || y == 5) return externoCE;
            if (x == 4 || y == 1) return internoBD;
            if (x == 1 || y == 4) return internoCE;
            return miolo;
        }, 2);

    private static Sprite Bisel1(string nome, Color ce, Color bd, Color miolo) =>
        Gerar(nome, 4, 4, (x, y) => x == 3 || y == 0 ? bd : x == 0 || y == 3 ? ce : miolo, 1);

    private static Sprite Gerar(string nome, int w, int h, System.Func<int, int, Color> cor, int borda)
    {
        if (_cache.TryGetValue(nome, out var s) && s != null) return s;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            name = "Win95_" + nome,
        };
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            tex.SetPixel(x, y, cor(x, y));
        tex.Apply(false, true);
        // pixels por unidade: 1 pixel da textura = Pixel unidades da tela (o canvas usa 100 unidades por unidade).
        s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f / Pixel, 0, SpriteMeshType.FullRect,
            new Vector4(borda, borda, borda, borda));
        s.name = "Win95_" + nome;
        _cache[nome] = s;
        return s;
    }
}

/// <summary>Botão do Windows 95: enquanto apertado, o texto desce e vai para a direita 1 px (como o relevo afundando).</summary>
public class AfundarRotulo : MonoBehaviour, UnityEngine.EventSystems.IPointerDownHandler, UnityEngine.EventSystems.IPointerUpHandler,
    UnityEngine.EventSystems.IPointerExitHandler
{
    private RectTransform _rotulo;
    private bool _afundado;

    private void Mover(bool afundar)
    {
        if (_afundado == afundar) return;
        if (_rotulo == null)
        {
            var t = GetComponentInChildren<TMPro.TMP_Text>();
            if (t == null) return;
            _rotulo = t.rectTransform;
        }
        _afundado = afundar;
        var d = new Vector2(Win95UI.Pixel, -Win95UI.Pixel) * (afundar ? 1f : -1f);
        _rotulo.anchoredPosition += d;
    }

    public void OnPointerDown(UnityEngine.EventSystems.PointerEventData e) => Mover(true);
    public void OnPointerUp(UnityEngine.EventSystems.PointerEventData e) => Mover(false);
    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) => Mover(false);
}

/// <summary>
/// Tema Windows 95: deixa os textos de uma tela legíveis. Os textos do tema azul eram brancos (e alguns foram
/// pintados à mão); no Windows 95 o fundo é cinza ou branco. Para cada texto, olha o fundo de trás (a imagem do
/// pai mais próximo; sem nenhuma, o cinza da janela): fundo claro = texto preto, fundo escuro = texto branco.
/// Textos coloridos (laranja, verde...) ficam como estão. Verifica de novo de tempos em tempos (listas que mudam).
/// </summary>
public class ContrasteWin95 : MonoBehaviour
{
    private float _proximo;
    private readonly HashSet<int> _vistos = new HashSet<int>();

    private void LateUpdate()
    {
        if (Time.unscaledTime < _proximo) return;
        _proximo = Time.unscaledTime + 0.4f;
        foreach (var t in GetComponentsInChildren<TMPro.TMP_Text>(true))
        {
            if (!_vistos.Add(t.GetInstanceID())) continue;
            Ajustar(t);
        }
    }

    private static float Luz(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;

    private static float Saturacao(Color c)
    {
        var max = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        var min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
        return max - min;
    }

    /// <summary>Luminosidade do fundo atrás do texto.</summary>
    private static float Fundo(Transform t)
    {
        for (var p = t.parent; p != null; p = p.parent)
        {
            var img = p.GetComponent<UnityEngine.UI.Image>();
            if (img == null || !img.enabled || img.color.a < 0.5f || img.sprite == Win95UI.Vazio) continue;
            if (img.sprite == Win95UI.Afundado) return 1f;
            if (img.sprite == Win95UI.Elevado || img.sprite == Win95UI.Pressionado || img.sprite == Win95UI.AfundadoCinza ||
                img.sprite == Win95UI.AfundadoFino) return Luz(Win95UI.Cinza);
            if (img.sprite == null || img.sprite == Win95UI.Liso) return Luz(img.color);
            // imagem com desenho próprio: usa a cor dela como aproximação
            return Luz(img.color) * 0.8f;
        }
        return Luz(Win95UI.Cinza); // o fundo da janela maximizada
    }

    private static void Ajustar(TMPro.TMP_Text t)
    {
        var c = t.color;
        if (Saturacao(c) > 0.25f) return; // texto colorido de propósito
        if (t.text != null && t.text.Contains("<mark")) return; // selecionado (texto branco no fundo azul)
        if (t.GetComponent<SemContraste>() != null) return; // cor escolhida de propósito
        var fundoClaro = Fundo(t.transform) > 0.5f;
        var luz = Luz(c);
        if (fundoClaro && luz > 0.55f)
        {
            // branco (ou cinza claro "apagado") sobre fundo claro: preto, ou cinza escuro se estava apagado
            var apagado = c.a < 0.9f || luz < 0.9f;
            var n = apagado ? Win95UI.CinzaEscuro : Win95UI.Texto;
            t.color = new Color(n.r, n.g, n.b, apagado ? 1f : c.a);
        }
        else if (!fundoClaro && luz < 0.35f)
            t.color = new Color(1f, 1f, 1f, c.a);
    }
}

/// <summary>
/// Mantém a borda em relevo de uma imagem fatiada com a espessura normal mesmo quando ela está dentro de algo
/// ampliado ou reduzido (compensa a escala em relação ao canvas).
/// </summary>
public class EscalaBisel : MonoBehaviour
{
    private UnityEngine.UI.Image _img;

    private void LateUpdate()
    {
        if (_img == null) _img = GetComponent<UnityEngine.UI.Image>();
        var canvas = _img != null ? _img.canvas : null;
        if (canvas == null) return;
        var k = transform.lossyScale.x / Mathf.Max(0.0001f, canvas.transform.lossyScale.x);
        if (k > 0.01f && Mathf.Abs(_img.pixelsPerUnitMultiplier - k) > 0.01f) _img.pixelsPerUnitMultiplier = k;
    }
}

/// <summary>Marca um texto cuja cor foi escolhida de propósito (o ajuste de contraste não mexe nele).</summary>
public class SemContraste : MonoBehaviour { }
