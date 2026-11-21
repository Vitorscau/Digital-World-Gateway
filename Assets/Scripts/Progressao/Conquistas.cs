using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Uma conquista com 4 níveis (bronze, prata, ouro e platina), cada um com uma meta.</summary>
public class DefinicaoConquista
{
    public string Id;
    public string Titulo;
    /// <summary>Descrição com {0} no lugar da meta (ex.: "Win {0} battles").</summary>
    public string Descricao;
    public int[] Metas;               // 4 metas crescentes
    public Func<PerfilJogador, int> Valor;
}

/// <summary>
/// Conquistas (estilo medalhas do Pokémon GO): contam coisas que o Tamer já fez. A cada nível novo o Tamer ganha
/// bits e itens (popup de recompensa no mapa). Verificadas sempre que o perfil é salvo.
/// O nível alcançado fica em PerfilJogador.conquistas (id → 0 a 4).
/// </summary>
public static class Conquistas
{
    public static readonly string[] NomesNivel = { "Bronze", "Silver", "Gold", "Platinum" };
    public static readonly Color[] CoresNivel =
    {
        new Color(0.80f, 0.50f, 0.25f), new Color(0.78f, 0.82f, 0.88f), new Color(1f, 0.82f, 0.2f), new Color(0.6f, 0.95f, 1f)
    };

    private static readonly (int bits, RecompensaItem[] itens)[] Premios =
    {
        (100, new[] { new RecompensaItem("small_recovery", 2) }),
        (300, new[] { new RecompensaItem(Itens.Digilure, 1), new RecompensaItem("medium_recovery", 1) }),
        (800, new[] { new RecompensaItem("omni_disk", 1), new RecompensaItem("gold_acorn", 2) }),
        (2000, new[] { new RecompensaItem("omnipotent", 1), new RecompensaItem(Itens.Digilure, 2) }),
    };

    public static readonly DefinicaoConquista[] Todas =
    {
        new DefinicaoConquista { Id = "batalhas", Titulo = "Battle Born", Descricao = "Start {0} battles", Metas = new[] { 10, 50, 200, 1000 }, Valor = p => p.batalhas },
        new DefinicaoConquista { Id = "vitorias", Titulo = "Street Champion", Descricao = "Win {0} battles", Metas = new[] { 5, 50, 250, 1000 }, Valor = p => p.vitorias },
        new DefinicaoConquista { Id = "capturas", Titulo = "Digi Converter", Descricao = "Digi Convert {0} Digimon", Metas = new[] { 1, 10, 50, 150 }, Valor = p => p.capturas },
        new DefinicaoConquista { Id = "vistos", Titulo = "Researcher", Descricao = "See {0} species in the Digidex", Metas = new[] { 10, 30, 60, 100 }, Valor = p => Digidex.Vistos },
        new DefinicaoConquista { Id = "obtidos", Titulo = "Collector", Descricao = "Obtain {0} species", Metas = new[] { 5, 15, 40, 80 }, Valor = p => Digidex.Obtidos },
        new DefinicaoConquista { Id = "andar", Titulo = "Walker", Descricao = "Walk {0} km", Metas = new[] { 5, 50, 250, 1000 }, Valor = p => (int)(p.metrosAndados / 1000.0) },
        new DefinicaoConquista { Id = "dados", Titulo = "Hacker", Descricao = "Decode {0} Encrypted Data", Metas = new[] { 10, 100, 500, 2000 }, Valor = p => p.dadosDecifrados },
        new DefinicaoConquista { Id = "lugares", Titulo = "Explorer", Descricao = "Decode Data at {0} different places", Metas = new[] { 10, 50, 200, 500 }, Valor = p => p.pontosVisitados.Count },
        new DefinicaoConquista { Id = "alimentar", Titulo = "Digi Chef", Descricao = "Feed your Digimon {0} times", Metas = new[] { 10, 100, 500, 2000 }, Valor = p => p.alimentacoes },
        new DefinicaoConquista { Id = "treinar", Titulo = "Coach", Descricao = "Train your Digimon {0} times", Metas = new[] { 10, 100, 500, 2000 }, Valor = p => p.treinos },
        new DefinicaoConquista { Id = "digivolver", Titulo = "Evolution", Descricao = "Digivolve {0} times", Metas = new[] { 1, 5, 20, 50 }, Valor = p => p.digivolucoes },
        new DefinicaoConquista { Id = "nivel", Titulo = "Tamer Rank", Descricao = "Reach Tamer level {0}", Metas = new[] { 5, 15, 30, 50 }, Valor = p => p.nivel },
        new DefinicaoConquista { Id = "sequencia", Titulo = "Loyal Tamer", Descricao = "Collect the daily reward {0} days in a row", Metas = new[] { 2, 4, 6, 7 }, Valor = p => p.maiorSequencia },
        new DefinicaoConquista { Id = "lure", Titulo = "Lure Master", Descricao = "Use {0} Digilures", Metas = new[] { 1, 10, 50, 150 }, Valor = p => p.digilures },
        new DefinicaoConquista { Id = "raids", Titulo = "Raid Hero", Descricao = "Defeat {0} Raid bosses", Metas = new[] { 1, 10, 50, 200 }, Valor = p => p.raidsVencidas },
        new DefinicaoConquista { Id = "ovos", Titulo = "Hatcher", Descricao = "Hatch {0} eggs", Metas = new[] { 1, 10, 50, 200 }, Valor = p => p.ovosChocados },
        new DefinicaoConquista { Id = "pvp", Titulo = "Battle Legend", Descricao = "Win {0} PvP battles", Metas = new[] { 1, 25, 100, 500 }, Valor = p => p.pvpVitorias },
        // DNA (fusão) e armadura.
        new DefinicaoConquista { Id = "dna", Titulo = "Jogress", Descricao = "DNA Digivolve {0} times", Metas = new[] { 1, 5, 15, 40 }, Valor = p => p.fusoesDna },
        new DefinicaoConquista { Id = "dna_especies", Titulo = "Perfect Harmony", Descricao = "Obtain {0} different DNA Digimon", Metas = new[] { 1, 3, 5, 8 }, Valor = EspeciesDna },
        new DefinicaoConquista { Id = "armadura", Titulo = "Armor Energize", Descricao = "Armor Digivolve {0} times", Metas = new[] { 1, 5, 15, 40 }, Valor = p => p.armadurasFeitas },
        new DefinicaoConquista { Id = "armaduras", Titulo = "Armor Collector", Descricao = "Obtain {0} different Armor Digimon", Metas = new[] { 1, 2, 4, 6 }, Valor = EspeciesArmadura },
        new DefinicaoConquista { Id = "digieggs", Titulo = "Digi-Egg Keeper", Descricao = "Collect {0} different Digi-Eggs", Metas = new[] { 1, 2, 3, 5 }, Valor = OvosDiferentes }, // 5 ovos funcionam hoje
    };

    /// <summary>Espécies de DNA (resultados de fusão, dna.txt) que o Tamer já teve.</summary>
    private static int EspeciesDna(PerfilJogador p)
    {
        var n = 0;
        foreach (var e in p.digidexObtidos) if (Dna.SoPorDna(e)) n++;
        return n;
    }

    /// <summary>Espécies de armadura (estágio Armor) que o Tamer já teve.</summary>
    private static int EspeciesArmadura(PerfilJogador p)
    {
        var n = 0;
        foreach (var e in p.digidexObtidos) { var f = CatalogoDigimon.Buscar(e); if (f != null && f.Stage == DigimonStage.Armor) n++; }
        return n;
    }

    /// <summary>Quantos Digi-Eggs diferentes (dos que funcionam hoje) estão na Bag.</summary>
    private static int OvosDiferentes(PerfilJogador p)
    {
        var n = 0;
        foreach (var b in Digivolucao.OvosQueFuncionam()) if (p.Quantidade(Itens.IdDigiEgg(b)) > 0) n++;
        return n;
    }

    /// <summary>Nível já alcançado (0 = nenhum, 4 = platina).</summary>
    public static int Nivel(PerfilJogador p, DefinicaoConquista c) => p.conquistas.Find(x => x.id == c.Id)?.quantidade ?? 0;

    /// <summary>Nível pelo valor atual (quantas metas já foram batidas).</summary>
    public static int NivelPeloValor(DefinicaoConquista c, int valor)
    {
        var n = 0;
        while (n < c.Metas.Length && valor >= c.Metas[n]) n++;
        return n;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Registrar()
    {
        PerfilJogador.Salvou -= AoSalvar;
        PerfilJogador.Salvou += AoSalvar;
    }

    private static bool _verificando;

    private static void AoSalvar(PerfilJogador p)
    {
        if (_verificando || !Application.isPlaying || p == null || p != PerfilJogador.Atual) return;
        _verificando = true;
        try { Verificar(p); }
        finally { _verificando = false; }
    }

    /// <summary>Confere todas as conquistas e paga os níveis novos (um popup só, somando tudo).</summary>
    public static void Verificar(PerfilJogador p)
    {
        var bits = 0;
        var itens = new Dictionary<string, int>();
        var nomes = new List<string>();
        foreach (var c in Todas)
        {
            var atual = Nivel(p, c);
            var novo = NivelPeloValor(c, c.Valor(p));
            if (novo <= atual) continue;
            for (var n = atual; n < novo; n++)
            {
                bits += Premios[n].bits;
                foreach (var it in Premios[n].itens) itens[it.Item] = (itens.TryGetValue(it.Item, out var q) ? q : 0) + it.Quantidade;
            }
            var salvo = p.conquistas.Find(x => x.id == c.Id);
            if (salvo == null) p.conquistas.Add(salvo = new ItemSalvo { id = c.Id });
            salvo.quantidade = novo;
            nomes.Add($"{c.Titulo} ({NomesNivel[novo - 1]})");
        }
        if (nomes.Count == 0) return;

        p.bits += bits;
        var lista = new List<RecompensaItem>();
        foreach (var kv in itens) { p.AdicionarItem(kv.Key, kv.Value); lista.Add(new RecompensaItem(kv.Key, kv.Value)); }
        p.Salvar();
        AvisoNaTela.Mostrar(nomes.Count == 1 ? $"Achievement: {nomes[0]}!" : $"{nomes.Count} achievements unlocked!");
        TelaRecompensa.Enfileirar(new TelaRecompensa.Recompensa { Bits = bits, Itens = lista.ToArray() });
    }
}
