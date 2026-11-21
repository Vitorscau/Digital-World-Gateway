using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Peças das telas desenhadas no Figma ("Digital World Gateway", Page 2).
/// As medidas são as do Figma: tela de 1029 x 2228, origem no canto de cima à esquerda.
/// As imagens ficam em Resources/UI/Figma (baixadas do Figma).
/// </summary>
public static class FigmaUI
{
    public const float Largura = 1029f;
    public const float Altura = 2228f;

    // Cores do Figma
    public static readonly Color AzulFundo = Hex("#00B0FF");
    public static readonly Color AzulBarraFundo = Hex("#00608B");
    public static readonly Color AzulBarra = Hex("#0DB6F9");
    public static readonly Color AzulBalao = Hex("#3174A5");

    public enum Peso { Normal, Negrito }

    private static readonly Dictionary<string, Sprite> _sprites = new Dictionary<string, Sprite>();
    private static Sprite _arredondado, _vidro;

    public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

    /// <summary>Imagem baixada do Figma (Resources/UI/Figma/nome).</summary>
    public static Sprite S(string nome)
    {
        if (TemaUI.Win95)
        {
            var w = SpriteWin95(nome);
            if (w != null) return w;
        }
        if (_sprites.TryGetValue(nome, out var s) && s != null) return s;
        s = Resources.Load<Sprite>("UI/Figma/" + nome);
        if (s == null) Debug.LogWarning($"[FigmaUI] Imagem não encontrada: UI/Figma/{nome}");
        _sprites[nome] = s;
        return s;
    }

    /// <summary>
    /// Tema Windows 95: painéis viram janelas cinza em relevo, campos e molduras de retrato viram áreas afundadas,
    /// botões viram botões em relevo e as decorações (cantos, traços, textura) somem. null = usa a imagem original.
    /// </summary>
    private static Sprite SpriteWin95(string nome)
    {
        switch (nome)
        {
            case "hud_painel_missao":
            case "painel_recompensa":
            case "missoes_fundo":
            case "hud_painel_parceiro":
            case "botao_largo":
            case "botao_back_fundo":
            case "botao_back_fundo_branco":
                return Win95UI.Elevado;
            case "tile_moldura":
            case "tile_moldura_branco":
                return Win95UI.Moldura; // vazada: a imagem do Digimon aparece por dentro
            case "hud_icone_missao_fundo":
            case "tile_lv_fundo":
            case "tile_lv_fundo_branco":
            case "hud_barra_fundo":
                return Win95UI.Afundado;
            case "hud_retrato_parceiro":
                return Win95UI.AfundadoCinza;
            case "hud_barra_xp":
                return Win95UI.Liso;
            case "divisor":
                return Win95UI.Linha;
            case "moldura_tela": // a janela do Windows 95 já faz a moldura
            case "textura_pixel":
            case "canto_1":
            case "botao_back_contorno":
            case "botao_back_contorno_branco":
            case "botao_back_traco":
            case "levelup_canto_a":
            case "levelup_canto_b":
            case "item_canto_a":
            case "item_canto_b":
            case "tile_tipo_canto":
                return Win95UI.Vazio;
            default:
                return null;
        }
    }

    // ------------------------------------------------------------ Canvas e posicionamento

    /// <summary>Canvas na escala do Figma (a tela de 1029 x 2228 sempre cabe inteira, em qualquer proporção).</summary>
    public static Canvas Canvas(Transform pai, string nome, int ordem)
    {
        var go = new GameObject(nome, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(pai, false);
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = ordem;
        UIResponsiva.ConfigurarEscala(go.GetComponent<CanvasScaler>(), new Vector2(Largura, Altura));
        if (UnityEngine.Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
        return c;
    }

    /// <summary>
    /// Canvas + a "prancheta" do Figma (1029 x 2228) encaixada na área segura da tela.
    /// Monte a tela dentro do retângulo retornado, nas coordenadas do Figma.
    /// Use <see cref="TelaCheia"/> para fundos e véus que devem cobrir a tela toda.
    /// </summary>
    public static RectTransform Tela(Transform pai, string nome, int ordem)
    {
        var canvas = Canvas(pai, nome, ordem);
        var area = new GameObject("Area", typeof(RectTransform));
        var rt = (RectTransform)area.transform;
        rt.SetParent(canvas.transform, false);
        rt.sizeDelta = new Vector2(Largura, Altura);
        area.AddComponent<AreaDeDesenho>().Tamanho = new Vector2(Largura, Altura);
        return rt;
    }

    /// <summary>Estica o retângulo para cobrir a tela inteira (inclusive fora da prancheta e da área segura).</summary>
    public static void TelaCheia(RectTransform rt)
    {
        Esticar(rt);
        if (rt.GetComponentInParent<AreaDeDesenho>() != null && rt.GetComponent<CobrirTela>() == null)
            rt.gameObject.AddComponent<CobrirTela>();
    }

    /// <summary>Retângulo nas coordenadas do Figma (x, y a partir do canto de cima à esquerda da tela).</summary>
    public static RectTransform Ret(Transform pai, string nome, float x, float y, float w, float h)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(pai, false);
        Posicionar(rt, x, y, w, h);
        return rt;
    }

    /// <summary>Posiciona em coordenadas do Figma, centralizado na horizontal e preso no topo.</summary>
    public static void Posicionar(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x - Largura / 2f, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    /// <summary>Retângulo dentro de outro, em coordenadas locais (x, y a partir do canto de cima à esquerda do pai).</summary>
    public static RectTransform Local(Transform pai, string nome, float x, float y, float w, float h)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(pai, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    public static void Esticar(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // ------------------------------------------------------------ Peças

    public static Image Imagem(RectTransform rt, Sprite sprite, Color? cor = null)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = cor ?? Color.white;
        img.raycastTarget = false;
        if (TemaUI.Win95) TrocarCorWin95(img);
        if (Win95UI.EhPeca(img.sprite)) img.type = Image.Type.Sliced;
        return img;
    }

    /// <summary>Fundo azul com textura de pixels, igual ao das telas (#00B0FF + textura a 15%).</summary>
    /// <summary>
    /// Tema Windows 95: os retângulos lisos nas cores do tema azul viram as peças do Windows 95 (o azul-escuro dos
    /// campos e trilhos vira campo branco afundado; o azul-claro das barras vira o azul-marinho; o azul dos
    /// cartões vira janela cinza em relevo).
    /// </summary>
    private static void TrocarCorWin95(Image img)
    {
        var c = img.color;
        // Ícones brancos de missão: pretos (ficam em campos brancos).
        if (img.sprite != null && (img.sprite.name.StartsWith("icone_missao") || img.sprite.name == "hud_icone_missao") && c.r > 0.9f && c.g > 0.9f && c.b > 0.9f)
        {
            img.color = new Color(Win95UI.Texto.r, Win95UI.Texto.g, Win95UI.Texto.b, c.a);
            return;
        }
        if (img.sprite != Win95UI.Liso) return;
        bool Igual(Color a) => Mathf.Abs(a.r - c.r) < 0.03f && Mathf.Abs(a.g - c.g) < 0.03f && Mathf.Abs(a.b - c.b) < 0.03f;
        // Passos da história (bloqueado / feito): campos afundados cinza e branco.
        if (Igual(new Color(0.45f, 0.62f, 0.78f)) || Igual(new Color(0.78f, 0.88f, 1f)))
        {
            img.sprite = Igual(new Color(0.45f, 0.62f, 0.78f)) ? Win95UI.AfundadoCinza : Win95UI.Afundado;
            img.color = new Color(1f, 1f, 1f, c.a);
            return;
        }
        if (Igual(AzulBarraFundo))
        {
            img.sprite = Win95UI.Afundado;
            img.color = new Color(1f, 1f, 1f, c.a);
        }
        else if (Igual(AzulBarra) || Igual(AzulBalao))
            img.color = new Color(Win95UI.Azul.r, Win95UI.Azul.g, Win95UI.Azul.b, c.a);
        else if (Igual(AzulFundo) || Igual(Hex("#00B4FF")) || Igual(EstiloUI.Atual.AzulCartao) || Igual(EstiloUI.Atual.Azul))
        {
            img.sprite = Win95UI.Elevado;
            img.color = new Color(1f, 1f, 1f, c.a);
        }
    }

    public static void Fundo(RectTransform tela, float alfa = 1f)
    {
        if (TemaUI.Win95)
        {
            var d = Ret(tela, "Fundo", 0, 0, 1, 1);
            TelaCheia(d);
            // Tela cheia = janela maximizada: miolo cinza (o nome da tela aparece na barra de título da janela).
            var c = Win95UI.Cinza;
            Imagem(d, null, new Color(c.r, c.g, c.b, alfa)).raycastTarget = true; // bloqueia toques no mapa
            return;
        }
        var cor = Ret(tela, "Fundo", 0, 0, 1, 1);
        TelaCheia(cor);
        Imagem(cor, null, new Color(AzulFundo.r, AzulFundo.g, AzulFundo.b, alfa)).raycastTarget = true; // bloqueia toques no mapa
        var textura = Ret(tela, "Textura", 0, 0, 1, 1);
        TelaCheia(textura);
        var img = Imagem(textura, S("textura_pixel"), new Color(1, 1, 1, 0.15f * alfa));
        img.preserveAspect = false;
    }

    public static TMP_Text Texto(Transform pai, string texto, float tamanho, Peso peso, TextAlignmentOptions alinhamento, bool sombra = true)
    {
        var go = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(pai, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        var estilo = EstiloUI.Atual;
        var fonte = peso == Peso.Negrito ? estilo.FonteNegrito : estilo.FonteNormal;
        if (fonte != null) t.font = fonte;
        t.text = texto;
        t.fontSize = tamanho;
        t.color = TemaUI.Win95 ? Win95UI.Texto : Color.white;
        t.alignment = alinhamento;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        if (sombra) Sombra(t);
        return t;
    }

    /// <summary>Sombra suave preta atrás do texto (text-shadow do Figma).</summary>
    public static void Sombra(TMP_Text t, float forca = 0.6f)
    {
        if (TemaUI.Win95) return; // texto do Windows 95 não tem sombra
        var m = t.fontMaterial; // instância própria deste texto
        m.EnableKeyword("UNDERLAY_ON");
        m.SetColor("_UnderlayColor", new Color(0, 0, 0, forca));
        m.SetFloat("_UnderlaySoftness", 0.6f);
        m.SetFloat("_UnderlayDilate", 0.15f);
    }

    /// <summary>Texto numa posição de tela (coordenadas do Figma).</summary>
    public static TMP_Text TextoEm(Transform pai, float x, float y, float w, float h, string texto, float tamanho, Peso peso,
        TextAlignmentOptions alinhamento = TextAlignmentOptions.Center, bool sombra = true)
    {
        var t = Texto(pai, texto, tamanho, peso, alinhamento, sombra);
        Posicionar(t.rectTransform, x, y, w, h);
        return t;
    }

    /// <summary>Texto num retângulo dentro de outro (x, y a partir do canto de cima à esquerda do pai).</summary>
    public static TMP_Text TextoLocal(Transform pai, float x, float y, float w, float h, string texto, float tamanho, Peso peso,
        TextAlignmentOptions alinhamento = TextAlignmentOptions.Center, bool sombra = true)
    {
        var t = Texto(pai, texto, tamanho, peso, alinhamento, sombra);
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return t;
    }

    /// <summary>Linha branca divisória (875 x 5), centralizada.</summary>
    public static void Divisor(Transform pai, float y) =>
        Imagem(Ret(pai, "Divisor", (Largura - 875f) / 2f, y - 2.5f, 875f, 5f), S("divisor"));

    /// <summary>Botão "Back" (395 x 133,5). x, y = canto de cima à esquerda.</summary>
    public static Button BotaoBack(Transform pai, float x, float y, Action aoTocar, string rotulo = "Back", float escala = 1f)
    {
        if (TemaUI.Win95) return BotaoWin95(Ret(pai, "Botao_" + rotulo, x, y + 9f * escala, 395f * escala, 115f * escala), rotulo, Mathf.Max(26f, 38f * escala), aoTocar);
        var rt = Ret(pai, "Botao_" + rotulo, x, y, 395f * escala, 133.5f * escala);
        var fundo = Local(rt, "Fundo", 5f * escala, 9f * escala, 382f * escala, 119.5f * escala);
        Imagem(fundo, S("botao_back_fundo"));
        var contorno = Local(rt, "Contorno", 0, 0, 395f * escala, 133.5f * escala);
        Imagem(contorno, S("botao_back_contorno"));
        var t = Texto(rt, rotulo, 35f * escala, Peso.Normal, TextAlignmentOptions.Center);
        Esticar(t.rectTransform);
        return BotaoEm(rt, aoTocar);
    }

    /// <summary>Botão largo (855 x 133,5), como "Moves" e "Scan Data".</summary>
    public static Button BotaoLargo(Transform pai, float x, float y, string rotulo, Action aoTocar)
    {
        if (TemaUI.Win95) return BotaoWin95(Ret(pai, "Botao_" + rotulo, x, y + 9f, 855f, 115f), rotulo, 40f, aoTocar);
        var rt = Ret(pai, "Botao_" + rotulo, x, y, 855f, 133.5f);
        Imagem(rt, S("botao_largo"));
        var t = Texto(rt, rotulo, 34f, Peso.Negrito, TextAlignmentOptions.Center, false);
        Esticar(t.rectTransform);
        return BotaoEm(rt, aoTocar);
    }

    /// <summary>Botão do Windows 95: relevo cinza com texto preto; afunda ao apertar.</summary>
    public static Button BotaoWin95(RectTransform rt, string rotulo, float tamanho, Action aoTocar)
    {
        Imagem(rt, Win95UI.Elevado);
        var t = Texto(rt, rotulo, tamanho, Peso.Normal, TextAlignmentOptions.Center, false);
        Esticar(t.rectTransform);
        return BotaoEm(rt, aoTocar);
    }

    public static Button BotaoEm(RectTransform rt, Action aoTocar)
    {
        var alvo = rt.GetComponent<Image>();
        if (alvo == null)
        {
            alvo = rt.gameObject.AddComponent<Image>();
            alvo.color = new Color(0, 0, 0, 0);
        }
        alvo.raycastTarget = true;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = alvo;
        var cores = b.colors;
        cores.pressedColor = new Color(0.8f, 0.8f, 0.8f);
        b.colors = cores;
        if (TemaUI.Win95 && alvo.sprite == Win95UI.Elevado)
        {
            // Aperta como no Windows 95: o relevo inverte (em vez de escurecer) e o texto desce 1 px.
            b.transition = Selectable.Transition.SpriteSwap;
            var estados = b.spriteState;
            estados.pressedSprite = Win95UI.Pressionado;
            b.spriteState = estados;
            if (rt.GetComponent<AfundarRotulo>() == null) rt.gameObject.AddComponent<AfundarRotulo>();
        }
        b.onClick.AddListener(() => aoTocar?.Invoke());
        return b;
    }

    /// <summary>Barra de progresso do Figma (fundo #00608B, parte cheia #0DB6F9, cantos de 10).</summary>
    public static RectTransform Barra(Transform pai, float x, float y, float w, float h, float progresso, out RectTransform cheio)
    {
        if (TemaUI.Win95)
        {
            var campo = Ret(pai, "Barra", x, y, w, h);
            Imagem(campo, Win95UI.AfundadoFino);
            var m = Win95UI.Pixel * 2f;
            cheio = Local(campo, "Cheio", m, m, Mathf.Max(0f, (w - 2f * m) * Mathf.Clamp01(progresso)), h - 2f * m);
            BlocosNaBarra(cheio, h - 2f * m);
            cheio.gameObject.SetActive(progresso > 0.001f);
            return campo;
        }
        var fundo = Ret(pai, "Barra", x, y, w, h);
        var img = Imagem(fundo, Arredondado(), AzulBarraFundo);
        img.type = Image.Type.Sliced;
        fundo.gameObject.AddComponent<UnityEngine.UI.Shadow>().effectDistance = new Vector2(0, -4);
        cheio = Local(fundo, "Cheio", 0, 0, Mathf.Max(h, w * Mathf.Clamp01(progresso)), h);
        var c = Imagem(cheio, Arredondado(), AzulBarra);
        c.type = Image.Type.Sliced;
        cheio.gameObject.SetActive(progresso > 0.001f);
        return fundo;
    }

    /// <summary>Preenche a parte cheia com os blocos azuis da barra de progresso do Windows 95.</summary>
    public static void BlocosNaBarra(RectTransform cheio, float altura)
    {
        var blocos = Imagem(cheio, Win95UI.Bloco);
        blocos.type = Image.Type.Tiled;
        // Blocos com a altura da barra (o bloco tem 6 px de altura).
        blocos.pixelsPerUnitMultiplier = 6f * Win95UI.Pixel / Mathf.Max(1f, altura);
    }

    public static void AtualizarBarra(RectTransform fundo, RectTransform cheio, float progresso)
    {
        if (TemaUI.Win95)
        {
            var m = Win95UI.Pixel * 2f;
            cheio.gameObject.SetActive(progresso > 0.001f);
            cheio.sizeDelta = new Vector2(Mathf.Max(0f, (fundo.sizeDelta.x - 2f * m) * Mathf.Clamp01(progresso)), cheio.sizeDelta.y);
            return;
        }
        var w = fundo.sizeDelta.x;
        cheio.gameObject.SetActive(progresso > 0.001f);
        cheio.sizeDelta = new Vector2(Mathf.Max(fundo.sizeDelta.y, w * Mathf.Clamp01(progresso)), cheio.sizeDelta.y);
    }

    /// <summary>Os quatro cantos brancos de mira em volta de uma área (como na caixa do Partner e do QR).</summary>
    public static void Cantos(Transform pai, float x, float y, float w, float h, float tamanho = 93.4f)
    {
        if (TemaUI.Win95) return;
        var s = S("canto_1");
        Canto(pai, s, x, y, tamanho, 0f);
        Canto(pai, s, x + w - tamanho, y, tamanho, -90f);
        Canto(pai, s, x + w - tamanho, y + h - tamanho, tamanho, 180f);
        Canto(pai, s, x, y + h - tamanho, tamanho, 90f);
    }

    private static void Canto(Transform pai, Sprite s, float x, float y, float t, float rotacao)
    {
        var rt = Ret(pai, "Canto", x, y, t, t);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition += new Vector2(t / 2f, -t / 2f);
        rt.localEulerAngles = new Vector3(0, 0, rotacao);
        Imagem(rt, s);
    }

    /// <summary>Caixa de vidro: borda branca de 5, cantos de 20, fundo branco translúcido.</summary>
    /// <summary>
    /// Cartão / painel azul do Figma (cartões de missão, popups): fundo azul com a textura de pixels das telas,
    /// borda branca de 5 e cantos de ~20. Os filhos do retângulo ficam recortados no formato do cartão.
    /// </summary>
    /// <param name="vidroNoMeio">false: a moldura de vidro fica só na borda (o meio continua azul vivo, como os
    /// cartões de missão do Figma).</param>
    public static RectTransform PainelAzul(RectTransform rt, bool vidroNoMeio = true)
    {
        if (TemaUI.Win95)
        {
            Imagem(rt, Win95UI.Elevado);
            rt.gameObject.AddComponent<RectMask2D>();
            return rt;
        }
        var fundo = Imagem(rt, Arredondado(), Hex("#00B4FF"));
        fundo.type = Image.Type.Sliced;
        fundo.pixelsPerUnitMultiplier = 0.5f; // a borda de 11 px do sprite vira cantos de ~22
        rt.gameObject.AddComponent<Mask>().showMaskGraphic = true;

        var textura = Local(rt, "Textura", 0, 0, 1, 1);
        Esticar(textura);
        var t = Imagem(textura, S("textura_pixel"), new Color(1, 1, 1, vidroNoMeio ? 0.15f : 0.07f));
        t.type = Image.Type.Tiled;
        t.pixelsPerUnitMultiplier = 600f / Largura; // quadradinhos do mesmo tamanho dos do fundo das telas

        var borda = Local(rt, "Borda", 0, 0, 1, 1);
        Esticar(borda);
        var vidro = Imagem(borda, Vidro());
        vidro.type = Image.Type.Sliced;
        vidro.fillCenter = vidroNoMeio;
        return rt;
    }

    public static RectTransform CaixaVidro(Transform pai, float x, float y, float w, float h)
    {
        var rt = Ret(pai, "Vidro", x, y, w, h);
        var img = Imagem(rt, Vidro());
        img.type = Image.Type.Sliced;
        return rt;
    }

    // ------------------------------------------------------------ Windows 95: janela

    /// <summary>Altura da barra de título das janelas (18 px do Windows 95).</summary>
    public const float AlturaTituloJanela = 18f * Win95UI.Pixel;

    /// <summary>
    /// Janela do Windows 95 no retângulo: moldura em relevo e barra de título azul com o título (e o botão X, se
    /// <paramref name="aoFechar"/> não for null). Retorna a área de conteúdo (abaixo da barra de título).
    /// </summary>
    public static RectTransform Janela(RectTransform rt, string titulo, Action aoFechar = null, float alturaTitulo = AlturaTituloJanela,
        bool tresBotoes = false)
    {
        Imagem(rt, Win95UI.Elevado);
        var borda = 3f * Win95UI.Pixel;
        var barra = BarraTitulo(rt, titulo, tresBotoes ? null : aoFechar, alturaTitulo);
        if (tresBotoes) BotoesJanela(barra, alturaTitulo, aoFechar);
        barra.anchorMin = new Vector2(0f, 1f);
        barra.anchorMax = new Vector2(1f, 1f);
        barra.pivot = new Vector2(0.5f, 1f);
        barra.offsetMin = new Vector2(borda, -borda - alturaTitulo);
        barra.offsetMax = new Vector2(-borda, -borda);
        var conteudo = Local(rt, "Conteudo", 0, 0, 1, 1);
        Esticar(conteudo);
        conteudo.offsetMin = new Vector2(borda, borda);
        conteudo.offsetMax = new Vector2(-borda, -(borda + alturaTitulo + Win95UI.Pixel));
        return conteudo;
    }

    /// <summary>
    /// Os três botões do canto da barra de título (minimizar e maximizar de enfeite, X fecha com
    /// <paramref name="aoFechar"/>), iguais aos da janela principal.
    /// </summary>
    public static void BotoesJanela(RectTransform barra, float altura, Action aoFechar)
    {
        var lado = altura - 2f * Win95UI.Pixel - 4f;
        var rotulos = new[] { "_", "\u25A1", "x" };
        for (var i = 0; i < 3; i++)
        {
            var b = Local(barra, "Botao" + i, 0, 0, lado * 1.15f, lado);
            b.anchorMin = b.anchorMax = new Vector2(1f, 0.5f);
            b.pivot = new Vector2(1f, 0.5f);
            // X encostado na direita; minimizar e maximizar juntos, com 2 px de folga antes do X.
            b.anchoredPosition = new Vector2(i == 2 ? -Win95UI.Pixel : -Win95UI.Pixel - (2 - i) * lado * 1.15f - 2f * Win95UI.Pixel, 0f);
            var acao = i == 2 ? aoFechar : null;
            BotaoWin95(b, rotulos[i], lado * 0.8f, () => acao?.Invoke());
        }
        var texto = barra.Find("TextoTitulo") as RectTransform;
        if (texto != null) texto.offsetMax = new Vector2(-(lado * 3.6f + 4f * Win95UI.Pixel), 0f);
    }

    /// <summary>Barra de título azul (título em branco à esquerda, botão X à direita se houver ação de fechar).</summary>
    public static RectTransform BarraTitulo(Transform pai, string titulo, Action aoFechar, float altura)
    {
        var barra = Local(pai, "Titulo", 0, 0, 100f, altura);
        Imagem(barra, Win95UI.Liso, Win95UI.Azul);
        var t = Texto(barra, titulo, altura * 0.62f, Peso.Negrito, TextAlignmentOptions.MidlineLeft, false);
        t.color = Color.white;
        Esticar(t.rectTransform);
        t.rectTransform.offsetMin = new Vector2(altura * 0.3f, 0f);
        t.rectTransform.offsetMax = new Vector2(-(altura * 1.3f), 0f);
        t.enableAutoSizing = true;
        t.fontSizeMin = 12f;
        t.fontSizeMax = altura * 0.62f;
        t.name = "TextoTitulo";
        if (aoFechar != null)
        {
            var lado = altura - 2f * Win95UI.Pixel;
            var x = Local(barra, "Fechar", 0, 0, lado * 1.15f, lado);
            x.anchorMin = x.anchorMax = new Vector2(1f, 0.5f);
            x.pivot = new Vector2(1f, 0.5f);
            x.anchoredPosition = new Vector2(-Win95UI.Pixel, 0f);
            BotaoWin95(x, "x", lado * 0.85f, aoFechar);
        }
        return barra;
    }

    // ------------------------------------------------------------ Sprites gerados (cantos arredondados)

    public static Sprite Arredondado()
    {
        if (TemaUI.Win95) return Win95UI.Liso; // no Windows 95 os cantos são retos
        if (_arredondado == null) _arredondado = GerarArredondado(48, 10, 0, Color.white, Color.white);
        return _arredondado;
    }

    /// <summary>Fundo de vidro (branco a 10%, borda branca de 5, cantos de 20), fatiado.</summary>
    public static Sprite Vidro()
    {
        if (TemaUI.Win95) return Win95UI.Elevado;
        if (_vidro == null) _vidro = GerarArredondado(96, 20, 5, new Color(1, 1, 1, 0.1f), Color.white);
        return _vidro;
    }

    private static Sprite GerarArredondado(int tam, int raio, int borda, Color preench, Color corBorda)
    {
        var tex = new Texture2D(tam, tam, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (var y = 0; y < tam; y++)
        for (var x = 0; x < tam; x++)
        {
            // distância até a borda do retângulo arredondado (positiva = dentro)
            var cx = Mathf.Clamp(x + 0.5f, raio, tam - raio);
            var cy = Mathf.Clamp(y + 0.5f, raio, tam - raio);
            var d = raio - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
            var a = Mathf.Clamp01(d + 0.5f);
            Color c;
            if (borda > 0 && d < borda) c = new Color(corBorda.r, corBorda.g, corBorda.b, corBorda.a * a);
            else c = new Color(preench.r, preench.g, preench.b, preench.a * a);
            tex.SetPixel(x, y, c);
        }
        tex.Apply();
        var b = raio + borda + 1;
        return Sprite.Create(tex, new Rect(0, 0, tam, tam), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
    }
}
