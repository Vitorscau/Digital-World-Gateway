using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD da batalha sem AR (Battle_Scene), montado com as peças do Figma ("Digital World Gateway", em
/// Resources/UI/Batalha): o painel azul de fundo (hud_painel) e, por cima, as peças brancas nas posições do Figma —
/// moldura do retrato (com a sprite pixel art sobre a cor do elemento), moldura do nível, quadradinho do tipo,
/// barra de HP (com o degrau) e barra de MP, as duas com o valor dentro. O nome fica no painel, entre o nível e o HP.
/// O inimigo fica em cima à direita e o parceiro embaixo à esquerda. As barras descem suaves e a de HP muda de cor
/// (verde → amarelo → vermelho).
/// </summary>
public class HudBatalha : MonoBehaviour
{
    // Cores das barras (referência do Figma): cheia, trilho (parte vazia) e borda interna escura.
    private static readonly Color CorHp = new Color32(0x00, 0xFD, 0xC9, 0xFF);
    private static readonly Color CorHpTrilho = new Color32(0x04, 0xAF, 0xB2, 0xFF);
    private static readonly Color CorHpBorda = new Color32(0x05, 0x97, 0x9C, 0xFF);
    private static readonly Color CorMP = new Color32(0x00, 0xA8, 0xF3, 0xFF);
    private static readonly Color CorMpTrilho = new Color32(0x0A, 0x5F, 0xA2, 0xFF);
    private static readonly Color CorMpBorda = new Color32(0x07, 0x54, 0x7F, 0xFF);
    private static readonly Color CorTextoBarra = Color.white; // números dentro das barras

    // Medidas do Figma (1x); no HUD tudo fica 1,5x.
    private const float E = 1.5f;
    private const float F = E / 2f; // escala das fontes (foram ajustadas em 2x)
    private const float LarguraPainel = 437f, AlturaPainel = 129f;
    private static readonly Rect Retrato = new Rect(7f, 7f, 101f, 114f);
    private static readonly Rect Nivel = new Rect(123f, 7f, 75f, 23f);
    private static readonly Rect Tipo = new Rect(203f, 5f, 25f, 25f);
    private static readonly Rect Hp = new Rect(123f, 71f, 306f, 31f);
    private const float AlturaHpPrincipal = 21f; // a barra de HP sem o degrau de baixo
    private static readonly Rect Mp = new Rect(173f, 101f, 231f, 19f);
    private static readonly Rect Nome = new Rect(123f, 32f, 300f, 38f);

    private class Cartao
    {
        public CriaturaArena Quem;
        public Image Vida, Mp;
        public TMP_Text TextoVida, TextoMp;
        public float VidaMostrada = 1f, MpMostrado = 1f;
        public RectTransform Painel;
        public TMP_Text TextoStatus; // efeitos de status ativos (PSN, PAR...), logo abaixo do painel
        public string StatusMostrado = "";
    }

    private Cartao _jogador, _inimigo;

    private static Sprite Forma(string nome)
    {
        if (TemaUI.Win95)
        {
            // Tema Windows 95: painel cinza em relevo; retrato, DP e barras em campos afundados; sem os traços brancos.
            if (nome.EndsWith("_borda") || nome.EndsWith("_borda_interna")) return null;
            switch (nome)
            {
                case "hud_painel": return Win95UI.Elevado;
                case "hud_retrato":
                case "hud_nivel":
                case "hud_hp":
                case "hud_mp": return Win95UI.Afundado;
            }
        }
        return Resources.Load<Sprite>("UI/Batalha/" + nome);
    }

    // Cores das barras no tema Windows 95 (campo branco, parte cheia verde / azul, números pretos).
    private static readonly Color CorHpWin95 = new Color32(0x00, 0xB0, 0x00, 0xFF);
    private static readonly Color CorMpWin95 = new Color32(0x50, 0x90, 0xFF, 0xFF);

    public static HudBatalha Criar(Transform canvas, CriaturaArena jogador, CriaturaArena inimigo)
    {
        var hud = new GameObject("HUD_Batalha", typeof(RectTransform)).AddComponent<HudBatalha>();
        var rt = (RectTransform)hud.transform;
        rt.SetParent(canvas, false);
        UIPadrao.Esticar(rt);
        hud._inimigo = hud.MontarCartao(rt, inimigo, new Vector2(1f, 1f), new Vector2(-24f, -110f));
        hud._jogador = hud.MontarCartao(rt, jogador, new Vector2(0f, 0f), new Vector2(24f, 150f));
        MontarStatus(hud._inimigo);
        MontarStatus(hud._jogador);
        return hud;
    }

    private Cartao MontarCartao(RectTransform pai, CriaturaArena quem, Vector2 canto, Vector2 posicao)
    {
        var c = new Cartao { Quem = quem };
        var ficha = quem != null && quem.Dados != null ? quem.Dados.Base : null;

        // Painel azul de fundo.
        var painel = Peca(pai, quem != null ? quem.name : "Cartao", "hud_painel", Color.white, new Rect(0f, 0f, LarguraPainel, AlturaPainel));
        painel.anchorMin = painel.anchorMax = canto;
        painel.pivot = canto;
        painel.anchoredPosition = posicao;
        c.Painel = painel;
        Borda(painel, "hud_painel"); // traço branco em volta do painel azul

        // Retrato: moldura do Figma na cor do elemento, com a sprite do Digimon.
        var corRetrato = Color.Lerp(Color.white, TelaStorage.CorForteDoElemento(ficha), 0.65f);
        var quadro = Peca(painel, "Retrato", "hud_retrato", corRetrato, Retrato);
        if (ficha != null)
        {
            var sprite = UIPadrao.Imagem(quadro, "Digimon", null, Color.white, false);
            Colocar(sprite, 14f * F, 20f * F, Retrato.width * E - 28f * F, Retrato.height * E - 40f * F);
            var img = sprite.GetComponent<Image>();
            img.raycastTarget = false;
            img.preserveAspect = true;
            if (!SpritesDigimon.Mostrar(img, ficha))
            {
                Object.DestroyImmediate(img); // (um objeto só pode ter um gráfico)
                var foto = sprite.gameObject.AddComponent<RawImage>();
                foto.texture = RetratoDigimon.Obter(ficha, 256);
                foto.raycastTarget = false;
            }
        }
        Borda(quadro, "hud_retrato"); // traço branco em volta do retrato

        // Moldura do nível (branca, em azul): agora o DP (Digimon Power), já que não há nível (estilo Next Order).
        var etiqueta = Peca(painel, "Nivel", "hud_nivel", Color.white, Nivel);
        var dp = quem != null && quem.Dados != null ? CrescimentoDigimon.DP(quem.Dados).ToString() : "-";
        var tNivel = UIPadrao.Texto(etiqueta, $"<size={Mathf.RoundToInt(24f * F)}>DP</size> {dp}", 30f * F, true, TextAlignmentOptions.Center);
        tNivel.enableAutoSizing = true;
        tNivel.fontSizeMax = 30f * F;
        tNivel.fontSizeMin = 14f * F;
        tNivel.color = EstiloUI.Atual.AzulSelecionado;
        UIPadrao.Esticar(tNivel.rectTransform, 4, 0);

        // Quadradinho do tipo: cor do elemento com o símbolo branco no centro.
        var iconeTipo = TelaStorage.IconeTipoBranco(ficha);
        if (iconeTipo != null)
        {
            var cor = TelaStorage.CorForteDoElemento(ficha);
            if (cor.r * 0.3f + cor.g * 0.59f + cor.b * 0.11f > 0.8f) cor *= 0.72f; // Light/Wind: escurece para o branco aparecer
            cor.a = 1f;
            var quadrado = UIPadrao.Imagem(painel, "Tipo", FigmaUI.Arredondado(), cor, true);
            Colocar(quadrado, Tipo.x * E, Tipo.y * E, Tipo.width * E, Tipo.height * E);
            var qi = quadrado.GetComponent<Image>();
            qi.raycastTarget = false;
            qi.pixelsPerUnitMultiplier = 1.5f;
            var simbolo = UIPadrao.Imagem(quadrado, "Simbolo", iconeTipo, Color.white, false);
            Colocar(simbolo, 6f * F, 6f * F, Tipo.width * E - 12f * F, Tipo.height * E - 12f * F);
            var si = simbolo.GetComponent<Image>();
            si.preserveAspect = true;
            si.raycastTarget = false;
        }

        // Nome branco no painel azul, entre o nível e a barra de HP.
        var nome = UIPadrao.Texto(painel, ficha != null ? ficha.Name.Trim() : quem != null ? quem.name : "", 50f * F, true, TextAlignmentOptions.MidlineLeft);
        nome.color = TemaUI.Win95 ? Win95UI.Texto : Color.white;
        nome.outlineWidth = 0f;
        Colocar(nome.rectTransform, Nome.x * E, Nome.y * E, Nome.width * E, Nome.height * E);

        // Barra de HP (com o degrau) e de MP: parte vazia transparente, a cheia por cima, traço branco e o valor dentro.
        if (TemaUI.Win95)
        {
            MontarWin95(c, painel, nome, ficha != null ? ficha.Name.Trim() : quem != null ? quem.name : "");
            return c;
        }
        c.Vida = BarraForma(painel, "hud_hp", Hp, CorHp, CorHpTrilho, CorHpBorda);
        c.TextoVida = TextoNaBarra(painel, new Rect(Hp.x, Hp.y, Hp.width - 8f, AlturaHpPrincipal), 34f * F);
        // Branco em cima do verde-água claro: um contorno azul fino para dar leitura.
        c.TextoVida.outlineWidth = TemaUI.Win95 ? 0f : 0.15f;
        c.TextoVida.outlineColor = EstiloUI.Atual.AzulSelecionado;
        c.Mp = BarraForma(painel, "hud_mp", Mp, CorMP, CorMpTrilho, CorMpBorda);
        c.TextoMp = TextoNaBarra(painel, new Rect(Mp.x, Mp.y, Mp.width - 30f, Mp.height), 26f * F);
        return c;
    }

    // ------------------------------------------------------------ Tema Windows 95

    private const float AlturaTituloWin95 = 44f;
    private static readonly Color CorBlocoHp = new Color32(0x00, 0x80, 0x80, 0xFF); // HP: verde-azulado do Windows 95
    private static readonly Color CorBlocoMp = new Color32(0x00, 0x00, 0x80, 0xFF); // SP: azul da barra de progresso
    private static Sprite _blocoBranco;

    /// <summary>
    /// Cartão como janela: barra de título azul com o nome, e o HP e o MP como barras de progresso (campo afundado com
    /// blocos). Os números ficam acima das barras, onde antes ficava o nome.
    /// </summary>
    private static void MontarWin95(Cartao c, RectTransform painel, TMP_Text nome, string titulo)
    {
        // Abre espaço em cima para a barra de título.
        foreach (RectTransform filho in painel) filho.anchoredPosition -= new Vector2(0f, AlturaTituloWin95);
        painel.sizeDelta += new Vector2(0f, AlturaTituloWin95);
        var borda = 3f * Win95UI.Pixel;
        var barra = FigmaUI.BarraTitulo(painel, titulo, null, AlturaTituloWin95 - borda);
        barra.anchorMin = new Vector2(0f, 1f);
        barra.anchorMax = new Vector2(1f, 1f);
        barra.pivot = new Vector2(0.5f, 1f);
        barra.offsetMin = new Vector2(borda, -AlturaTituloWin95);
        barra.offsetMax = new Vector2(-borda, -borda);
        nome.gameObject.SetActive(false);

        var y = AlturaTituloWin95 / E; // deslocamento em medidas do Figma
        c.Vida = BarraWin95(painel, new Rect(Hp.x, Hp.y + y - 2f, Hp.width, 20f), CorBlocoHp);
        c.Mp = BarraWin95(painel, new Rect(Hp.x, Hp.y + y + 24f, Hp.width, 20f), CorBlocoMp);
        c.TextoVida = TextoNaBarra(painel, new Rect(Nome.x, Nome.y + y - 2f, 150f, 36f), 30f * F);
        c.TextoVida.alignment = TextAlignmentOptions.MidlineLeft;
        c.TextoMp = TextoNaBarra(painel, new Rect(Nome.x + 155f, Nome.y + y - 2f, 150f, 36f), 30f * F);
        c.TextoMp.alignment = TextAlignmentOptions.MidlineLeft;
    }

    /// <summary>Barra de progresso do Windows 95: campo afundado e blocos coloridos; devolve a parte cheia.</summary>
    private static Image BarraWin95(RectTransform pai, Rect r, Color cor)
    {
        var campo = UIPadrao.Imagem(pai, "Barra", Win95UI.AfundadoFino, Color.white, true);
        Colocar(campo, r.x * E, r.y * E, r.width * E, r.height * E);
        campo.GetComponent<Image>().raycastTarget = false;
        var m = 2f * Win95UI.Pixel;
        var trilho = new GameObject("Trilho", typeof(RectTransform)).GetComponent<RectTransform>();
        trilho.SetParent(campo, false);
        UIPadrao.Esticar(trilho, m, m);
        if (_blocoBranco == null)
        {
            // Bloco branco (pintado pela cor da barra) com 1 px de folga à direita, igual ao Win95UI.Bloco.
            var t = new Texture2D(4, 6, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            for (var py = 0; py < 6; py++)
            for (var px = 0; px < 4; px++)
                t.SetPixel(px, py, px < 3 ? Color.white : Color.clear);
            t.Apply();
            _blocoBranco = Sprite.Create(t, new Rect(0, 0, 4, 6), new Vector2(0.5f, 0.5f), 100f / Win95UI.Pixel);
        }
        var cheia = UIPadrao.Imagem(trilho, "Cheia", _blocoBranco, cor, false).GetComponent<Image>();
        var crt = cheia.rectTransform;
        crt.anchorMin = Vector2.zero;
        crt.anchorMax = Vector2.one;
        crt.offsetMin = crt.offsetMax = Vector2.zero;
        cheia.type = Image.Type.Tiled;
        cheia.pixelsPerUnitMultiplier = 6f * Win95UI.Pixel / Mathf.Max(1f, r.height * E - 2f * m);
        cheia.raycastTarget = false;
        return cheia;
    }

    /// <summary>Mostra a fração cheia da barra (no Windows 95 a parte cheia encolhe, para os blocos não esticarem).</summary>
    private static void Encher(Image cheia, float fracao)
    {
        if (!TemaUI.Win95)
        {
            cheia.fillAmount = fracao;
            return;
        }
        var rt = cheia.rectTransform;
        rt.anchorMax = new Vector2(Mathf.Clamp01(fracao), 1f);
        cheia.enabled = fracao > 0.001f;
    }

    /// <summary>Traço branco da forma (imagem "_borda" gerada a partir dela), por cima de tudo dentro de <paramref name="pai"/>.</summary>
    private static void Borda(RectTransform pai, string forma)
    {
        var s = Forma(forma + "_borda");
        if (s == null) return;
        var b = UIPadrao.Imagem(pai, "Borda", s, Color.white, false);
        UIPadrao.Esticar(b);
        b.GetComponent<Image>().raycastTarget = false;
    }

    /// <summary>Uma peça do Figma (posição e tamanho em 1x) pintada com <paramref name="cor"/>.</summary>
    private static RectTransform Peca(RectTransform pai, string nome, string forma, Color cor, Rect r)
    {
        var s = Forma(forma);
        var rt = UIPadrao.Imagem(pai, nome, s != null ? s : FigmaUI.Arredondado(), cor, s == null || Win95UI.EhPeca(s));
        Colocar(rt, r.x * E, r.y * E, r.width * E, r.height * E);
        rt.GetComponent<Image>().raycastTarget = false;
        return rt;
    }

    /// <summary>
    /// Barra com a forma do Figma: trilho escuro (parte vazia), a parte cheia por cima preenchendo da esquerda,
    /// uma faixa escura de borda por dentro e o traço branco por fora de tudo.
    /// </summary>
    private static Image BarraForma(RectTransform pai, string forma, Rect r, Color cor, Color trilho, Color borda)
    {
        if (TemaUI.Win95)
        {
            trilho = Color.white;
            cor = forma == "hud_hp" ? CorHpWin95 : CorMpWin95;
        }
        var fundo = Peca(pai, "Barra_" + forma, forma, trilho, r);
        var s = TemaUI.Win95 ? Win95UI.Liso : Forma(forma);
        var cheia = UIPadrao.Imagem(fundo, "Cheia", s != null ? s : FigmaUI.Arredondado(), cor, false).GetComponent<Image>();
        UIPadrao.Esticar(cheia.rectTransform);
        if (TemaUI.Win95) UIPadrao.Esticar(cheia.rectTransform, 2f * Win95UI.Pixel, 2f * Win95UI.Pixel); // dentro do campo
        cheia.raycastTarget = false;
        cheia.type = Image.Type.Filled;
        cheia.fillMethod = Image.FillMethod.Horizontal;
        cheia.fillOrigin = (int)Image.OriginHorizontal.Left;
        cheia.fillAmount = 1f;
        var interna = Forma(forma + "_borda_interna");
        if (interna != null)
        {
            var bi = UIPadrao.Imagem(fundo, "BordaInterna", interna, borda, false);
            UIPadrao.Esticar(bi);
            bi.GetComponent<Image>().raycastTarget = false;
        }
        Borda(fundo, forma);
        return cheia;
    }

    private static TMP_Text TextoNaBarra(RectTransform pai, Rect r, float tamanho)
    {
        var t = UIPadrao.Texto(pai, "", tamanho, true, TextAlignmentOptions.MidlineRight);
        t.color = TemaUI.Win95 ? Win95UI.Texto : CorTextoBarra;
        t.outlineWidth = 0f;
        Colocar(t.rectTransform, r.x * E, r.y * E, r.width * E, r.height * E);
        return t;
    }

    private static void Colocar(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    /// <summary>Linha dos efeitos de status logo abaixo do painel (siglas coloridas, com contorno para ler em cima da arena).</summary>
    private static void MontarStatus(Cartao c)
    {
        if (c?.Painel == null) return;
        var t = UIPadrao.Texto(c.Painel, "", 34f * F, true, TextAlignmentOptions.TopLeft);
        var r = t.rectTransform;
        r.anchorMin = new Vector2(0f, 0f);
        r.anchorMax = new Vector2(1f, 0f);
        r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(8f, -6f);
        r.sizeDelta = new Vector2(0f, 48f * F);
        t.outlineWidth = 0.25f;
        t.outlineColor = new Color(0f, 0f, 0f, 0.85f);
        t.raycastTarget = false;
        c.TextoStatus = t;
    }

    private void Update()
    {
        Atualizar(_jogador);
        Atualizar(_inimigo);
    }

    private static void Atualizar(Cartao c)
    {
        if (c == null || c.Quem == null) return;
        var vida = c.Quem.VidaAtual / (float)Mathf.Max(1, c.Quem.VidaMaxima);
        c.VidaMostrada = Mathf.MoveTowards(c.VidaMostrada, vida, Time.unscaledDeltaTime * 1.5f);
        Encher(c.Vida, c.VidaMostrada);
        c.TextoVida.text = TemaUI.Win95 ? $"HP {c.Quem.VidaAtual}/{c.Quem.VidaMaxima}" : $"{c.Quem.VidaAtual}/{c.Quem.VidaMaxima}";
        var mp = c.Quem.MPAtual / (float)Mathf.Max(1, c.Quem.MPMaximo);
        c.MpMostrado = Mathf.MoveTowards(c.MpMostrado, mp, Time.unscaledDeltaTime * 2f);
        Encher(c.Mp, c.MpMostrado);
        c.TextoMp.text = TemaUI.Win95 ? $"MP {c.Quem.MPAtual}/{c.Quem.MPMaximo}" : $"{c.Quem.MPAtual}/{c.Quem.MPMaximo}";
        if (c.TextoStatus != null)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var e in c.Quem.StatusAtivos)
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(InfoStatus.Cor(e))).Append('>').Append(InfoStatus.Sigla(e)).Append("</color>  ");
            var texto = sb.ToString();
            if (texto != c.StatusMostrado) { c.StatusMostrado = texto; c.TextoStatus.text = texto; }
        }
    }
}
