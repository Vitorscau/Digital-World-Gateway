using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

/// <summary>Um item à venda: preço em BIT e o nível do Tamer que libera a compra.</summary>
public class ItemLoja
{
    public string Id;
    public int Preco;
    public int Nivel = 1;
}

/// <summary>
/// O que a Loja vende, quanto custa e a partir de qual nível do Tamer. Fica em Resources/Digimons/loja.txt
/// (editado em Tools > Digimon Nexus > Loja); sem o arquivo vale o padrão do código.
/// Formato: "id|preço|nível" por linha (# = comentário).
/// </summary>
public static class Loja
{
    public const string Arquivo = "Digimons/loja";

    private static List<ItemLoja> _itens;

    /// <summary>Tudo o que está à venda (liberado ou não), na ordem do arquivo.</summary>
    public static List<ItemLoja> Itens
    {
        get
        {
            if (_itens == null) Carregar();
            return _itens;
        }
    }

    public static ItemLoja Buscar(string id) => Itens.Find(i => i.Id == id);

    public static bool Liberado(ItemLoja i, int nivelTamer) => i != null && nivelTamer >= i.Nivel;

    /// <summary>Lê o loja.txt (ou usa o padrão, se não existir).</summary>
    public static void Carregar()
    {
        var texto = Resources.Load<TextAsset>(Arquivo);
        _itens = texto != null ? Ler(texto.text) : Padrao();
    }

    /// <summary>Troca a lista (usado pela ferramenta do editor antes de salvar).</summary>
    public static void Definir(List<ItemLoja> itens) => _itens = itens;

    public static List<ItemLoja> Ler(string texto)
    {
        var lista = new List<ItemLoja>();
        foreach (var bruta in texto.Split('\n'))
        {
            var l = bruta.Trim();
            if (l.Length == 0 || l.StartsWith("#")) continue;
            var c = l.Split('|');
            if (c.Length < 2 || global::Itens.Buscar(c[0].Trim()) == null) continue;
            if (!int.TryParse(c[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var preco)) continue;
            var nivel = c.Length > 2 && int.TryParse(c[2].Trim(), out var n) ? n : 1;
            if (lista.Exists(x => x.Id == c[0].Trim())) continue;
            lista.Add(new ItemLoja { Id = c[0].Trim(), Preco = Mathf.Max(0, preco), Nivel = Mathf.Clamp(nivel, 1, PerfilJogador.NivelMaximo) });
        }
        return lista;
    }

    public static string Texto(IEnumerable<ItemLoja> itens)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Loja: o que está à venda. Editado em Tools > Digimon Nexus > Loja.");
        sb.AppendLine("# id|preço (BIT)|nível do Tamer que libera");
        foreach (var i in itens) sb.AppendLine($"{i.Id}|{i.Preco}|{i.Nivel}");
        return sb.ToString();
    }

    /// <summary>Preço sugerido de um Skill Disk pelo estágio mínimo da técnica.</summary>
    public static int PrecoSkill(DigimonStage estagio) =>
        estagio >= DigimonStage.Ultimate ? 1200 : estagio >= DigimonStage.Champion ? 700 : 400;

    /// <summary>Nível sugerido para liberar um Skill Disk pelo estágio mínimo da técnica.</summary>
    public static int NivelSkill(DigimonStage estagio) =>
        estagio >= DigimonStage.Ultimate ? 20 : estagio >= DigimonStage.Champion ? 10 : 3;

    /// <summary>A loja padrão: comidas e curas básicas, Raid Pass e os Skill Disks (liberados pelo estágio da técnica).</summary>
    public static List<ItemLoja> Padrao()
    {
        var lista = new List<ItemLoja>();
        void Add(string id, int preco, int nivel = 1)
        {
            if (global::Itens.Buscar(id) != null) lista.Add(new ItemLoja { Id = id, Preco = preco, Nivel = nivel });
        }
        // Comida
        Add(global::Itens.Meat, 20); Add("giant_meat", 50); Add("sirloin", 150, 5); Add("red_berry", 25); Add("blue_apple", 30);
        Add("digimushroom", 30); Add("sweet_nut", 40); Add("big_berry", 45); Add("digitrout", 45); Add("chain_melon", 120, 8);
        // Cura
        Add(global::Itens.Bandage, 30); Add("small_recovery", 50); Add("medium_recovery", 120, 5); Add("large_recovery", 300, 12);
        Add("super_recovery", 700, 20); Add("double_floppy", 450, 10); Add("medicine", 150);
        // Outros
        Add(Raids.ItemPasse, 300);
        Add(PerfilJogador.ItemExpansaoStorage, 800, 3); // +10 vagas no Storage
        // Skill Disks
        foreach (var t in Tecnica.Gerais()) Add(global::Itens.IdSkill(t.Nome), PrecoSkill(t.EstagioMin), NivelSkill(t.EstagioMin));
        return lista;
    }
}
