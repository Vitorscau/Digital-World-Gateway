using TMPro;
using UnityEngine;

/// <summary>
/// Tela "Level Up" (Figma: 202509): aparece por cima do mapa quando o Tamer sobe de nível.
/// Mostra o novo nível no hexágono e o prêmio (1 Meat por nível) no canto de cima.
/// </summary>
public class TelaLevelUp : TelaFigma
{
    private int _nivel, _premio;

    /// <summary>Mostra a tela se o Tamer subiu de nível desde a última vez. Retorna true se mostrou.</summary>
    public static bool MostrarSePreciso()
    {
        var p = PerfilJogador.Atual;
        if (p.nivel <= p.nivelMostrado) return false;
        var niveis = p.nivel - p.nivelMostrado;
        p.nivelMostrado = p.nivel;
        p.AdicionarItem(Itens.Meat, niveis); // prêmio: 1 Meat por nível
        p.Salvar();
        var tela = Abrir<TelaLevelUp>();
        tela.Preencher(p.nivel, niveis);
        return true;
    }

    protected override void Construir()
    {
        if (TemaUI.Win95)
        {
            // Só escurece um pouco o mapa e bloqueia os toques; a janela vem em Preencher.
            var veu = FigmaUI.Ret(Raiz, "Veu", 0, 0, 1, 1);
            FigmaUI.TelaCheia(veu);
            FigmaUI.Imagem(veu, null, new Color(0f, 0f, 0f, 0.35f)).raycastTarget = true;
            return;
        }
        // Fundo azul a 66%, deixando o mapa aparecer por trás.
        FigmaUI.Fundo(Raiz, 0.66f);
    }

    /// <summary>Tema Windows 95: janela "Level Up!" com o novo nível num campo branco, o prêmio e o OK.</summary>
    private void PreencherWin95(int nivel, int premio)
    {
        Titulo = "Level Up";
        const float w = 820f, h = 900f;
        var janela = FigmaUI.Ret(Raiz, "Janela", (FigmaUI.Largura - w) / 2f, 560f, w, h);
        var miolo = FigmaUI.Janela(janela, "Level Up!", Fechar, 58f);
        var largura = w - 6f * Win95UI.Pixel;

        var icone = FigmaUI.Local(miolo, "Icone", 34f, 34f, 32f * Win95UI.Pixel, 32f * Win95UI.Pixel);
        FigmaUI.Imagem(icone, Win95UI.Icone("computador")).preserveAspect = true;
        var aviso = FigmaUI.Texto(FigmaUI.Local(miolo, "Aviso", 34f + 32f * Win95UI.Pixel + 26f, 34f, largura - 160f - 32f * Win95UI.Pixel, 80f),
            "Congratulations, Tamer!\nYou reached a new level.", 36f, FigmaUI.Peso.Normal, TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(aviso.rectTransform);
        aviso.textWrappingMode = TextWrappingModes.Normal;

        // Novo nível num campo branco afundado.
        var campo = FigmaUI.Local(miolo, "Nivel", (largura - 420f) / 2f, 160f, 420f, 230f);
        FigmaUI.Imagem(campo, Win95UI.Afundado);
        var rotulo = FigmaUI.Texto(campo, "Tamer Level", 34f, FigmaUI.Peso.Normal, TextAlignmentOptions.Top, false);
        FigmaUI.Esticar(rotulo.rectTransform);
        rotulo.rectTransform.offsetMax = new Vector2(0f, -18f);
        var numero = FigmaUI.Texto(campo, nivel.ToString(), 130f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Bottom, false);
        FigmaUI.Esticar(numero.rectTransform);
        numero.rectTransform.offsetMin = new Vector2(0f, 14f);
        numero.color = Win95UI.Azul;
        numero.gameObject.AddComponent<SemContraste>();

        // Prêmio: ícone do Meat numa moldura afundada e a quantidade.
        FigmaUI.Imagem(FigmaUI.Local(miolo, "Linha", 34f, 430f, largura - 68f, 2f * Win95UI.Pixel), Win95UI.Linha);
        var tPremio = FigmaUI.Texto(FigmaUI.Local(miolo, "Premio", 34f, 450f, 400f, 60f), "Reward:", 36f, FigmaUI.Peso.Normal,
            TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(tPremio.rectTransform);
        var quadro = FigmaUI.Local(miolo, "Item", 60f, 530f, 122f, 122f);
        TelaBag.IconeRecortado(quadro, Itens.Meat);
        var moldura = FigmaUI.Local(miolo, "Moldura", 54f, 524f, 134f, 134f);
        FigmaUI.Imagem(moldura, Win95UI.MolduraAfundada);
        var qtd = FigmaUI.Texto(FigmaUI.Local(miolo, "Quantidade", 214f, 530f, 400f, 122f), $"Meat x{premio}", 40f, FigmaUI.Peso.Normal,
            TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(qtd.rectTransform);

        var ok = FigmaUI.Local(miolo, "OK", 0, 0, 300f, 100f);
        ok.anchorMin = ok.anchorMax = ok.pivot = new Vector2(0.5f, 0f);
        ok.anchoredPosition = new Vector2(0f, 34f);
        FigmaUI.BotaoWin95(ok, "OK", 40f, Fechar);
    }

    private void Preencher(int nivel, int premio)
    {
        _nivel = nivel;
        _premio = premio;
        if (TemaUI.Win95)
        {
            PreencherWin95(nivel, premio);
            return;
        }

        FigmaUI.TextoEm(Raiz, 0, 514f, FigmaUI.Largura, 107f, "Level Up", 128f, FigmaUI.Peso.Normal);

        // Hexágono (289 x 250) com o número.
        var hex = FigmaUI.Ret(Raiz, "Hexagono", 370f, 693f, 289f, 289f);
        var img = FigmaUI.Imagem(FigmaUI.Local(hex, "Imagem", 19.4f, 0, 250.3f, 289f), FigmaUI.S("levelup_hexagono"));
        img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        img.rectTransform.anchoredPosition += new Vector2(125.15f, -144.5f);
        img.rectTransform.localEulerAngles = new Vector3(0, 0, 90f);
        FigmaUI.TextoEm(Raiz, 0, 784f, FigmaUI.Largura, 107f, nivel.ToString(), 128f, FigmaUI.Peso.Negrito);

        FigmaUI.BotaoBack(Raiz, 317f, 1472f, Fechar);

        // Prêmio no canto de cima: ícone do Meat com cantos de mira e "1x".
        var janela = FigmaUI.Ret(Raiz, "Premio", 845f, 41f, 122f, 122f);
        TelaBag.IconeRecortado(janela, Itens.Meat);
        var a = FigmaUI.S("levelup_canto_a");
        var b = FigmaUI.S("levelup_canto_b");
        Canto(838f, 34f, b, 180f, false);
        Canto(838f, 134f, b, 180f, true);
        Canto(932.5f, 34f, a, 0f, true);
        Canto(932.5f, 134f, a, 0f, false);
        FigmaUI.TextoEm(Raiz, 967f, 73f, 120f, 58f, $"{premio}x", 48f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left);
    }

    private void Canto(float x, float y, Sprite s, float rotacao, bool espelharY)
    {
        var rt = FigmaUI.Ret(Raiz, "Canto", x, y, 40.5f, 36.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition += new Vector2(20.25f, -18.25f);
        rt.localEulerAngles = new Vector3(0, 0, rotacao);
        if (espelharY) rt.localScale = new Vector3(1, -1, 1);
        FigmaUI.Imagem(rt, s);
    }
}
