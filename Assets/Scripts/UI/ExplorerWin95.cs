using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tema Windows 95: telas de lista (Storage, Bag, Digidex, Scan Data) no formato de uma janela do Explorer —
/// barra de ferramentas em cima (busca e botões de filtro), a área branca afundada ocupando a janela e a barra de
/// status embaixo ("N object(s)"). O nome da tela fica na barra de título da janela; fecha pelo X.
/// </summary>
public class ExplorerWin95
{
    private const float AlturaLinha = 128f, AlturaCombos = 104f, AlturaStatus = 58f, Margem = 10f;

    public TMP_InputField Busca { get; private set; }
    /// <summary>Retângulo da lista (dentro da área branca), para a rolagem.</summary>
    public RectTransform Lista { get; private set; }
    public TMP_Text Status { get; private set; }
    /// <summary>Chave do filtro escolhido ("" = todos).</summary>
    public string Filtro { get; private set; } = "";

    private readonly List<(Image img, string chave)> _botoes = new List<(Image, string)>();
    private readonly Dictionary<string, string> _combos = new Dictionary<string, string>();
    private RectTransform _raiz;

    /// <summary>Valor escolhido na caixa de seleção <paramref name="rotulo"/> ("" = todos).</summary>
    public string Combo(string rotulo) => _combos.TryGetValue(rotulo, out var v) ? v : "";

    /// <summary>
    /// Monta a janela do Explorer em <paramref name="raiz"/> (prancheta 1029 x 2228). <paramref name="aoMudar"/> é
    /// chamado quando a busca ou o filtro mudam. <paramref name="filtros"/>: rótulo e chave ("" = todos).
    /// </summary>
    public static ExplorerWin95 Montar(RectTransform raiz, Action aoMudar, params (string rotulo, string chave)[] filtros) =>
        Montar(raiz, aoMudar, filtros, null);

    /// <summary>
    /// Igual ao outro, com uma segunda linha de caixas de seleção (Win95 "combo box"): rótulo e opções (texto mostrado,
    /// chave). Cada caixa ganha "All" no começo. O valor escolhido sai em <see cref="Combo"/>.
    /// </summary>
    public static ExplorerWin95 Montar(RectTransform raiz, Action aoMudar, (string rotulo, string chave)[] filtros,
        (string rotulo, (string texto, string chave)[] opcoes)[] combos)
    {
        var e = new ExplorerWin95 { _raiz = raiz };
        FigmaUI.Fundo(raiz);
        var temCombos = combos != null && combos.Length > 0;
        var AlturaFerramentas = AlturaLinha + (temCombos ? AlturaCombos : 0f);

        // Barra de ferramentas: busca com lupa e os filtros (botões que ficam afundados quando escolhidos).
        var barra = FigmaUI.Ret(raiz, "Ferramentas", 0f, 0f, FigmaUI.Largura, AlturaFerramentas);
        FigmaUI.Imagem(barra, Win95UI.Liso, Win95UI.Cinza);
        FigmaUI.Imagem(FigmaUI.Local(barra, "Linha", 0f, AlturaFerramentas - 2f * Win95UI.Pixel, FigmaUI.Largura, 2f * Win95UI.Pixel), Win95UI.Linha);

        var larguraBusca = filtros.Length > 4 ? 400f : 470f;
        var campo = FigmaUI.Local(barra, "Busca", 16f, 20f, larguraBusca, 86f);
        FigmaUI.Imagem(campo, Win95UI.Afundado).raycastTarget = true;
        var lupa = FigmaUI.Local(campo, "Lupa", 10f, 8f, 70f, 70f);
        FigmaUI.Imagem(lupa, Win95UI.Icone("busca")).preserveAspect = true;
        var area = FigmaUI.Local(campo, "Texto", 90f, 0, larguraBusca - 104f, 86f);
        area.gameObject.AddComponent<RectMask2D>();
        var dica = FigmaUI.Texto(area, "Search...", 32f, FigmaUI.Peso.Normal, TextAlignmentOptions.MidlineLeft, false);
        dica.color = Win95UI.CinzaEscuro;
        FigmaUI.Esticar(dica.rectTransform);
        var texto = FigmaUI.Texto(area, "", 32f, FigmaUI.Peso.Normal, TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(texto.rectTransform);
        var input = campo.gameObject.AddComponent<TMP_InputField>();
        input.textViewport = area;
        input.textComponent = texto;
        input.placeholder = dica;
        input.fontAsset = texto.font;
        input.pointSize = 32f;
        input.onValueChanged.AddListener(_ => aoMudar?.Invoke());
        e.Busca = input;

        if (filtros.Length > 0)
        {
            var x0 = 16f + larguraBusca + 14f;
            var largura = (FigmaUI.Largura - x0 - 16f) / filtros.Length;
            for (var i = 0; i < filtros.Length; i++)
            {
                var (rotulo, chave) = filtros[i];
                var b = FigmaUI.Local(barra, "Filtro_" + rotulo, x0 + i * largura, 20f, largura - 6f, 86f);
                var botao = FigmaUI.BotaoWin95(b, rotulo, 28f, () =>
                {
                    e.Filtro = chave;
                    e.MarcarFiltro();
                    aoMudar?.Invoke();
                });
                botao.GetComponentInChildren<TMP_Text>().enableAutoSizing = true;
                botao.GetComponentInChildren<TMP_Text>().fontSizeMin = 16f;
                botao.GetComponentInChildren<TMP_Text>().fontSizeMax = 28f;
                e._botoes.Add((b.GetComponent<Image>(), chave));
            }
            e.MarcarFiltro();
        }

        if (temCombos)
        {
            var largura = (FigmaUI.Largura - 32f) / combos.Length;
            for (var i = 0; i < combos.Length; i++)
                e.MontarCombo(barra, 16f + i * largura, AlturaLinha - 8f, largura - 14f, combos[i].rotulo, combos[i].opcoes, aoMudar);
        }

        // Área branca da pasta (ocupa a janela) e a lista dentro dela.
        var topo = AlturaFerramentas + Margem;
        var alto = FigmaUI.Altura - topo - AlturaStatus - 2f * Margem;
        FigmaUI.Imagem(FigmaUI.Ret(raiz, "Pasta", Margem, topo, FigmaUI.Largura - 2f * Margem, alto), Win95UI.Afundado);
        e.Lista = FigmaUI.Ret(raiz, "Lista", Margem + 16f, topo + 16f, FigmaUI.Largura - 2f * Margem - 32f, alto - 32f);

        // Barra de status.
        var status = FigmaUI.Ret(raiz, "Status", Margem, FigmaUI.Altura - AlturaStatus - Margem * 0.5f, FigmaUI.Largura - 2f * Margem, AlturaStatus);
        FigmaUI.Imagem(status, Win95UI.AfundadoFino);
        e.Status = FigmaUI.Texto(status, "", 28f, FigmaUI.Peso.Normal, TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(e.Status.rectTransform);
        e.Status.rectTransform.offsetMin = new Vector2(14f, 0f);
        return e;
    }

    /// <summary>Rótulo ("Stage:") e a caixa branca com o valor e o botão de seta; tocar abre a lista de opções.</summary>
    private void MontarCombo(RectTransform barra, float x, float y, float w, string rotulo, (string texto, string chave)[] opcoes, Action aoMudar)
    {
        _combos[rotulo] = "";
        var larguraRotulo = 150f;
        var r = FigmaUI.Texto(FigmaUI.Local(barra, "Rotulo_" + rotulo, x, y, larguraRotulo, 80f), rotulo + ":", 30f, FigmaUI.Peso.Normal,
            TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(r.rectTransform);
        var caixa = FigmaUI.Local(barra, "Combo_" + rotulo, x + larguraRotulo, y + 4f, w - larguraRotulo, 72f);
        FigmaUI.Imagem(caixa, Win95UI.Afundado).raycastTarget = true;
        var valor = FigmaUI.Texto(caixa, "All", 30f, FigmaUI.Peso.Normal, TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(valor.rectTransform);
        valor.rectTransform.offsetMin = new Vector2(14f, 0f);
        valor.rectTransform.offsetMax = new Vector2(-70f, 0f);
        valor.enableAutoSizing = true;
        valor.fontSizeMin = 16f;
        valor.fontSizeMax = 30f;
        // Botão da seta, por dentro da borda à direita.
        var seta = FigmaUI.Local(caixa, "Seta", 0, 0, 58f, 72f - 4f * Win95UI.Pixel);
        seta.anchorMin = seta.anchorMax = seta.pivot = new Vector2(1f, 0.5f);
        seta.anchoredPosition = new Vector2(-2f * Win95UI.Pixel, 0f);
        var todas = new List<(string texto, string chave)> { ("All", "") };
        todas.AddRange(opcoes);
        void Abrir() => AbrirLista(caixa, todas, _combos[rotulo], escolhido =>
        {
            _combos[rotulo] = escolhido.chave;
            valor.text = escolhido.texto;
            aoMudar?.Invoke();
        });
        FigmaUI.BotaoWin95(seta, "\u25BC", 22f, Abrir);
        FigmaUI.BotaoEm(caixa, Abrir);
    }

    /// <summary>Lista suspensa logo abaixo da caixa (branca, item escolhido em azul); tocar fora fecha.</summary>
    private void AbrirLista(RectTransform caixa, List<(string texto, string chave)> opcoes, string atual, Action<(string texto, string chave)> aoEscolher)
    {
        var veu = FigmaUI.Ret(_raiz, "FechaLista", 0, 0, 1, 1);
        FigmaUI.TelaCheia(veu);
        FigmaUI.Imagem(veu, null, new Color(0, 0, 0, 0)).raycastTarget = true;
        FigmaUI.BotaoEm(veu, () => UnityEngine.Object.Destroy(veu.gameObject));
        veu.SetAsLastSibling();

        const float alturaItem = 62f;
        var lista = new GameObject("Lista", typeof(RectTransform)).GetComponent<RectTransform>();
        lista.SetParent(veu, false);
        // Posição: embaixo da caixa (mesma largura), em coordenadas do véu.
        var cantos = new Vector3[4];
        caixa.GetWorldCorners(cantos);
        var esq = veu.InverseTransformPoint(cantos[0]);
        var dir = veu.InverseTransformPoint(cantos[3]);
        lista.anchorMin = lista.anchorMax = new Vector2(0.5f, 0.5f);
        lista.pivot = new Vector2(0f, 1f);
        lista.anchoredPosition = new Vector2(esq.x, esq.y) - veu.rect.center;
        lista.sizeDelta = new Vector2(dir.x - esq.x, opcoes.Count * alturaItem + 4f * Win95UI.Pixel);
        FigmaUI.Imagem(lista, Win95UI.MolduraAfundada);
        var fundo = FigmaUI.Local(lista, "Fundo", 0, 0, 1, 1);
        FigmaUI.Esticar(fundo);
        fundo.offsetMin = new Vector2(Win95UI.Pixel, Win95UI.Pixel);
        fundo.offsetMax = new Vector2(-Win95UI.Pixel, -Win95UI.Pixel);
        FigmaUI.Imagem(fundo, Win95UI.Liso, Color.white);
        for (var i = 0; i < opcoes.Count; i++)
        {
            var op = opcoes[i];
            var item = FigmaUI.Local(fundo, "Item", Win95UI.Pixel, Win95UI.Pixel + i * alturaItem, lista.sizeDelta.x - 4f * Win95UI.Pixel, alturaItem);
            var escolhido = op.chave == atual;
            FigmaUI.Imagem(item, Win95UI.Liso, escolhido ? Win95UI.Azul : Color.white);
            var t = FigmaUI.Texto(item, op.texto, 30f, FigmaUI.Peso.Normal, TextAlignmentOptions.MidlineLeft, false);
            FigmaUI.Esticar(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(14f, 0f);
            t.color = escolhido ? Color.white : Win95UI.Texto;
            if (escolhido) t.gameObject.AddComponent<SemContraste>();
            FigmaUI.BotaoEm(item, () =>
            {
                UnityEngine.Object.Destroy(veu.gameObject);
                aoEscolher(op);
            });
        }
    }

    /// <summary>O botão do filtro escolhido fica afundado.</summary>
    private void MarcarFiltro()
    {
        foreach (var (img, chave) in _botoes)
            if (img != null) img.sprite = chave == Filtro ? Win95UI.Pressionado : Win95UI.Elevado;
    }

    /// <summary>Texto da busca em minúsculas ("" se vazio).</summary>
    public string TextoBusca => (Busca != null ? Busca.text : "").Trim().ToLowerInvariant();

    /// <summary>Grade de ícones dentro da lista (rolagem + células de 215 x 230), centralizada.</summary>
    public RectTransform Grade(float alturaCelula = 230f)
    {
        var grade = TelaStorage.Rolagem(Lista);
        var g = grade.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(215f, alturaCelula);
        g.spacing = new Vector2(10f, 10f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 4;
        g.childAlignment = TextAnchor.UpperCenter;
        return grade;
    }
}
