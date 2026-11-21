using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Loja: compra comidas, curas, discos, Raid Pass e Skill Disks com BIT. O que está à venda, o preço e o nível do
/// Tamer que libera cada item vêm de <see cref="Loja"/> (Tools > Digimon Nexus > Loja).
/// Itens que o nível do Tamer ainda não liberou não aparecem.
/// Tocar num item seleciona; tocar de novo compra 1 (evita gastar sem querer).
/// </summary>
public class TelaLoja : TelaFigma
{
    /// <summary>Tudo o que está à venda, na ordem: comida, cura, discos, skills, outros (e por nível dentro de cada).</summary>
    private static List<(DefinicaoItem def, ItemLoja loja)> AVenda() =>
        Loja.Itens.Select(i => (def: Itens.Buscar(i.Id), loja: i)).Where(x => x.def != null)
            .OrderBy(x => Ordem(x.def.Categoria)).ThenBy(x => x.loja.Nivel).ToList();

    private static int Ordem(CategoriaItem c) =>
        c == CategoriaItem.Comida ? 0 : c == CategoriaItem.Cura ? 1 : c == CategoriaItem.Batalha || c == CategoriaItem.Chip ? 2 : c == CategoriaItem.Skill ? 3 : 4;

    /// <summary>Aba da loja: "" = tudo; senão "Comida", "Cura", "Batalha" (discos e chips), "Skill" ou "Outros".</summary>
    private static string Aba(DefinicaoItem d) =>
        d.Categoria == CategoriaItem.Comida || d.Categoria == CategoriaItem.Cura || d.Categoria == CategoriaItem.Skill ? d.Categoria.ToString()
        : d.Categoria == CategoriaItem.Batalha || d.Categoria == CategoriaItem.Chip ? "Batalha" : "Outros";

    private RectTransform _lista;
    private TMP_Text _saldo;
    private ExplorerWin95 _explorer;
    private string _filtro = "";
    private string _selecionado;
    private readonly List<(TMP_Text texto, string chave)> _abas = new List<(TMP_Text, string)>();

    protected override void Construir()
    {
        if (TemaUI.Win95)
        {
            Titulo = "Shop";
            _explorer = ExplorerWin95.Montar(Raiz, Atualizar, ("All", ""), ("Food", "Comida"), ("Heal", "Cura"), ("Disks", "Batalha"),
                ("Skills", "Skill"), ("Other", "Outros"));
            _lista = TelaStorage.Rolagem(_explorer.Lista);
            Layout(_lista, 30f);
            Atualizar();
            return;
        }

        MontarMolduraComTitulo("Shop");
        _saldo = FigmaUI.TextoEm(Raiz, 0, 205f, FigmaUI.Largura, 60f, "", 44f, FigmaUI.Peso.Negrito);
        _saldo.color = EstiloUI.Atual.Destaque;

        // Abas (tocar filtra a lista).
        var abas = new[] { ("All", ""), ("Food", "Comida"), ("Heal", "Cura"), ("Disks", "Batalha"), ("Skills", "Skill"), ("Other", "Outros") };
        const float e = 0.4f, w = 395f * e, gap = 8f;
        var x0 = (FigmaUI.Largura - (abas.Length * w + (abas.Length - 1) * gap)) / 2f;
        for (var i = 0; i < abas.Length; i++)
        {
            var (rotulo, chave) = abas[i];
            var b = FigmaUI.BotaoBack(Raiz, x0 + i * (w + gap), 290f, () => { _filtro = chave; _selecionado = null; Atualizar(); }, rotulo, e);
            _abas.Add((b.GetComponentInChildren<TMP_Text>(), chave));
        }
        FigmaUI.Divisor(Raiz, 429f);

        var area = FigmaUI.Ret(Raiz, "Lista", 71f, 465f, 884f, 1500f);
        _lista = TelaStorage.Rolagem(area);
        Layout(_lista, 40f);

        FigmaUI.BotaoBack(Raiz, FigmaUI.Largura / 2f - 395f - 20f, 2061.5f, Fechar);
        FigmaUI.BotaoBack(Raiz, FigmaUI.Largura / 2f + 20f, 2061.5f, () => Abrir<TelaBag>(), "Bag");
        Atualizar();
    }

    private static void Layout(RectTransform lista, float espaco)
    {
        var v = lista.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = espaco;
        v.childControlHeight = false;
        v.childControlWidth = false;
        v.childForceExpandHeight = false;
        v.childForceExpandWidth = false;
    }

    protected override void AoMudarPerfil() => Atualizar();

    private void Atualizar()
    {
        if (_lista == null) return;
        foreach (Transform c in _lista) Destroy(c.gameObject);
        var p = PerfilJogador.Atual;
        var filtro = _explorer != null ? _explorer.Filtro : _filtro;
        var busca = _explorer != null ? _explorer.TextoBusca : "";

        if (_saldo != null) _saldo.text = $"{p.bits} BIT";
        foreach (var (t, chave) in _abas) t.fontStyle = chave == _filtro ? FontStyles.Bold | FontStyles.Underline : FontStyles.Normal;

        var n = 0;
        // Só o que o nível do Tamer já liberou (os outros nem aparecem).
        foreach (var (def, item) in AVenda().Where(x => Loja.Liberado(x.loja, p.nivel)))
        {
            if (filtro != "" && Aba(def) != filtro) continue;
            if (busca != "" && !def.Nome.ToLowerInvariant().Contains(busca)) continue;
            Linha(def, item, p);
            n++;
        }
        if (_explorer != null) _explorer.Status.text = $"{n} object(s)  ·  {p.bits} BIT  ·  Tamer Lv {p.nivel}";
    }

    /// <summary>Uma linha: ícone, nome, descrição, quanto já tem e o preço (bloqueado: apagado, com o nível que libera).</summary>
    private void Linha(DefinicaoItem def, ItemLoja item, PerfilJogador p)
    {
        var preco = item.Preco;
        var bloqueado = !Loja.Liberado(item, p.nivel);
        var go = new GameObject(def.Id, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(_lista, false);
        rt.sizeDelta = new Vector2(884f, 220f);

        var selecionado = _selecionado == def.Id;
        if (selecionado)
        {
            var fundo = FigmaUI.Imagem(FigmaUI.Local(rt, "Selecao", 0, 0, 884f, 220f), FigmaUI.Arredondado(), new Color(1f, 1f, 1f, 0.18f));
            fundo.type = Image.Type.Sliced;
        }

        TelaBag.IconeRecortado(FigmaUI.Local(rt, "Icone", 11f, 16f, 188f, 188f), def.Id);
        if (TemaUI.Win95) FigmaUI.Imagem(FigmaUI.Local(rt, "Moldura", 5f, 10f, 200f, 200f), Win95UI.MolduraAfundada);

        var tem = p.Quantidade(def.Id);
        var ehStorage = def.Id == PerfilJogador.ItemExpansaoStorage;
        var cheio = (def.Id == Raids.ItemPasse && tem >= Raids.MaxPassesBag) ||
                    (ehStorage && p.expansoesStorage >= PerfilJogador.MaxExpansoesStorage);
        var podePagar = p.bits >= preco;

        Texto(rt, def.Nome, 40f, FigmaUI.Peso.Negrito, TextAlignmentOptions.TopLeft, 225f, 0f, 430f, 50f);
        var desc = Texto(rt, def.Descricao, 32f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft, 225f, 55f, 430f, 110f);
        desc.textWrappingMode = TextWrappingModes.Normal;
        var info = bloqueado ? $"Unlocks at Tamer Lv {item.Nivel}"
            : cheio ? (ehStorage ? "Storage at max size" : $"Bag full ({tem}/{Raids.MaxPassesBag})")
            : selecionado ? "Tap again to buy"
            : ehStorage ? $"Storage {p.colecao.Count}/{p.LimiteStorage}" : $"You have {tem}";
        var linhaInfo = Texto(rt, info, 30f, FigmaUI.Peso.Negrito, TextAlignmentOptions.TopLeft, 225f, 168f, 430f, 44f);
        if (selecionado) linhaInfo.color = EstiloUI.Atual.Destaque;
        if (bloqueado) linhaInfo.color = new Color(1f, 0.8f, 0.35f);

        var precoTexto = Texto(rt, bloqueado ? $"Lv {item.Nivel}" : $"{preco}\nBIT", 44f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Right, 660f, 40f, 210f, 140f);
        if (!bloqueado && (!podePagar || cheio)) precoTexto.color = new Color(1f, 0.45f, 0.45f);

        // Bloqueado: tudo meio apagado (o aviso do nível fica legível).
        if (bloqueado)
            foreach (var g in rt.GetComponentsInChildren<Graphic>())
                if (g != linhaInfo) g.color = new Color(g.color.r, g.color.g, g.color.b, g.color.a * 0.4f);

        var alvo = def;
        var alvoItem = item;
        FigmaUI.BotaoEm(rt, () => Tocar(alvo, alvoItem));
    }

    private static TMP_Text Texto(RectTransform pai, string texto, float tamanho, FigmaUI.Peso peso, TextAlignmentOptions alinhamento,
        float x, float y, float w, float h)
    {
        var t = FigmaUI.Texto(pai, texto, tamanho, peso, alinhamento, false);
        var rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return t;
    }

    private void Tocar(DefinicaoItem def, ItemLoja item)
    {
        var p = PerfilJogador.Atual;
        if (!Loja.Liberado(item, p.nivel))
        {
            AvisoNaTela.Mostrar($"{def.Nome} unlocks at Tamer Lv {item.Nivel} (you're Lv {p.nivel}).");
            return;
        }
        if (_selecionado != def.Id) { _selecionado = def.Id; Atualizar(); return; }
        _selecionado = null;
        Comprar(def, item.Preco);
        Atualizar();
    }

    private static void Comprar(DefinicaoItem def, int preco)
    {
        var p = PerfilJogador.Atual;
        if (p.bits < preco) { AvisoNaTela.Mostrar($"Not enough BIT. {def.Nome} costs {preco} BIT (you have {p.bits})."); return; }
        if (p.AdicionarItem(def.Id) <= 0)
        {
            AvisoNaTela.Mostrar(def.Id == PerfilJogador.ItemExpansaoStorage
                ? "Your Storage is already at the maximum size."
                : $"You can't carry more {def.Nome} (max {Raids.MaxPassesBag}).");
            return;
        }
        p.bits -= preco;
        p.Salvar();
        AvisoNaTela.Mostrar(def.Id == PerfilJogador.ItemExpansaoStorage
            ? $"Storage expanded to {p.LimiteStorage} slots! -{preco} BIT"
            : $"Bought {def.Nome}! -{preco} BIT ({p.bits} left)");
    }
}
