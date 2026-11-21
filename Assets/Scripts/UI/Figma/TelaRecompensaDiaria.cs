using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Recompensa diária (login): aparece no mapa uma vez por dia. São 7 dias seguidos com prêmios cada vez melhores
/// (o 7º dá um Digilure); pular um dia volta para o dia 1, e depois do 7º recomeça.
/// O estado fica no perfil: diaRecompensa (último dia coletado) e diasSeguidos.
/// </summary>
public class TelaRecompensaDiaria : TelaFigma
{
    private struct Premio
    {
        public int Bits;
        public RecompensaItem[] Itens;
        public Premio(int bits, params RecompensaItem[] itens) { Bits = bits; Itens = itens; }
    }

    private static readonly Premio[] Premios =
    {
        new Premio(100),
        new Premio(0, new RecompensaItem(Itens.Meat, 3)),
        new Premio(150, new RecompensaItem(Itens.Bandage, 2)),
        new Premio(0, new RecompensaItem("small_recovery", 2)),
        new Premio(200, new RecompensaItem(Ovos.ItemIncubadora, 1)),
        new Premio(0, new RecompensaItem("blue_apple", 2), new RecompensaItem("red_berry", 2)),
        new Premio(300, new RecompensaItem(Itens.Digilure, 1)),
    };

    private static readonly Color Amarelo = FigmaUI.Hex("#FFE14D");

    // Painel na tela do Figma (1029 x 2228)
    private const float PX = 50f, PY = 400f, PW = 929f, PH = 1240f;
    private const float CelW = 195f, CelH = 250f, Vao = 18f;

    private int _dia;            // dia de hoje na sequência (1..7)
    private bool _coletou;
    private RectTransform[] _celulas = new RectTransform[7];
    private TMP_Text _botaoTexto;

    private static string Hoje => DateTime.Now.ToString("yyyy-MM-dd");

    /// <summary>Ainda não coletou a recompensa de hoje?</summary>
    public static bool Pendente => PerfilJogador.Atual != null && PerfilJogador.Atual.diaRecompensa != Hoje;

    /// <summary>Qual dia da sequência é hoje (1..7), contando se ontem foi coletado.</summary>
    private static int DiaDeHoje()
    {
        var p = PerfilJogador.Atual;
        if (p.diaRecompensa == Hoje) return Mathf.Clamp(p.diasSeguidos, 1, 7);
        var ontem = DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd");
        return p.diaRecompensa == ontem && p.diasSeguidos < 7 ? p.diasSeguidos + 1 : 1;
    }

    /// <summary>Abre a tela se a recompensa de hoje ainda não foi coletada (só no mapa, sem outra tela). Retorna true se abriu.</summary>
    public static bool MostrarSePreciso()
    {
        if (!Pendente || AlgumaAberta || Dialogo.Aberto || SceneManager.GetActiveScene().name != Cenas.Mapa) return false;
        Abrir<TelaRecompensaDiaria>();
        return true;
    }

    protected override void Construir()
    {
        _dia = DiaDeHoje();
        _coletou = !Pendente;

        var veu = FigmaUI.Ret(Raiz, "Veu", 0, 0, 1, 1);
        FigmaUI.TelaCheia(veu);
        FigmaUI.Imagem(veu, null, new Color(0, 0, 0, 0.55f)).raycastTarget = true;

        RectTransform painel;
        if (TemaUI.Win95)
        {
            // Janela de verdade: barra de título "Daily Reward" com o X (fechar = coletar e sair).
            var janela = FigmaUI.Ret(Raiz, "Janela", PX, PY - AlturaTitulo, PW, PH + AlturaTitulo);
            painel = FigmaUI.Janela(janela, "Daily Reward", Fechar, AlturaTitulo);
            Titulo = "Daily Reward";
        }
        else
        {
            painel = FigmaUI.PainelAzul(FigmaUI.Ret(Raiz, "Painel", PX, PY, PW, PH));
            // X no canto de cima, como nas janelas (fechar = coletar e sair).
            var x = FigmaUI.Ret(Raiz, "Fechar", PX + PW - 110f, PY + 20f, 90f, 90f);
            var t = FigmaUI.Texto(x, "X", 56f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center);
            FigmaUI.Esticar(t.rectTransform);
            FigmaUI.BotaoEm(x, Fechar);
        }
        var titulo = FigmaUI.TextoLocal(painel, 0f, 40f, PW, 80f, "Daily Reward", 60f, FigmaUI.Peso.Negrito);
        titulo.color = Amarelo;
        if (TemaUI.Win95) titulo.gameObject.SetActive(false); // o nome já está na barra de título
        FigmaUI.TextoLocal(painel, 0f, TemaUI.Win95 ? 60f : 125f, PW, 55f, $"Day {_dia} in a row", 38f, FigmaUI.Peso.Normal);

        // Dias 1-4 na primeira linha; 5, 6 e o 7º (largo) na segunda.
        var largura = 4 * CelW + 3 * Vao;
        var x0 = (PW - largura) / 2f;
        for (var i = 0; i < 7; i++)
        {
            float x, y, w = CelW;
            if (i < 4) { x = x0 + i * (CelW + Vao); y = 220f; }
            else { x = x0 + (i - 4) * (CelW + Vao); y = 220f + CelH + 30f; if (i == 6) w = CelW * 2 + Vao; }
            _celulas[i] = Celula(painel, i, x, y, w);
        }

        var hoje = Premios[_dia - 1];
        FigmaUI.TextoLocal(painel, 40f, 800f, PW - 80f, 60f, "Today", 36f, FigmaUI.Peso.Negrito).color = Amarelo;
        FigmaUI.TextoLocal(painel, 40f, 860f, PW - 80f, 120f, Descrever(hoje), 36f, FigmaUI.Peso.Normal);

        var botao = FigmaUI.BotaoBack(Raiz, PX + (PW - 395f) / 2f, PY + 1030f, AoTocarBotao, _coletou ? "OK" : "Collect");
        _botaoTexto = botao.GetComponentInChildren<TMP_Text>();
    }

    private RectTransform Celula(RectTransform painel, int i, float x, float y, float w)
    {
        var dia = i + 1;
        var ehHoje = dia == _dia;
        if (ehHoje)
        {
            // Moldura amarela em volta do dia de hoje.
            var moldura = FigmaUI.Local(painel, "Hoje", x - 8f, y - 8f, w + 16f, CelH + 16f);
            var img = FigmaUI.Imagem(moldura, FigmaUI.Arredondado(), Amarelo);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 0.5f;
        }
        var cel = FigmaUI.PainelAzul(FigmaUI.Local(painel, "Dia" + dia, x, y, w, CelH), true);
        if (dia == 7) cel.GetComponent<Image>().color = IndicadorDigilure.Roxo;
        FigmaUI.TextoLocal(cel, 0f, 10f, w, 50f, $"Day {dia}", 32f, FigmaUI.Peso.Negrito);

        var p = Premios[i];
        if (p.Itens.Length > 0)
        {
            var it = p.Itens[0];
            var icone = FigmaUI.Local(cel, "Icone", (w - 104f) / 2f, 66f, 104f, 104f);
            FigmaUI.Imagem(icone, Itens.Icone(it.Item)).preserveAspect = true;
            var extra = p.Itens.Length > 1 ? " +" : "";
            FigmaUI.TextoLocal(cel, 0f, 176f, w, 60f, $"{it.Quantidade}x{extra}", 34f, FigmaUI.Peso.Negrito);
        }
        else
            FigmaUI.TextoLocal(cel, 0f, 70f, w, 160f, $"{p.Bits}\nBIT", 44f, FigmaUI.Peso.Negrito);

        // Dias já coletados nesta sequência ficam apagados.
        var feito = dia < _dia || (dia == _dia && _coletou);
        if (feito) Apagar(cel);
        return cel;
    }

    private static void Apagar(RectTransform cel)
    {
        var grupo = cel.GetComponent<CanvasGroup>();
        if (grupo == null) grupo = cel.gameObject.AddComponent<CanvasGroup>();
        grupo.alpha = 0.4f;
    }

    private static string Descrever(Premio p)
    {
        var partes = new System.Collections.Generic.List<string>();
        if (p.Bits > 0) partes.Add($"{p.Bits} BIT");
        foreach (var it in p.Itens) partes.Add($"{it.Quantidade}x {Itens.Buscar(it.Item)?.Nome ?? it.Item}");
        return string.Join("  +  ", partes);
    }

    private const float AlturaTitulo = 58f;

    /// <summary>X da janela: se ainda não coletou, coleta antes de sair (o mapa reabriria a tela enquanto estiver pendente).</summary>
    public override void Fechar()
    {
        if (!_coletou) Coletar();
        base.Fechar();
    }

    private void AoTocarBotao()
    {
        if (_coletou) { Fechar(); return; }
        Coletar();
        StartCoroutine(Coletar(_celulas[_dia - 1]));
    }

    /// <summary>Entrega o prêmio de hoje (uma vez).</summary>
    private void Coletar()
    {
        if (_coletou) return;
        _coletou = true;
        var perfil = PerfilJogador.Atual;
        var premio = Premios[_dia - 1];
        perfil.bits += premio.Bits;
        foreach (var it in premio.Itens) perfil.AdicionarItem(it.Item, it.Quantidade);
        perfil.diaRecompensa = Hoje;
        perfil.diasSeguidos = _dia;
        perfil.maiorSequencia = Mathf.Max(perfil.maiorSequencia, _dia);
        perfil.Salvar();
        AvisoNaTela.Mostrar($"Day {_dia} reward: {Descrever(premio)}");
        if (_botaoTexto != null) _botaoTexto.text = "OK";
    }

    private System.Collections.IEnumerator Coletar(RectTransform cel)
    {
        // "Pulo" do dia coletado e depois ele apaga.
        var centro = cel.anchoredPosition + new Vector2(cel.rect.width * (0.5f - cel.pivot.x), cel.rect.height * (0.5f - cel.pivot.y));
        cel.pivot = new Vector2(0.5f, 0.5f);
        cel.anchoredPosition = centro;
        for (var t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            var k = 1f + 0.18f * Mathf.Sin(t / 0.35f * Mathf.PI);
            cel.localScale = new Vector3(k, k, 1f);
            yield return null;
        }
        cel.localScale = Vector3.one;
        Apagar(cel);
    }
}
