using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tela "Storage" (Figma: 202508): coleção de Digimons em grade de 4 colunas, com busca.
/// Tocar num Digimon abre a página dele (TelaDigimon), onde dá para escolher como parceiro.
/// </summary>
public class TelaStorage : TelaFigma
{
    private RectTransform _grade;
    private TMP_InputField _busca;

    private ExplorerWin95 _explorer;

    protected override void Construir()
    {
        if (TemaUI.Win95)
        {
            // Pasta do Explorer: busca e filtros por tipo na barra de ferramentas, a lista ocupando a janela.
            Titulo = $"Storage ({PerfilJogador.Atual.colecao.Count}/{PerfilJogador.Atual.LimiteStorage})";
            // Segunda linha: fase (Stage) e elemento.
            var fases = System.Enum.GetValues(typeof(DigimonStage)).Cast<DigimonStage>()
                .Select(s => (NomeLegivel(s.ToString()), s.ToString())).ToArray();
            var elementos = System.Enum.GetValues(typeof(DigimonAttribute)).Cast<DigimonAttribute>()
                .Select(a => (a.ToString(), a.ToString())).ToArray();
            _explorer = ExplorerWin95.Montar(Raiz, Atualizar,
                new[] { ("All", ""), ("Vaccine", "Vaccine"), ("Data", "Data"), ("Virus", "Virus") },
                new[] { ("Stage", fases), ("Element", elementos) });
            _busca = _explorer.Busca;
            _grade = _explorer.Grade(226f + AlturaBarraHp);
            Atualizar();
            return;
        }
        MontarMolduraComTitulo($"Storage  {PerfilJogador.Atual.colecao.Count}/{PerfilJogador.Atual.LimiteStorage}");
        _busca = CampoBusca(Raiz, 219f, _ => Atualizar());
        FigmaUI.Divisor(Raiz, 429f);

        // Tema Windows 95: a lista é uma pasta do Explorer (campo branco afundado) com os Digimon como ícones.
        if (TemaUI.Win95) FigmaUI.Imagem(FigmaUI.Ret(Raiz, "Pasta", 56f, 450f, 914f, 1530f), Win95UI.Afundado);
        // Grade: 4 colunas de 215 x 214 (+ a barra de HP embaixo), espaço de 8, começando em x = 71, y = 465.
        var area = FigmaUI.Ret(Raiz, "Lista", 71f, 465f, 884f, 1500f);
        _grade = Rolagem(area);
        var g = _grade.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(215f, 214f + AlturaBarraHp);
        g.spacing = new Vector2(8f, 10f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 4;

        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);
        Atualizar();
    }

    protected override void AoMudarPerfil() => Atualizar();

    /// <summary>"InTraining" → "In-Training", "SuperUltimate" → "Super Ultimate".</summary>
    private static string NomeLegivel(string s) =>
        s == "InTraining" ? "In-Training" : System.Text.RegularExpressions.Regex.Replace(s, "(?<=[a-z])(?=[A-Z])", " ");

    private void Atualizar()
    {
        foreach (Transform c in _grade) Destroy(c.gameObject);
        var p = PerfilJogador.Atual;
        var filtro = (_busca != null ? _busca.text : "").Trim().ToLowerInvariant();
        var lista = p.colecao
            .Where(d => string.IsNullOrEmpty(filtro) || (d.Ficha != null ? d.Ficha.Name : d.especie).ToLowerInvariant().Contains(filtro))
            .Where(d => _explorer == null || _explorer.Filtro == "" || (d.Ficha != null && d.Ficha.Type.ToString() == _explorer.Filtro))
            .Where(d => _explorer == null || _explorer.Combo("Stage") == "" || (d.Ficha != null && d.Ficha.Stage.ToString() == _explorer.Combo("Stage")))
            .Where(d => _explorer == null || _explorer.Combo("Element") == "" || (d.Ficha != null && d.Ficha.Atribute.ToString() == _explorer.Combo("Element")))
            .OrderByDescending(d => d.id == p.parceiroId).ThenByDescending(d => CrescimentoDigimon.DP(d));
        if (_explorer != null) _explorer.Status.text = $"{lista.Count()} object(s)";
        foreach (var d in lista)
        {
            var alvo = d;
            CuidadoDigimon.Atualizar(d); // HP volta com o tempo
            if (TemaUI.Win95)
            {
                IconeDePasta(_grade, d.Ficha, d.Ficha != null ? d.Ficha.Name.Trim() : d.especie, d.id == p.parceiroId, () => TelaDigimon.Abrir(alvo));
                continue;
            }
            Celula(_grade, d.Ficha, d.especie, d.Ficha != null ? CrescimentoDigimon.DP(d).ToString() : "", d.id == p.parceiroId, () => TelaDigimon.Abrir(alvo), vida: d.vida);
        }
    }

    /// <summary>
    /// Tema Windows 95: um ícone de pasta do Explorer — a sprite do Digimon e o nome embaixo (o parceiro fica
    /// "selecionado": nome em branco no fundo azul).
    /// </summary>
    public static RectTransform IconeDePasta(RectTransform grade, DigimonBase ficha, string nome, bool selecionado, System.Action aoTocar)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(grade, false);
        const float lado = 132f;
        if (SpritesDigimon.Tem(ficha))
        {
            var sprite = FigmaUI.Imagem(FigmaUI.Local(rt, "Sprite", (215f - lado) / 2f, 12f, lado, lado), null);
            SpritesDigimon.Mostrar(sprite, ficha);
        }
        else
        {
            var foto = FigmaUI.Local(rt, "Foto", (215f - lado) / 2f, 12f, lado, lado);
            var img = foto.gameObject.AddComponent<RawImage>();
            img.texture = RetratoDigimon.Obter(ficha, 256);
            img.raycastTarget = false;
            img.color = img.texture == null ? Color.clear : Color.white;
        }
        if (selecionado)
        {
            // Nome do parceiro "selecionado": faixa azul atrás do nome, texto branco (como no Explorer).
            var medida = FigmaUI.Texto(rt, nome, 34f, FigmaUI.Peso.Normal, TextAlignmentOptions.Top, false);
            var largura = Mathf.Min(207f, medida.GetPreferredValues(nome).x + 12f);
            Object.Destroy(medida.gameObject);
            FigmaUI.Imagem(FigmaUI.Local(rt, "Selecao", (215f - largura) / 2f, lado + 16f, largura, 42f), Win95UI.Liso, Win95UI.Azul);
        }
        var texto = FigmaUI.Texto(rt, nome, 34f, FigmaUI.Peso.Normal, TextAlignmentOptions.Top, false);
        texto.color = selecionado ? Color.white : Win95UI.Texto;
        if (selecionado) texto.gameObject.AddComponent<SemContraste>();
        texto.textWrappingMode = TextWrappingModes.Normal;
        texto.overflowMode = TextOverflowModes.Ellipsis;
        var tr = texto.rectTransform;
        tr.anchorMin = tr.anchorMax = new Vector2(0f, 1f);
        tr.pivot = new Vector2(0f, 1f);
        tr.anchoredPosition = new Vector2(4f, -(lado + 18f));
        tr.sizeDelta = new Vector2(207f, 80f);
        FigmaUI.BotaoEm(rt, aoTocar);
        return rt;
    }

    /// <summary>
    /// Uma célula de grade no desenho do Figma: fundo na cor do elemento, foto, moldura, selo (nível ou %),
    /// canto do tipo (Va/Da/Vi/Fr) e ícone do elemento. Usada no Storage e na lista do Scan.
    /// </summary>
    /// <summary>Altura da barra de HP colada embaixo da moldura (Storage).</summary>
    public const float AlturaBarraHp = 16f;

    /// <param name="vida">HP atual (0 a 1): mostra a barra de HP embaixo da moldura. Null = sem barra (lista do Scan).</param>
    public static RectTransform Celula(RectTransform grade, DigimonBase ficha, string nome, string selo, bool destaque,
        System.Action aoTocar, float alfaFoto = 1f, float? vida = null)
    {
        var go = new GameObject(nome, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(grade, false);

        var fundo = FigmaUI.Local(rt, "Fundo", 4f, 4f, 207f, 207f);
        FigmaUI.Imagem(fundo, null, CorClaraDoElemento(ficha)); // cor do elemento bem clarinha
        if (SpritesDigimon.Tem(ficha))
        {
            // Sprite pixel art animada, em pé no meio da célula (16 px x 9 = 144).
            var sprite = FigmaUI.Imagem(FigmaUI.Local(rt, "Sprite", 35f, 38f, 144f, 144f), null, new Color(1, 1, 1, alfaFoto));
            SpritesDigimon.Mostrar(sprite, ficha);
        }
        else
        {
            var foto = FigmaUI.Local(rt, "Foto", 4f, 4f, 207f, 207f);
            var img = foto.gameObject.AddComponent<RawImage>();
            img.texture = RetratoDigimon.Obter(ficha, 256);
            img.raycastTarget = false;
            img.color = new Color(1, 1, 1, img.texture == null ? 0f : alfaFoto);
        }

        // Tarja do nível na cor do ícone de tipo (a cor forte do elemento).
        var corTarja = CorForteDoElemento(ficha);
        FigmaUI.Imagem(FigmaUI.Local(rt, "SeloNivel", 99f, 168f, 115f, 46f), FigmaUI.S("tile_lv_fundo_branco") ?? FigmaUI.S("tile_lv_fundo"), corTarja);
        // Moldura na cor do elemento (o parceiro, ou o scan completo, continua com a moldura amarela de destaque).
        var molduraBranca = FigmaUI.S("tile_moldura_branco");
        var moldura = FigmaUI.Imagem(FigmaUI.Local(rt, "Moldura", 0, 0, 214.5f, 214f), molduraBranca != null ? molduraBranca : FigmaUI.S("tile_moldura"));
        if (destaque) moldura.color = EstiloUI.Atual.Destaque;
        else if (molduraBranca != null) moldura.color = corTarja;
        var texto = FigmaUI.Texto(rt, selo, 36f, FigmaUI.Peso.Negrito, TextAlignmentOptions.BottomRight);
        // Tarja clara (Light, Wind, Electric...): número escuro para dar para ler.
        if (corTarja.r * 0.3f + corTarja.g * 0.59f + corTarja.b * 0.11f > 0.7f) texto.color = new Color(0.12f, 0.14f, 0.22f);
        var nr = texto.rectTransform;
        nr.anchorMin = nr.anchorMax = new Vector2(0, 1);
        nr.pivot = new Vector2(1, 0);
        nr.anchoredPosition = new Vector2(209f, -213f);
        nr.sizeDelta = new Vector2(110f, 44f);
        // Tipo (Vírus = caveira, Data = cubo, Vacina = estrela, Free = traço) na cor do elemento, no canto de cima à esquerda,
        // sobre uma plaquinha escura para não sumir no fundo da célula (que também é da cor do elemento).
        // Quadradinho arredondado na cor do elemento, com o tipo em branco no centro.
        var tipo = IconeTipoBranco(ficha);
        if (tipo != null)
        {
            var corQuadro = corTarja;
            if (corQuadro.r * 0.3f + corQuadro.g * 0.59f + corQuadro.b * 0.11f > 0.8f) corQuadro *= 0.72f; // Light/Wind: escurece um pouco para o branco aparecer
            corQuadro.a = 1f;
            FigmaUI.Imagem(FigmaUI.Local(rt, "QuadroTipo", 10f, 10f, 54f, 54f), FigmaUI.Arredondado(), corQuadro).type = Image.Type.Sliced;
            FigmaUI.Imagem(FigmaUI.Local(rt, "Tipo", 16f, 16f, 42f, 42f), tipo).preserveAspect = true;
        }
        else
        {
            FigmaUI.Imagem(FigmaUI.Local(rt, "CantoTipo", 4f, 4.5f, 58f, 58f), FigmaUI.S("tile_tipo_canto"), CorDoTipo(ficha));
            var letra = FigmaUI.Texto(FigmaUI.Local(rt, "Tipo", 4f, 4.5f, 58f, 58f), ficha != null ? LetraDoTipo(ficha.Type) : "?", 30f,
                FigmaUI.Peso.Negrito, TextAlignmentOptions.Center, false);
            FigmaUI.Esticar(letra.rectTransform);
        }

        // Barra de HP colada embaixo da moldura (verde > amarelo > vermelho).
        if (vida.HasValue)
        {
            var v = Mathf.Clamp01(vida.Value);
            // Grudada na moldura, como uma peça só: o traço de cima é o mesmo da borda de baixo da moldura (y 208 a 214),
            // com a mesma grossura (6) e cor; fundo escuro e a parte cheia por dentro.
            const float traco = 6f, topo = 214f - traco, alturaBarra = 22f, larguraDentro = 214.5f - 2f * traco;
            FigmaUI.Imagem(FigmaUI.Local(rt, "HpTraco", 0f, topo, 214.5f, alturaBarra), null, moldura.color);
            FigmaUI.Imagem(FigmaUI.Local(rt, "HpFundo", traco, topo + traco, larguraDentro, alturaBarra - 2f * traco), null, new Color(0.1f, 0.12f, 0.18f, 1f));
            if (v > 0.001f)
            {
                var cor = v > 0.5f ? new Color(0.3f, 0.85f, 0.35f) : v > 0.25f ? new Color(1f, 0.8f, 0.2f) : new Color(0.95f, 0.3f, 0.25f);
                FigmaUI.Imagem(FigmaUI.Local(rt, "Hp", traco, topo + traco, Mathf.Max(2f, larguraDentro * v), alturaBarra - 2f * traco), null, cor);
            }
        }

        FigmaUI.BotaoEm(rt, aoTocar);
        return rt;
    }

    /// <summary>Ícone redondo do elemento (Resources/UI/Elementos). Null se não houver.</summary>
    public static Sprite IconeElemento(DigimonBase f) => f != null ? IconeElemento(f.Atribute) : null;

    public static Sprite IconeElemento(DigimonAttribute a) =>
        Resources.Load<Sprite>("UI/Elementos/" + (a == DigimonAttribute.Null ? "Neutral" : a == DigimonAttribute.Steel ? "Metal" : a.ToString())); // Neutral = Null, Metal = Steel

    /// <summary>
    /// Símbolo do tipo (Vírus = caveira, Data = cubo, Vacina = estrela, Free = traço) na cor do elemento
    /// (Resources/UI/Tipos/Elemento_Tipo). Null se não houver.
    /// </summary>
    public static Sprite IconeTipo(DigimonBase f) => f != null ? IconeTipo(f.Atribute, f.Type) : null;

    public static Sprite IconeTipo(DigimonAttribute a, DigimonType t) =>
        Resources.Load<Sprite>($"UI/Tipos/{(a == DigimonAttribute.Null ? "Neutral" : a == DigimonAttribute.Steel ? "Metal" : a.ToString())}_{t}"); // ícones: Neutral = Null, Metal = Steel

    /// <summary>Símbolo do tipo em branco (o do elemento Light, que é branco), para ir dentro do quadradinho colorido.</summary>
    public static Sprite IconeTipoBranco(DigimonBase f) => f != null ? IconeTipo(DigimonAttribute.Light, f.Type) : null;

    /// <summary>Cor forte do elemento, a mesma dos ícones de tipo (Resources/UI/Tipos).</summary>
    public static Color CorForteDoElemento(DigimonBase f)
    {
        if (f == null) return new Color(0.66f, 0.68f, 0.72f);
        switch (f.Atribute)
        {
            case DigimonAttribute.Fire: return Hex(0xF46800);
            case DigimonAttribute.Water: return Hex(0x3AA3F3);
            case DigimonAttribute.Plant: return Hex(0x44D035);
            case DigimonAttribute.Electric: return Hex(0xFFE700);
            case DigimonAttribute.Earth: return Hex(0x9C6D1E);
            case DigimonAttribute.Wind: return Hex(0xB5FEEB);
            case DigimonAttribute.Light: return Hex(0xFFFEEA);
            case DigimonAttribute.Dark: return Hex(0xC26EEB);
            case DigimonAttribute.Steel: return Hex(0x8C98A6);
            default: return Hex(0xA9AEB8);
        }
    }

    /// <summary>Cor do elemento bem clarinha (fundo das células do Storage e do Scan).</summary>
    public static Color CorClaraDoElemento(DigimonBase f)
    {
        var c = CorForteDoElemento(f);
        // Light/Wind já são quase brancos: um pouco mais de cor para não sumir no branco.
        return Color.Lerp(Color.white, c, c.r + c.g + c.b > 2.6f ? 0.45f : 0.28f);
    }

    private static Color Hex(int rgb) => new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f);

    public static Color CorDoAtributo(DigimonBase f)
    {
        if (f == null) return new Color(0.4f, 0.5f, 0.6f);
        switch (f.Atribute)
        {
            case DigimonAttribute.Fire: return new Color(0.93f, 0.62f, 0.38f);
            case DigimonAttribute.Water: return new Color(0.42f, 0.72f, 0.95f);
            case DigimonAttribute.Plant: return new Color(0.5f, 0.82f, 0.46f);
            case DigimonAttribute.Wind: return new Color(0.66f, 0.9f, 0.88f);
            case DigimonAttribute.Dark: return new Color(0.55f, 0.45f, 0.7f);
            case DigimonAttribute.Steel: return new Color(0.7f, 0.74f, 0.8f);
            case DigimonAttribute.Light: return new Color(0.98f, 0.92f, 0.6f);
            default: return new Color(0.83f, 0.74f, 0.55f);
        }
    }

    private static Color CorDoTipo(DigimonBase f)
    {
        if (f == null) return Color.white;
        switch (f.Type)
        {
            case DigimonType.Vaccine: return new Color(0.35f, 0.75f, 1f);
            case DigimonType.Data: return new Color(0.45f, 0.85f, 0.45f);
            case DigimonType.Virus: return Color.white; // vermelho original do Figma
            default: return new Color(0.75f, 0.75f, 0.75f);
        }
    }

    private static string LetraDoTipo(DigimonType t) =>
        t == DigimonType.Vaccine ? "Va" : t == DigimonType.Data ? "Da" : t == DigimonType.Virus ? "Vi" : "Fr";

    // ------------------------------------------------------------ Peças compartilhadas com a Bag

    /// <summary>Campo "Buscar" do Figma (fundo #00608B, borda branca de 5, cantos de 10).</summary>
    public static TMP_InputField CampoBusca(RectTransform raiz, float y, System.Action<string> aoMudar)
    {
        var rt = FigmaUI.Ret(raiz, "Buscar", 41f, y, 947f, 80f);
        var img = FigmaUI.Imagem(rt, FigmaUI.Arredondado(), Color.white);
        img.type = Image.Type.Sliced;
        var dentro = FigmaUI.Local(rt, "Dentro", 5f, 5f, 937f, 70f);
        var di = FigmaUI.Imagem(dentro, FigmaUI.Arredondado(), FigmaUI.AzulBarraFundo);
        di.type = Image.Type.Sliced;
        di.raycastTarget = true;

        var area = FigmaUI.Local(dentro, "Texto", 20f, 0, 897f, 70f);
        area.gameObject.AddComponent<RectMask2D>();
        var dica = FigmaUI.Texto(area, "Search", 35f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center, false);
        dica.color = new Color(1, 1, 1, 0.75f);
        FigmaUI.Esticar(dica.rectTransform);
        var texto = FigmaUI.Texto(area, "", 35f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center, false);
        FigmaUI.Esticar(texto.rectTransform);

        var campo = dentro.gameObject.AddComponent<TMP_InputField>();
        campo.textViewport = area;
        campo.textComponent = texto;
        campo.placeholder = dica;
        campo.fontAsset = texto.font;
        campo.pointSize = 35f;
        campo.onValueChanged.AddListener(v => aoMudar?.Invoke(v));
        return campo;
    }

    /// <summary>Área com rolagem vertical; retorna o conteúdo onde os itens vão.</summary>
    public static RectTransform Rolagem(RectTransform area)
    {
        area.gameObject.AddComponent<RectMask2D>();
        var fundo = area.gameObject.AddComponent<Image>();
        fundo.color = new Color(0, 0, 0, 0);
        var conteudo = FigmaUI.Local(area, "Conteudo", 0, 0, area.sizeDelta.x, 0);
        conteudo.anchorMin = new Vector2(0, 1);
        conteudo.anchorMax = new Vector2(1, 1);
        conteudo.sizeDelta = new Vector2(0, 0);
        conteudo.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = area.gameObject.AddComponent<ScrollRect>();
        sr.content = conteudo;
        sr.horizontal = false;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 40f;
        return conteudo;
    }
}
