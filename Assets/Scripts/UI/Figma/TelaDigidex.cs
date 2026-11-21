using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Digidex: grade com todas as espécies do jogo, na ordem dos estágios. As conhecidas mostram a foto e o número;
/// as desconhecidas são uma silhueta "???". Tocar numa conhecida abre a página dela (<see cref="TelaDigidexEntrada"/>).
/// </summary>
public class TelaDigidex : TelaFigma
{
    private RectTransform _grade;
    private TMP_InputField _busca;
    private TMP_Text _contagem;

    private ExplorerWin95 _explorer;

    protected override void Construir()
    {
        if (TemaUI.Win95)
        {
            Titulo = "Digidex";
            _explorer = ExplorerWin95.Montar(Raiz, Atualizar, ("All", ""), ("Seen", "Visto"), ("Owned", "Obtido"));
            _busca = _explorer.Busca;
            _contagem = _explorer.Status;
            _grade = _explorer.Grade(214f);
            Atualizar();
            return;
        }
        MontarMolduraComTitulo("Digidex");
        _busca = TelaStorage.CampoBusca(Raiz, 219f, _ => Atualizar());
        _contagem = FigmaUI.TextoEm(Raiz, 87f, 372f, 855f, 50f, "", 34f, FigmaUI.Peso.Normal);
        FigmaUI.Divisor(Raiz, 440f);

        var area = FigmaUI.Ret(Raiz, "Lista", 71f, 465f, 884f, 1530f);
        _grade = TelaStorage.Rolagem(area);
        var g = _grade.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(215f, 214f);
        g.spacing = new Vector2(8f, 6f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 4;

        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);
        Atualizar();
    }

    private void Atualizar()
    {
        foreach (Transform c in _grade) Destroy(c.gameObject);
        var filtro = (_busca != null ? _busca.text : "").Trim().ToLowerInvariant();
        var todos = Digidex.Todos;
        _contagem.text = $"Seen {Digidex.Vistos}   ·   Obtained {Digidex.Obtidos}   ·   Total {todos.Count}";
        foreach (var ficha in todos)
        {
            var conhecido = Digidex.Conhecido(ficha);
            var numero = $"#{Digidex.Numero(ficha):000}";
            // A busca só acha quem já é conhecido (o nome dos outros é segredo).
            if (filtro.Length > 0 && (!conhecido || !ficha.Name.ToLowerInvariant().Contains(filtro))) continue;
            if (_explorer != null && _explorer.Filtro == "Visto" && !conhecido) continue;
            if (_explorer != null && _explorer.Filtro == "Obtido" && Digidex.EstadoDe(ficha) != Digidex.Estado.Obtido) continue;
            if (conhecido)
            {
                var f = ficha;
                TelaStorage.Celula(_grade, ficha, ficha.name, numero, Digidex.EstadoDe(ficha) == Digidex.Estado.Obtido,
                    () => TelaDigidexEntrada.Abrir(f));
            }
            else CelulaDesconhecida(_grade, numero);
        }
    }

    /// <summary>Célula escura com "???" e o número (sem gastar uma foto 3D com quem ainda não foi visto).</summary>
    public static RectTransform CelulaDesconhecida(RectTransform pai, string numero)
    {
        var rt = (RectTransform)new GameObject("Desconhecido", typeof(RectTransform)).transform;
        rt.SetParent(pai, false);
        FigmaUI.Imagem(FigmaUI.Local(rt, "Fundo", 4f, 4f, 207f, 207f), null, new Color(0.08f, 0.16f, 0.26f, 0.9f));
        var moldura = FigmaUI.S("tile_moldura_branco") ?? FigmaUI.S("tile_moldura");
        FigmaUI.Imagem(FigmaUI.Local(rt, "Moldura", 0, 0, 214.5f, 214f), moldura, new Color(1, 1, 1, 0.35f));
        FigmaUI.TextoLocal(rt, 0f, 40f, 214f, 100f, "???", 64f, FigmaUI.Peso.Negrito).color = new Color(1, 1, 1, 0.55f);
        FigmaUI.TextoLocal(rt, 0f, 150f, 205f, 50f, numero, 32f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Right).color = new Color(1, 1, 1, 0.55f);
        return rt;
    }

    /// <summary>
    /// Célula escura com a sombra (silhueta preta) do Digimon ainda desconhecido, "?" e o número: dá uma pista da forma
    /// sem revelar quem é. Usada no caminho de digivolução.
    /// </summary>
    public static RectTransform CelulaSombra(RectTransform pai, DigimonBase ficha, string numero)
    {
        var rt = (RectTransform)new GameObject("Sombra", typeof(RectTransform)).transform;
        rt.SetParent(pai, false);
        FigmaUI.Imagem(FigmaUI.Local(rt, "Fundo", 4f, 4f, 207f, 207f), null, new Color(0.62f, 0.7f, 0.8f, 0.95f));
        var sombra = new Color(0.02f, 0.03f, 0.06f, 1f);
        if (SpritesDigimon.Tem(ficha))
        {
            var sprite = FigmaUI.Imagem(FigmaUI.Local(rt, "Silhueta", 35f, 30f, 144f, 144f), null, sombra);
            SpritesDigimon.Mostrar(sprite, ficha);
        }
        else
        {
            var foto = FigmaUI.Local(rt, "Silhueta", 4f, 4f, 207f, 207f);
            var img = foto.gameObject.AddComponent<RawImage>();
            img.texture = RetratoDigimon.Obter(ficha, 256);
            img.raycastTarget = false;
            img.color = img.texture != null ? sombra : Color.clear;
        }
        var moldura = FigmaUI.S("tile_moldura_branco") ?? FigmaUI.S("tile_moldura");
        FigmaUI.Imagem(FigmaUI.Local(rt, "Moldura", 0, 0, 214.5f, 214f), moldura, new Color(1, 1, 1, 0.5f));
        FigmaUI.TextoLocal(rt, 12f, 6f, 60f, 60f, "?", 48f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left).color = new Color(1, 1, 1, 0.9f);
        FigmaUI.TextoLocal(rt, 0f, 150f, 205f, 50f, numero, 32f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Right).color = new Color(1, 1, 1, 0.9f);
        return rt;
    }
}

/// <summary>
/// Página de uma espécie na Digidex: foto 3D, estágio, elemento e tipo, de quem ela vem e para quem ela vai,
/// com o requisito de cada digivolução (as mesmas regras do jogo). Os vizinhos ainda desconhecidos aparecem como "???".
/// </summary>
public class TelaDigidexEntrada : TelaFigma
{
    private DigimonBase _ficha;
    private RetratoVivo _retrato;

    public static TelaDigidexEntrada Abrir(DigimonBase ficha)
    {
        var tela = Abrir<TelaDigidexEntrada>();
        tela._ficha = ficha;
        tela.Preencher();
        return tela;
    }

    protected override void Construir() => MontarMolduraComTitulo("Digidex");

    private void Preencher()
    {
        var f = _ficha;
        var estado = Digidex.EstadoDe(f);
        FigmaUI.TextoEm(Raiz, 87f, 210f, 855f, 70f, $"#{Digidex.Numero(f):000}  {f.Name.Trim()}", 56f, FigmaUI.Peso.Negrito);
        FigmaUI.TextoEm(Raiz, 87f, 285f, 855f, 50f, $"{Digidex.NomeEstagio(f.Stage)}  ·  {f.Atribute}  ·  {f.Type}", 36f, FigmaUI.Peso.Normal)
            .color = new Color(1, 1, 1, 0.85f);

        // Foto 3D girando na cor do elemento.
        const float lado = 520f;
        var x = (FigmaUI.Largura - lado) / 2f;
        FigmaUI.Imagem(FigmaUI.Ret(Raiz, "FundoFoto", x, 350f, lado, lado), FigmaUI.Arredondado(), TelaStorage.CorClaraDoElemento(f)).type = Image.Type.Sliced;
        FigmaUI.Cantos(Raiz, x - 14f, 336f, lado + 28f, lado + 28f, 60f);
        _retrato = RetratoVivo.Criar(f, 512, true);
        var foto = FigmaUI.Ret(Raiz, "Foto", x, 350f, lado, lado).gameObject.AddComponent<RawImage>();
        foto.texture = _retrato.Textura;
        foto.raycastTarget = false;
        var selo = FigmaUI.TextoEm(Raiz, x, 350f + lado - 60f, lado - 20f, 50f, estado == Digidex.Estado.Obtido ? "OBTAINED" : "SEEN", 30f,
            FigmaUI.Peso.Negrito, TextAlignmentOptions.Right);
        selo.color = estado == Digidex.Estado.Obtido ? EstiloUI.Atual.Destaque : Color.white;

        FigmaUI.TextoEm(Raiz, 87f, 895f, 855f, 50f, Digivolucao.TextoTempoDoEstagio(f), 34f, FigmaUI.Peso.Normal).color = new Color(1, 1, 1, 0.85f);

        // Rolagem com "Digivolves from" (fileira) e "Digivolves to" (lista com requisitos).
        var area = FigmaUI.Ret(Raiz, "Arvore", 71f, 960f, 884f, 1060f);
        var lista = TelaStorage.Rolagem(area);
        var v = lista.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 12f;
        v.childControlHeight = false;
        v.childControlWidth = false;
        v.childForceExpandHeight = false;

        var origens = Digivolucao.OrigensDe(f);
        Titulo(lista, "Digivolves from");
        if (origens.Count == 0) Linha(lista, f.Stage == DigimonStage.Fresh ? "Hatches from a Digitama." : "No known origin.", 70f);
        else
        {
            var fileira = Bloco(lista, "Origens", 230f);
            var h = fileira.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8f;
            h.childControlWidth = h.childControlHeight = false;
            h.childForceExpandWidth = false;
            foreach (var o in origens.Take(4)) Vizinho(fileira, o);
            if (origens.Count > 4) Linha(lista, $"+{origens.Count - 4} more", 50f);
        }

        var caminhos = Digivolucao.CaminhosDe(f);
        Titulo(lista, "Digivolves to");
        if (caminhos.Count == 0) Linha(lista, "This is a final form.", 70f);
        foreach (var c in caminhos)
        {
            var bloco = Bloco(lista, "Caminho", 230f);
            var cel = Vizinho(bloco, c.Destino);
            cel.anchorMin = cel.anchorMax = new Vector2(0f, 1f);
            cel.pivot = new Vector2(0f, 1f);
            cel.anchoredPosition = Vector2.zero;
            var conhecido = Digidex.Conhecido(c.Destino);
            var nome = conhecido ? c.Destino.Name.Trim() : "???";
            if (c.Principal) nome += "  (main line)";
            var tn = FigmaUI.TextoLocal(bloco, 235f, 10f, 640f, 56f, nome, 40f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left);
            if (c.Ruim) tn.color = new Color(1f, 0.6f, 0.6f);
            var tr = FigmaUI.TextoLocal(bloco, 235f, 70f, 640f, 140f, c.Requisito, 32f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft);
            tr.textWrappingMode = TextWrappingModes.Normal;
            tr.enableAutoSizing = true;
            tr.fontSizeMin = 22f;
            tr.fontSizeMax = 32f;
        }

        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, () => Abrir<TelaDigidex>());
    }

    /// <summary>Célula de um vizinho na árvore: conhecido abre a página dele; desconhecido é a sombra dele.</summary>
    private static RectTransform Vizinho(RectTransform pai, DigimonBase f)
    {
        var numero = $"#{Digidex.Numero(f):000}";
        RectTransform cel;
        if (Digidex.Conhecido(f))
            cel = TelaStorage.Celula(pai, f, f.name, numero, Digidex.EstadoDe(f) == Digidex.Estado.Obtido, () => Abrir(f));
        else
            cel = TelaDigidex.CelulaSombra(pai, f, numero); // a sombra dá uma pista da forma, sem dizer quem é
        cel.sizeDelta = new Vector2(215f, 214f);
        return cel;
    }

    private static RectTransform Bloco(RectTransform pai, string nome, float altura)
    {
        var rt = (RectTransform)new GameObject(nome, typeof(RectTransform)).transform;
        rt.SetParent(pai, false);
        rt.sizeDelta = new Vector2(884f, altura);
        return rt;
    }

    private static void Titulo(RectTransform pai, string texto)
    {
        var b = Bloco(pai, "Titulo", 70f);
        FigmaUI.TextoLocal(b, 0f, 10f, 884f, 60f, texto, 42f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left).color = EstiloUI.Atual.Destaque;
    }

    private static void Linha(RectTransform pai, string texto, float altura)
    {
        var b = Bloco(pai, "Linha", altura);
        FigmaUI.TextoLocal(b, 0f, 0f, 884f, altura, texto, 34f, FigmaUI.Peso.Normal, TextAlignmentOptions.Left);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (_retrato != null) Destroy(_retrato.gameObject);
    }
}
