using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tela "Bag" (Figma: 2456): itens do jogador com quantidade e descrição, com busca.
/// Tocar num item usa ele no parceiro.
/// </summary>
public class TelaBag : TelaFigma
{
    private RectTransform _lista;
    private TMP_InputField _busca;

    private ExplorerWin95 _explorer;

    protected override void Construir()
    {
        if (TemaUI.Win95)
        {
            Titulo = "Items";
            _explorer = ExplorerWin95.Montar(Raiz, Atualizar, ("All", ""), ("Heal", "Cura"), ("Food", "Comida"), ("Battle", "Batalha"), ("Skills", "Skill"), ("Care", "Cuidado"), ("Key", "Especial"));
            _busca = _explorer.Busca;
            _lista = TelaStorage.Rolagem(_explorer.Lista);
            var lv = _lista.gameObject.AddComponent<VerticalLayoutGroup>();
            lv.spacing = 30f;
            lv.childControlHeight = false;
            lv.childControlWidth = false;
            lv.childForceExpandHeight = false;
            lv.childForceExpandWidth = false;
            Atualizar();
            return;
        }
        MontarMolduraComTitulo("Items");
        _busca = TelaStorage.CampoBusca(Raiz, 219f, _ => Atualizar());
        FigmaUI.Divisor(Raiz, 429f);

        var area = FigmaUI.Ret(Raiz, "Lista", 71f, 465f, 884f, 1500f);
        _lista = TelaStorage.Rolagem(area);
        var v = _lista.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 40f;
        v.childControlHeight = false;
        v.childControlWidth = false;
        v.childForceExpandHeight = false;
        v.childForceExpandWidth = false;

        // Back e Shop lado a lado.
        FigmaUI.BotaoBack(Raiz, FigmaUI.Largura / 2f - 395f - 20f, 2061.5f, Fechar);
        FigmaUI.BotaoBack(Raiz, FigmaUI.Largura / 2f + 20f, 2061.5f, () => Abrir<TelaLoja>(), "Shop");
        Atualizar();
    }

    protected override void AoMudarPerfil() => Atualizar();

    private void Atualizar()
    {
        foreach (Transform c in _lista) Destroy(c.gameObject);
        var p = PerfilJogador.Atual;
        var filtro = (_busca != null ? _busca.text : "").Trim().ToLowerInvariant();
        // Agrupados por tipo (comida, batalha, chips, cuidado), na ordem do catálogo.
        var itens = p.itens.Where(i => i.quantidade > 0).Select(i => (salvo: i, def: Itens.Buscar(i.id)))
            .Where(x => x.def != null && (string.IsNullOrEmpty(filtro) || x.def.Nome.ToLowerInvariant().Contains(filtro)))
            .Where(x => _explorer == null || _explorer.Filtro == "" || x.def.Categoria.ToString() == _explorer.Filtro
                || (_explorer.Filtro == "Cuidado" && x.def.Categoria == CategoriaItem.Chip))
            .OrderBy(x => (int)x.def.Categoria).ThenBy(x => Itens.Todos.ToList().IndexOf(x.def));
        var algum = false;
        var n = 0;
        foreach (var (salvo, def) in itens) { Linha(def, salvo.quantidade); algum = true; n++; }
        if (_explorer != null) _explorer.Status.text = $"{n} object(s)";
        if (!algum)
        {
            var vazio = new GameObject("Vazio", typeof(RectTransform));
            ((RectTransform)vazio.transform).SetParent(_lista, false);
            ((RectTransform)vazio.transform).sizeDelta = new Vector2(884f, 120f);
            var t = FigmaUI.Texto(vazio.transform, "Your Bag is empty. Win battles to earn items.", 36f, FigmaUI.Peso.Normal, TextAlignmentOptions.Left);
            FigmaUI.Esticar(t.rectTransform);
        }
    }

    /// <summary>
    /// Ícone do item (pixel art do Digimon World 1) dentro de <paramref name="janela"/>, com uma folguinha nas bordas.
    /// (O nome ficou da época em que os ícones do Figma precisavam ser recortados.)
    /// </summary>
    public static void IconeRecortado(RectTransform janela, string itemId)
    {
        var w = janela.sizeDelta.x;
        var h = janela.sizeDelta.y;
        // Fundo arredondado na cor do tipo de item (cura, comida, batalha, treino, cuidado).
        var def = Itens.Buscar(itemId);
        var fundo = FigmaUI.Imagem(FigmaUI.Local(janela, "FundoItem", 0.08f * w, 0.08f * h, 0.84f * w, 0.84f * h), FigmaUI.Arredondado(),
            CorDaCategoria(def != null ? def.Categoria : CategoriaItem.Cuidado));
        fundo.type = Image.Type.Sliced;
        // Ícone menor e centralizado, com folga em volta.
        var icone = FigmaUI.Local(janela, "Imagem", 0.22f * w, 0.22f * h, 0.56f * w, 0.56f * h);
        var img = FigmaUI.Imagem(icone, Itens.Icone(itemId));
        if (img != null) img.preserveAspect = true;
    }

    /// <summary>Cor do fundo do ícone pelo tipo de item.</summary>
    public static Color CorDaCategoria(CategoriaItem c)
    {
        switch (c)
        {
            case CategoriaItem.Cura: return new Color(0.93f, 0.42f, 0.48f);    // vermelho-rosado
            case CategoriaItem.Comida: return new Color(0.98f, 0.7f, 0.3f);    // laranja
            case CategoriaItem.Batalha: return new Color(0.36f, 0.6f, 0.95f);  // azul
            case CategoriaItem.Chip: return new Color(0.65f, 0.45f, 0.92f);    // roxo (treino)
            case CategoriaItem.Skill: return new Color(0.95f, 0.78f, 0.25f);   // dourado (ensina técnica)
            case CategoriaItem.Especial: return new Color(0.35f, 0.35f, 0.45f); // grafite (item de missão)
            default: return new Color(0.32f, 0.78f, 0.62f);                    // verde-água (cuidado)
        }
    }

    /// <summary>Uma linha da Bag, no desenho do Figma: ícone com cantos, quantidade, nome e descrição.</summary>
    private void Linha(DefinicaoItem def, int quantidade)
    {
        var go = new GameObject(def.Id, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(_lista, false);
        rt.sizeDelta = new Vector2(884f, 220f);

        // Ícone (188 x 188 em 11, 11) recortado como no Figma, com fundo cinza claro.
        IconeRecortado(FigmaUI.Local(rt, "Icone", 11f, 16f, 188f, 188f), def.Id);
        if (TemaUI.Win95) FigmaUI.Imagem(FigmaUI.Local(rt, "Moldura", 5f, 10f, 200f, 200f), Win95UI.MolduraAfundada); // inside_04

        // Cantos de mira (62 x 56) nos quatro cantos do ícone, como no Figma.
        var a = FigmaUI.S("item_canto_a");
        var b = FigmaUI.S("item_canto_b");
        Canto(rt, a, 0f, 5f, 180f, false);           // cima-esquerda
        Canto(rt, a, 0f, 5f + 154f, 180f, true);     // baixo-esquerda
        Canto(rt, b, 145.5f, 5f, 0f, true);          // cima-direita
        Canto(rt, b, 145.5f, 5f + 154f, 0f, false);  // baixo-direita

        var qtd = FigmaUI.Texto(rt, $"{quantidade}x", 48f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left, false);
        Reposicionar(qtd.rectTransform, 205f, 65f, 143f, 90f);

        var nome = FigmaUI.Texto(rt, def.Nome, 40f, FigmaUI.Peso.Negrito, TextAlignmentOptions.TopLeft, false);
        Reposicionar(nome.rectTransform, 348f, 0f, 520f, 50f);
        var ativo = def.Categoria == CategoriaItem.Batalha && PerfilJogador.Atual.itensProximaBatalha.Contains(def.Id);
        var desc = FigmaUI.Texto(rt, ativo ? def.Descricao + " (active)" : def.Descricao, 36f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft, false);
        desc.textWrappingMode = TextWrappingModes.Normal;
        Reposicionar(desc.rectTransform, 348f, 59f, 480f, 110f);

        var alvo = def;
        FigmaUI.BotaoEm(rt, () => Usar(alvo));
    }

    private static void Canto(RectTransform pai, Sprite s, float x, float y, float rotacao, bool espelharY)
    {
        var rt = FigmaUI.Local(pai, "Canto", x, y, 62.4f, 56.2f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition += new Vector2(31.2f, -28.1f);
        rt.localEulerAngles = new Vector3(0, 0, rotacao);
        if (espelharY) rt.localScale = new Vector3(1, -1, 1);
        FigmaUI.Imagem(rt, s);
    }

    private static RectTransform Reposicionar(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    private static void Usar(DefinicaoItem def)
    {
        var p = PerfilJogador.Atual;
        if (p.Quantidade(def.Id) <= 0) return;
        Itens.Motivo = null;
        var msg = def.Usar(p);
        if (msg == null)
        {
            AvisoNaTela.Mostrar(Itens.Motivo ?? $"You can't use {def.Nome} right now.");
            return;
        }
        if (def.Categoria != CategoriaItem.Comida) p.GastarItem(def.Id); // a comida já é gasta ao comer
        p.Salvar();
        AvisoNaTela.Mostrar(msg);
    }
}
