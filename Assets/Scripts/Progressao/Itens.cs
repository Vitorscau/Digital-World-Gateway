using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum CategoriaItem { Cura, Comida, Batalha, Chip, Cuidado, Skill, Especial }

/// <summary>Um tipo de item da Bag (nome, descrição, ícone e o que ele faz).</summary>
public class DefinicaoItem
{
    public string Id;
    public string Nome;
    public string Descricao;
    /// <summary>Sprite em Resources (ex.: "UI/Itens/meat").</summary>
    public string Icone;
    public CategoriaItem Categoria;
    /// <summary>Chance de aparecer nos prêmios (vitória, Encrypted Data). 0 = não aparece.</summary>
    public float Peso;
    /// <summary>Nível do Tamer a partir do qual o item aparece nos prêmios (0 = desde o começo).</summary>
    public int NivelMin;
    /// <summary>Usa o item. Retorna a mensagem para mostrar, ou null se não deu para usar (motivo em Itens.Motivo).</summary>
    public System.Func<PerfilJogador, string> Usar;

    // Comida
    public float Fome, Humor, Energia;
    public int Xp, Amizade, PontosTreino;
    /// <summary>Pontos de treino em todos os status (ex.: Gold Acorn).</summary>
    public int PontosTodos;
    public StatusTreino? Treino;

    // Batalha (próxima luta): frações somadas (0,3 = +30%)
    public float Vida, Mp, Ataque, Defesa, Velocidade;
}

/// <summary>
/// Itens do jogo (ícones do Digimon World 1 em Resources/UI/Itens). Comida mata a fome e mexe no humor/energia/treino;
/// disquetes e discos valem para a próxima batalha; chips somam treino para sempre; itens de cuidado ajudam o V-Pet.
/// Os itens de digivolução do DW1 ficaram de fora.
/// </summary>
public static class Itens
{
    public const string Meat = "meat";
    public const string Bandage = "bandage";

    /// <summary>Por que o último Usar não funcionou (para o aviso da Bag).</summary>
    public static string Motivo;

    private static readonly List<DefinicaoItem> _todos = new List<DefinicaoItem>
    {
        // ---------------------------------------------------------------- Comida
        Comida(Meat, "Meat", "Makes Digimon a bit full", 35f, humor: 6f, peso: 30f),
        Comida("giant_meat", "Giant Meat", "Makes Digimon full", 70f, humor: 8f, peso: 9f),
        Comida("sirloin", "Sirloin", "Very full and very happy", 100f, humor: 15f, amizade: 1, xp: 40, peso: 3f),
        Comida("supercarrot", "Supercarrot", "A little full. SPD grows a bit", 25f, humor: 4f, treino: StatusTreino.Speed, peso: 5f),
        Comida("hawk_radish", "Hawk Radish", "A little full. INT grows a bit", 25f, humor: 4f, treino: StatusTreino.Brains, peso: 5f),
        Comida("spiny_green", "Spiny Green", "A little full. DEF grows a bit", 25f, humor: 2f, treino: StatusTreino.Defense, peso: 5f),
        Comida("digimushroom", "Digimushroom", "A little full. Energy up", 20f, energia: 15f, peso: 2f),
        Comida("ice_mushroom", "Ice Mushroom", "A little full. Refreshing (mood up)", 20f, humor: 10f, peso: 6f),
        Comida("deluxe_mushroom", "Deluxe Mushroom", "Full and happy. ATK grows a bit", 40f, humor: 10f, xp: 30, treino: StatusTreino.Offense, peso: 3f),
        Comida("blue_apple", "Blue Apple", "A little full. Energy up", 20f, energia: 10f, peso: 3f),
        Comida("red_berry", "Red Berry", "A little full. Mood up", 15f, humor: 10f, peso: 10f),
        Comida("gold_acorn", "Gold Acorn", "A little full. All stats grow a bit", 20f, todos: 1, peso: 3f),
        Comida("big_berry", "Big Berry", "Quite full. Mood up", 40f, humor: 8f, peso: 6f),
        Comida("sweet_nut", "Sweet Nut", "A little full. Very tasty", 25f, humor: 15f, peso: 6f),
        Comida("orange_banana", "Orange Banana", "Quite full. Energy up", 30f, energia: 15f, peso: 1.5f),
        Comida("calm_berry", "Calm Berry", "A little full. Calms down (mood up)", 15f, humor: 25f, peso: 4f),
        Comida("digianchovy", "Digianchovy", "A little full", 20f, peso: 10f),
        Comida("digisnapper", "Digisnapper", "Quite full", 30f, peso: 8f),
        Comida("digitrout", "Digitrout", "Quite full", 40f, peso: 6f),
        Comida("black_trout", "Black Trout", "Quite full. ATK grows a bit", 45f, treino: StatusTreino.Offense, peso: 3f),
        Comida("digicatfish", "Digicatfish", "Makes Digimon full", 50f, peso: 4f),
        Comida("digiseabass", "Digiseabass", "Makes Digimon very full", 60f, humor: 5f, peso: 3f),
        Comida("moldy_meat", "Moldy Meat", "Fills the belly... but tastes awful", 30f, humor: -20f, peso: 3f),
        Comida("happymushroom", "Happymushroom", "Makes Digimon very happy", 10f, humor: 35f, peso: 3f),
        Comida("chain_melon", "Chain Melon", "Full, happy and energized", 60f, humor: 10f, energia: 10f, peso: 0.8f),

        // ---------------------------------------------------------------- Próxima batalha
        // ---------------------------------------------------------------- Cura (o HP não volta sozinho depois da luta)
        // (HP máximo, status do Digimon Story x0,1: ~35 num bebê, ~45-60 num Rookie, ~55-90 num Champion, ~100-220 num Mega)
        Cura(Bandage, "Bandage", "Heals wounds and restores 20 HP", 20, curaFerida: true, peso: 12f),
        Cura("small_recovery", "Small Recovery", "Restores 50 HP", 50, peso: 12f),
        Cura("medium_recovery", "Medium Recovery", "Restores 150 HP", 150, peso: 6f),
        Cura("large_recovery", "Large Recovery", "Restores 400 HP", 400, peso: 2.5f),
        Cura("super_recovery", "Super Recovery", "Restores 1000 HP", 1000, peso: 1f),
        Cura("double_floppy", "Double Floppy", "Restores 250 HP and heals wounds", 250, curaFerida: true, peso: 2f),
        Cura("omnipotent", "Omnipotent", "Restores 9999 HP and heals wounds", 9999, curaFerida: true, peso: 0.5f),

        Batalha("mp_floppy", "MP Floppy", "Next battle: +30% SP", mp: 0.3f, peso: 8f),
        Batalha("medium_mp", "Medium MP", "Next battle: +60% SP", mp: 0.6f, peso: 4f),
        Batalha("large_mp", "Large MP", "Next battle: double SP", mp: 1f, peso: 1.5f),
        Batalha("protection", "Protection", "Next battle: takes 30% less damage", defesa: 0.3f, peso: 3f),
        Batalha("offense_disk", "Offense Disk", "Next battle: ATK +20%", ataque: 0.2f, peso: 4f),
        Batalha("defense_disk", "Defense Disk", "Next battle: DEF +20%", defesa: 0.2f, peso: 4f),
        Batalha("speed_disk", "Hi Speed Disk", "Next battle: SPD +20%", velocidade: 0.2f, peso: 4f),
        Batalha("omni_disk", "Omni Disk", "Next battle: ATK, DEF and SPD +15%", ataque: 0.15f, defesa: 0.15f, velocidade: 0.15f, peso: 1.5f),
        Batalha("s_offense_disk", "S.Offense Disk", "Next battle: ATK +40%", ataque: 0.4f, peso: 1f),
        Batalha("s_defense_disk", "S.Defense Disk", "Next battle: DEF +40%", defesa: 0.4f, peso: 1f),
        Batalha("s_speed_disk", "S.Speed Disk", "Next battle: SPD +40%", velocidade: 0.4f, peso: 1f),

        // ---------------------------------------------------------------- Chips (treino para sempre)
        Chip("offense_chip", "Offense Chip", StatusTreino.Offense),
        Chip("defense_chip", "Defense Chip", StatusTreino.Defense),
        Chip("brain_chip", "Brain Chip", StatusTreino.Brains),
        Chip("quick_chip", "Quick Chip", StatusTreino.Speed),

        // ---------------------------------------------------------------- Cuidado
        new DefinicaoItem
        {
            Id = "port_potty", Nome = "Port. Potty", Descricao = "Cleans up all the poop", Categoria = CategoriaItem.Cuidado, Peso = 5f,
            Usar = p =>
            {
                var d = Parceiro(p); if (d == null) return null;
                var limpou = CuidadoDigimon.Limpar(d);
                if (limpou == 0) return Falhou("There's no poop to clean.");
                return $"{NomeDe(d)} is clean again! ({limpou} cleaned)";
            }
        },
        new DefinicaoItem
        {
            Id = "rest_pillow", Nome = "Rest Pillow", Descricao = "Restores a lot of energy", Categoria = CategoriaItem.Cuidado, Peso = 0.8f,
            Usar = p =>
            {
                var d = Parceiro(p); if (d == null) return null;
                CuidadoDigimon.Atualizar(d);
                if (d.energia >= 95f) return Falhou($"{NomeDe(d)} isn't tired.");
                CuidadoDigimon.Mudar(ref d.energia, 50f);
                return $"{NomeDe(d)} took a nap. Energy +50";
            }
        },
        new DefinicaoItem
        {
            Id = "training_manual", Nome = "Trn. Manual", Descricao = "All stats grow a little", Categoria = CategoriaItem.Cuidado, Peso = 1.5f,
            Usar = p =>
            {
                var d = Parceiro(p); if (d == null) return null;
                var antes = CrescimentoDigimon.Copia(d);
                for (var s = 0; s < CrescimentoDigimon.N; s++) CrescimentoDigimon.Crescer(d, s, 3);
                var ganhos = CrescimentoDigimon.TextoGanhos(d, antes);
                if (ganhos.Length == 0) return Falhou($"{NomeDe(d)} can't learn more from it. Digivolve to grow more.");
                return $"{NomeDe(d)} studied! {ganhos}";
            }
        },
        new DefinicaoItem
        {
            Id = "medicine", Nome = "Medicine", Descricao = "Heals wounds, or erases 1 care mistake", Categoria = CategoriaItem.Cuidado, Peso = 2f,
            Usar = p =>
            {
                var d = Parceiro(p); if (d == null) return null;
                if (CuidadoDigimon.Curar(d)) return $"{NomeDe(d)}'s wounds are healed!";
                if (d.errosCuidado <= 0) return Falhou($"{NomeDe(d)} is perfectly healthy.");
                d.errosCuidado--;
                CuidadoDigimon.Mudar(ref d.humor, 5f);
                return $"{NomeDe(d)} feels better! Care mistakes: {d.errosCuidado}";
            }
        },
        // Incubadora de 3 usos: usada sozinha ao incubar um ovo quando a infinita está ocupada.
        new DefinicaoItem
        {
            Id = Ovos.ItemIncubadora, Nome = "Incubator", Descricao = "Hatches eggs by walking. 3 uses", Categoria = CategoriaItem.Cuidado, Peso = 0.5f,
            Usar = p => { TelaFigma.Abrir<TelaOvos>(); return Falhou("Choose an egg to incubate."); }
        },
        // Raid Pass (como no Pokémon GO): entrar numa sala de raid gasta um (um grátis por dia).
        new DefinicaoItem
        {
            Id = Raids.ItemPasse, Nome = "Raid Pass", Descricao = "Lets you join a raid (you also get 1 free per day)", Categoria = CategoriaItem.Cuidado,
            Peso = 0f, Icone = "UI/Win95/documento", // não sai no sorteio: vem das missões diárias
            Usar = p => Falhou("Tap a raid on the map and Join to use it."),
        },
        // Digilure (como o Lure do Pokémon GO): por 30 min, Digimon selvagens aparecem perto do jogador no mapa.
        new DefinicaoItem
        {
            Id = Digilure, Nome = "Digilure", Descricao = "Attracts wild Digimon around you for 30 min", Categoria = CategoriaItem.Cuidado, Peso = 0.6f,
            Usar = p =>
            {
                var agora = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (p.digilureAte > agora) return Falhou($"A Digilure is already active ({(p.digilureAte - agora + 59) / 60} min left).");
                p.digilureAte = agora + DigilureSegundos;
                p.digilures++;
                return "Digilure activated! Wild Digimon will come close for 30 min.";
            }
        },
        // Storage Upgrade (Loja): não vai para a Bag, aumenta o limite do Storage na hora (PerfilJogador.AdicionarItem).
        new DefinicaoItem
        {
            Id = PerfilJogador.ItemExpansaoStorage, Nome = "Storage Upgrade",
            Descricao = $"+{PerfilJogador.StoragePorExpansao} Digimon slots in the Storage (permanent)",
            Categoria = CategoriaItem.Cuidado, Peso = 0f, Icone = "UI/Win95/pasta",
            Usar = p => Falhou("It's applied as soon as you buy it."),
        },
        // Accelerator (raro, só de raids): adianta a digivolução do parceiro em 1 hora.
        new DefinicaoItem
        {
            Id = Acelerador, Nome = "Accelerator", Descricao = "Your partner digivolves 1 hour sooner. Rare raid drop",
            Categoria = CategoriaItem.Cuidado, Peso = 0f, Icone = "UI/Win95/ampulheta", // não sai no sorteio: só de raids
            Usar = p =>
            {
                var d = Parceiro(p); if (d == null) return null;
                var f = d.Ficha;
                if (f == null || Digivolucao.HorasNoEstagio(f) <= 0f) return Falhou($"{NomeDe(d)} is at its final stage.");
                if (Digivolucao.ChegouAHora(d)) return Falhou($"{NomeDe(d)} is already ready to digivolve!");
                // O tempo no estágio conta a partir de nasceuEm: voltar 1 h nele adianta a digivolução em 1 h.
                if (d.nasceuEm <= 0) d.nasceuEm = d.capturadoEm > 0 ? d.capturadoEm : System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                d.nasceuEm -= 3600;
                return Digivolucao.ChegouAHora(d)
                    ? $"{NomeDe(d)} is ready to digivolve!"
                    : $"{NomeDe(d)} will digivolve 1 hour sooner! ({Digivolucao.TextoTempo(d)})";
            }
        },
        // DNA Charger: abre a tela de fusão (Dna.cs) com os pares do Storage; gasto só quando a fusão acontece.
        new DefinicaoItem
        {
            Id = Dna.Item, Nome = "DNA Charger", Descricao = "Fuses two matching Digimon from your Storage (DNA Digivolution)",
            Categoria = CategoriaItem.Cuidado, Peso = 0f, Icone = "UI/Win95/digivice",
            Usar = p =>
            {
                if (Dna.Possiveis(p).Count == 0)
                    return Falhou("No DNA pair in your Storage yet (e.g. ExVeemon + Stingmon).");
                TelaFigma.Abrir<TelaDNA>();
                return Falhou("Choose the Digimon to fuse.");
            }
        },
        // Itens de missão: Black Gear (cai de toda raid vencida).
        new DefinicaoItem
        {
            Id = BlackGear, Nome = "Black Gear", Descricao = "A corrupted gear dropped by raid bosses. Needed for missions",
            Categoria = CategoriaItem.Especial, Peso = 0f, Icone = "UI/Win95/engrenagem",
            Usar = p => Falhou("Black Gears are used in missions. Keep them!"),
        },
    };

    public const string BlackGear = "black_gear";
    public const string Acelerador = "accelerator";

    /// <summary>Os brasões (Digimon Crests): cada um tem um fragmento que pode cair das raids.</summary>
    public static readonly string[] Brasoes =
        { "Courage", "Friendship", "Love", "Sincerity", "Knowledge", "Reliability", "Hope", "Light", "Kindness", "Miracles", "Destiny" };

    /// <summary>Id do fragmento de um brasão (ex.: "Courage" → "crest_courage").</summary>
    public static string IdFragmento(string brasao) => "crest_" + brasao.ToLowerInvariant();

    private static DefinicaoItem Fragmento(string brasao) => new DefinicaoItem
    {
        Id = IdFragmento(brasao), Nome = $"{brasao} Fragment", Categoria = CategoriaItem.Especial, Peso = 0f,
        Descricao = $"A shard of the Crest of {brasao}. Needed for missions", Icone = "UI/Win95/trofeu",
        Usar = p => Falhou($"Keep the {brasao} Fragment for missions."),
    };

    /// <summary>Id do Digi-Egg (Digimental) de um brasão: "digiegg_courage"...</summary>
    public static string IdDigiEgg(string brasao) => "digiegg_" + brasao.ToLowerInvariant();

    /// <summary>
    /// Digi-Egg (Digimental): item-chave da digivolução de armadura. Com ele na Bag, o Digimon certo pode virar a
    /// armadura desse ovo (Digivolucao, armadura.txt). Não é gasto. Cai raramente de raids.
    /// Ícone: Resources/UI/Itens/digiegg_*.png.
    /// </summary>
    private static DefinicaoItem DigiEgg(string brasao) => new DefinicaoItem
    {
        Id = IdDigiEgg(brasao), Nome = $"Digi-Egg of {brasao}", Categoria = CategoriaItem.Especial, Peso = 0f,
        Descricao = $"Use it on your partner to Armor Digivolve right away (it isn't used up)",
        Usar = p =>
        {
            // Armor Digivolution na hora, sem esperar o tempo do estágio. O ovo não é gasto (por isso volta como
            // "falhou": a Bag só gasta o item quando o uso dá certo).
            var d = Parceiro(p); if (d == null) return null;
            var nova = Digivolucao.ArmaduraCom(d, brasao, out var motivo);
            if (nova == null) return Falhou(motivo);
            if (TelaDigivolucao.Acontecendo) return Falhou("Wait for the digivolution to finish.");
            TelaDigivolucao.Abrir(d, nova);
            return Falhou($"Digi-Armor Energize! {NomeDe(d)} armor digivolves into {nova.Name.Trim()}!");
        },
    };

    public const string Digilure = "digilure";
    public const int DigilureSegundos = 30 * 60;

    /// <summary>Segundos que faltam do Digilure ativo (0 = desligado).</summary>
    public static long DigilureRestante()
    {
        var p = PerfilJogador.Atual;
        return p == null ? 0 : System.Math.Max(0, p.digilureAte - System.DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    public static IReadOnlyList<DefinicaoItem> Todos => _todos;

    public static DefinicaoItem Buscar(string id) => _todos.Find(i => i.Id == id);

    public static Sprite Icone(string id)
    {
        var def = Buscar(id);
        return def != null ? Resources.Load<Sprite>(def.Icone ?? "UI/Itens/" + def.Id) : null;
    }

    // Nível do Tamer a partir do qual cada item forte começa a aparecer nos prêmios.
    private static readonly Dictionary<string, int> NiveisMinimos = new Dictionary<string, int>
    {
        { "medium_recovery", 5 }, { "large_recovery", 12 }, { "super_recovery", 20 }, { "double_floppy", 10 }, { "omnipotent", 25 },
        { "medium_mp", 5 }, { "large_mp", 12 }, { "protection", 6 },
        { "offense_disk", 4 }, { "defense_disk", 4 }, { "speed_disk", 4 }, { "omni_disk", 10 },
        { "s_offense_disk", 15 }, { "s_defense_disk", 15 }, { "s_speed_disk", 15 },
        { "offense_chip", 10 }, { "defense_chip", 10 }, { "brain_chip", 10 }, { "quick_chip", 10 },
        { "training_manual", 8 }, { "medicine", 3 }, { "rest_pillow", 5 },
        { "sirloin", 6 }, { "gold_acorn", 5 }, { "deluxe_mushroom", 6 }, { "chain_melon", 8 }, { "giant_meat", 3 },
    };

    /// <summary>
    /// Chance de um item aparecer para um Tamer deste nível: os fortes só a partir do nível mínimo e ficam mais
    /// comuns conforme o Tamer sobe; os básicos (sem nível mínimo) ficam um pouco mais raros.
    /// </summary>
    public static float PesoNoNivel(DefinicaoItem i, int nivel)
    {
        if (i.Peso <= 0f) return 0f;
        if (i.NivelMin > 0)
            return nivel < i.NivelMin ? 0f : i.Peso * Mathf.Min(3f, 1f + (nivel - i.NivelMin) * 0.08f);
        return i.Peso * Mathf.Max(0.4f, 1f - nivel * 0.015f);
    }

    /// <summary>Sorteia um item pela chance de cada um no nível do Tamer (prêmio de vitória e de Encrypted Data).</summary>
    public static string Sortear(System.Random rnd, int nivelTamer = 1)
    {
        var total = _todos.Sum(i => PesoNoNivel(i, nivelTamer));
        var r = rnd.NextDouble() * total;
        foreach (var i in _todos)
        {
            r -= PesoNoNivel(i, nivelTamer);
            if (r <= 0) return i.Id;
        }
        return Meat;
    }

    // ------------------------------------------------------------ Drop dos Digimon selvagens
    //
    // Quem solta cada item e a chance de drop ficam em Resources/Digimons/drops.txt (ferramenta Tools > Digimon Nexus >
    // Drops dos itens). Sem o arquivo valem as tabelas padrão abaixo.

    /// <summary>Arquivo da tabela de drops (Resources).</summary>
    public const string ArquivoDrops = "Digimons/drops";

    /// <summary>Elementos cujos Digimon soltam cada item (id → elementos).</summary>
    public static readonly Dictionary<string, List<DigimonAttribute>> ElementosDoItem = new Dictionary<string, List<DigimonAttribute>>();
    /// <summary>Espécies que soltam cada item como "item típico" (o dobro de chance).</summary>
    public static readonly Dictionary<string, List<string>> EspeciesDoItem = new Dictionary<string, List<string>>();
    /// <summary>Chance de um Digimon derrotado soltar algum item, por estágio.</summary>
    public static readonly Dictionary<DigimonStage, float> ChancePorEstagio = new Dictionary<DigimonStage, float>();

    /// <summary>Itens que cada elemento solta (ex.: Água = peixes; Planta = cogumelos e frutas; Luz = cura).</summary>
    private static readonly Dictionary<DigimonAttribute, string[]> DropPorElementoPadrao =new Dictionary<DigimonAttribute, string[]>
    {
        { DigimonAttribute.Fire, new[] { Meat, "giant_meat", "sirloin", "supercarrot", "offense_disk", "s_offense_disk", "offense_chip" } },
        { DigimonAttribute.Water, new[] { "digianchovy", "digisnapper", "digitrout", "black_trout", "digicatfish", "digiseabass", "ice_mushroom", "mp_floppy", "medium_mp", "large_mp" } },
        { DigimonAttribute.Plant, new[] { "digimushroom", "deluxe_mushroom", "happymushroom", "spiny_green", "hawk_radish", "blue_apple", "red_berry", "big_berry", "sweet_nut", "calm_berry", "chain_melon", "orange_banana", "gold_acorn" } },
        { DigimonAttribute.Electric, new[] { "speed_disk", "s_speed_disk", "quick_chip", "brain_chip", "mp_floppy", "double_floppy" } },
        { DigimonAttribute.Earth, new[] { "gold_acorn", "sweet_nut", "giant_meat", "defense_disk", "s_defense_disk", "defense_chip", "protection" } },
        { DigimonAttribute.Wind, new[] { "blue_apple", "red_berry", "orange_banana", "calm_berry", "speed_disk", "rest_pillow" } },
        { DigimonAttribute.Light, new[] { Bandage, "small_recovery", "medium_recovery", "large_recovery", "super_recovery", "medicine", "omnipotent" } },
        { DigimonAttribute.Dark, new[] { "moldy_meat", "offense_disk", "omni_disk", "brain_chip", "medicine" } },
        { DigimonAttribute.Null, new[] { Meat, Bandage, "small_recovery", "training_manual", "rest_pillow", "omni_disk" } },
        { DigimonAttribute.Steel, new[] { "defense_disk", "s_defense_disk", "defense_chip", "protection", "brain_chip", "omni_disk" } },
    };

    /// <summary>Espécies com itens próprios (somam aos do elemento).</summary>
    private static readonly Dictionary<string, string[]> DropPorEspeciePadrao =new Dictionary<string, string[]>(System.StringComparer.OrdinalIgnoreCase)
    {
        // Linha do cocô: comida estragada e penico.
        { "Numemon", new[] { "moldy_meat", "port_potty" } }, { "Sukamon", new[] { "moldy_meat", "port_potty" } },
        { "Geremon", new[] { "moldy_meat", "port_potty" } }, { "PlatinumSukamon", new[] { "port_potty", "medicine" } },
        { "GoldNumemon", new[] { "gold_acorn", "port_potty" } }, { "Nanimon", new[] { "moldy_meat", "rest_pillow" } },
        // Máquinas: chips e discos.
        { "Hagurumon", new[] { "brain_chip", "speed_disk" } }, { "Guardromon", new[] { "defense_chip", "defense_disk" } },
        { "Clockmon", new[] { "quick_chip", "speed_disk" } }, { "Andromon", new[] { "offense_chip", "defense_chip", "omni_disk" } },
        { "MetalMamemon", new[] { "offense_chip", "s_offense_disk" } }, { "HiAndromon", new[] { "brain_chip", "omni_disk" } },
        { "Machinedramon", new[] { "offense_chip", "defense_chip", "s_defense_disk" } },
        // Bichos de comida.
        { "Agumon", new[] { Meat } }, { "Greymon", new[] { Meat, "giant_meat" } }, { "Tyrannomon", new[] { "giant_meat", "sirloin" } },
        { "Gabumon", new[] { Meat } }, { "Garurumon", new[] { "giant_meat" } },
        { "Palmon", new[] { "digimushroom", "red_berry" } }, { "Togemon", new[] { "spiny_green", "big_berry" } },
        { "Woodmon", new[] { "deluxe_mushroom", "gold_acorn" } }, { "Cherrymon", new[] { "deluxe_mushroom", "chain_melon" } },
        { "Gomamon", new[] { "digianchovy" } }, { "Ikkakumon", new[] { "digitrout", "digicatfish" } }, { "Whamon", new[] { "digiseabass", "black_trout" } },
        { "Mamemon", new[] { "sweet_nut" } }, { "Monzaemon", new[] { "happymushroom", "rest_pillow" } },
        // Anjos e curandeiros: cura.
        { "Patamon", new[] { Bandage } }, { "Angemon", new[] { "medium_recovery", "medicine" } },
        { "MagnaAngemon", new[] { "large_recovery", "double_floppy" } }, { "Angewomon", new[] { "large_recovery", "medicine" } },
        { "Piximon", new[] { "medium_recovery", "training_manual" } }, { "MarineAngemon", new[] { "super_recovery", "medicine" } },
        { "Seraphimon", new[] { "omnipotent", "super_recovery" } }, { "Ophanimon", new[] { "omnipotent", "super_recovery" } },
        { "Jijimon", new[] { "training_manual", "medicine" } }, { "Leomon", new[] { "offense_disk", "training_manual" } },
    };

    private static float ChancePadrao(DigimonStage e)
    {
        switch (e)
        {
            case DigimonStage.Fresh:
            case DigimonStage.InTraining: return 0.15f;
            case DigimonStage.Rookie: return 0.2f;
            case DigimonStage.Champion:
            case DigimonStage.Armor: return 0.25f;
            case DigimonStage.Ultimate: return 0.3f;
            default: return 0.35f;
        }
    }

    private static readonly Dictionary<string, (float peso, int nivel)> _padraoDoItem = new Dictionary<string, (float peso, int nivel)>();

    /// <summary>Volta tudo para as tabelas padrão do código (sem ler o arquivo).</summary>
    public static void UsarDropsPadrao()
    {
        ElementosDoItem.Clear(); EspeciesDoItem.Clear(); ChancePorEstagio.Clear();
        foreach (var i in _todos)
        {
            if (_padraoDoItem.TryGetValue(i.Id, out var p)) { i.Peso = p.peso; i.NivelMin = p.nivel; }
            ElementosDoItem[i.Id] = DropPorElementoPadrao.Where(kv => kv.Value.Contains(i.Id)).Select(kv => kv.Key).ToList();
            EspeciesDoItem[i.Id] = DropPorEspeciePadrao.Where(kv => kv.Value.Contains(i.Id)).Select(kv => kv.Key).ToList();
        }
        foreach (DigimonStage e in System.Enum.GetValues(typeof(DigimonStage))) ChancePorEstagio[e] = ChancePadrao(e);
    }

    /// <summary>Lê a tabela de drops (padrão + o que estiver no drops.txt).</summary>
    public static void CarregarDrops()
    {
        UsarDropsPadrao();
        var texto = Resources.Load<TextAsset>(ArquivoDrops);
        if (texto != null) LerDrops(texto.text);
    }

    /// <summary>Formato: "Chance|Estagio|0.2" e "Item|id|peso|nivelMin|Fire,Water|Agumon,Gabumon" (ponto decimal).</summary>
    public static void LerDrops(string texto)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        var num = System.Globalization.NumberStyles.Float;
        foreach (var bruta in texto.Split('\n'))
        {
            var linha = bruta.Trim();
            if (linha.Length == 0 || linha.StartsWith("#")) continue;
            var c = linha.Split('|');
            if (c[0] == "Chance" && c.Length >= 3 && System.Enum.TryParse(c[1], out DigimonStage e) &&
                float.TryParse(c[2], num, ci, out var chance))
                ChancePorEstagio[e] = Mathf.Clamp01(chance);
            else if (c[0] == "Item" && c.Length >= 6)
            {
                var def = Buscar(c[1]);
                if (def == null) continue;
                if (float.TryParse(c[2], num, ci, out var peso)) def.Peso = Mathf.Max(0f, peso);
                if (int.TryParse(c[3], out var nivel)) def.NivelMin = Mathf.Max(0, nivel);
                var elementos = new List<DigimonAttribute>();
                foreach (var t in c[4].Split(','))
                    if (System.Enum.TryParse(t.Trim(), out DigimonAttribute a) && !elementos.Contains(a)) elementos.Add(a);
                ElementosDoItem[def.Id] = elementos;
                EspeciesDoItem[def.Id] = c[5].Split(',').Select(t => t.Trim()).Where(t => t.Length > 0).Distinct().ToList();
            }
        }
    }

    /// <summary>A tabela atual no formato do drops.txt.</summary>
    public static string TextoDrops()
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("# Drops dos itens. Editado em Tools > Digimon Nexus > Drops dos itens.");
        sb.AppendLine("# Chance|Estagio|chance de soltar algum item (0 a 1)");
        sb.AppendLine("# Item|id|peso (raridade; vale também nos prêmios)|nível mínimo do Tamer|elementos que soltam|espécies que soltam (2x)");
        foreach (DigimonStage e in System.Enum.GetValues(typeof(DigimonStage)))
            sb.AppendLine($"Chance|{e}|{ChanceDeDrop(e).ToString("0.###", ci)}");
        foreach (var i in _todos)
        {
            var el = ElementosDoItem.TryGetValue(i.Id, out var l1) ? l1 : new List<DigimonAttribute>();
            var es = EspeciesDoItem.TryGetValue(i.Id, out var l2) ? l2 : new List<string>();
            sb.AppendLine($"Item|{i.Id}|{i.Peso.ToString("0.###", ci)}|{i.NivelMin}|{string.Join(",", el)}|{string.Join(",", es)}");
        }
        return sb.ToString();
    }

    public static float ChanceDeDrop(DigimonStage e) => ChancePorEstagio.TryGetValue(e, out var c) ? c : ChancePadrao(e);

    /// <summary>Chance de um Digimon selvagem derrotado soltar um item (baixa; um pouco mais nos estágios altos).</summary>
    public static float ChanceDeDrop(DigimonBase inimigo) => inimigo == null ? 0.2f : ChanceDeDrop(inimigo.Stage);

    /// <summary>
    /// Itens que este Digimon pode soltar e o peso de cada um: os do elemento dele + os da espécie (o dobro, são o
    /// "item típico" dele), respeitando o nível do Tamer. Sem nenhum, usa os do elemento Neutral.
    /// </summary>
    public static List<(DefinicaoItem item, float peso)> CandidatosDeDrop(DigimonBase inimigo, int nivelTamer)
    {
        List<(DefinicaoItem item, float peso)> Montar(DigimonAttribute? elemento, string especie)
        {
            var lista = new List<(DefinicaoItem item, float peso)>();
            foreach (var i in _todos)
            {
                var doElemento = elemento.HasValue && ElementosDoItem.TryGetValue(i.Id, out var el) && el.Contains(elemento.Value);
                var daEspecie = especie != null && EspeciesDoItem.TryGetValue(i.Id, out var es) &&
                                es.Any(x => string.Equals(x, especie, System.StringComparison.OrdinalIgnoreCase));
                if (!doElemento && !daEspecie) continue;
                var peso = PesoNoNivel(i, nivelTamer) * (daEspecie ? 2f : 1f);
                if (peso > 0f) lista.Add((i, peso));
            }
            return lista;
        }
        var candidatos = inimigo != null ? Montar(inimigo.Atribute, inimigo.name) : new List<(DefinicaoItem item, float peso)>();
        return candidatos.Count > 0 ? candidatos : Montar(DigimonAttribute.Null, null);
    }

    /// <summary>
    /// Item que este Digimon solta (os do elemento dele + os da espécie), respeitando o nível do Tamer.
    /// Null = não soltou nada (a chance é baixa).
    /// </summary>
    public static string DropDe(DigimonBase inimigo, System.Random rnd, int nivelTamer)
    {
        if (rnd.NextDouble() >= ChanceDeDrop(inimigo)) return null;
        var candidatos = CandidatosDeDrop(inimigo, nivelTamer);
        var total = candidatos.Sum(x => x.peso);
        if (total <= 0f) return null;
        var r = rnd.NextDouble() * total;
        foreach (var (i, peso) in candidatos)
        {
            r -= peso;
            if (r <= 0) return i.Id;
        }
        return candidatos[candidatos.Count - 1].item.Id;
    }

    static Itens()
    {
        // Um Skill Disk para cada técnica geral (Resources/Digimons/tecnicas_gerais.txt). Só na Loja (peso 0).
        foreach (var t in Tecnica.Gerais()) _todos.Add(SkillDisk(t));
        foreach (var b in Brasoes) _todos.Add(Fragmento(b)); // fragmentos dos brasões (prêmio de raid)
        foreach (var b in Brasoes) _todos.Add(DigiEgg(b));    // Digi-Eggs da armadura (prêmio raro de raid)
        foreach (var i in _todos)
        {
            if (NiveisMinimos.TryGetValue(i.Id, out var n)) i.NivelMin = n;
            _padraoDoItem[i.Id] = (i.Peso, i.NivelMin);
        }
        CarregarDrops();
    }

    // ------------------------------------------------------------ Batalha

    /// <summary>
    /// Começo da luta: o parceiro entra com o HP que sobrou da última (salvo no Digimon) e com os itens de batalha
    /// ativados na Bag (MP, discos de ataque/defesa/velocidade, Protection).
    /// </summary>
    public static void AplicarNaBatalha(PerfilJogador p, CriaturaArena parceiro)
    {
        if (p == null || parceiro == null) return;
        float vida = 0, mp = 0, ataque = 0, defesa = 0, velocidade = 0;
        if (p.itensProximaBatalha != null)
        foreach (var id in p.itensProximaBatalha)
        {
            var d = Buscar(id);
            if (d == null || d.Categoria != CategoriaItem.Batalha) continue; // (saves antigos: Bandage ativada)
            vida += d.Vida; mp += d.Mp; ataque += d.Ataque; defesa += d.Defesa; velocidade += d.Velocidade;
        }
        parceiro.AplicarItensDeBatalha(1f + vida, 1f + mp, 1f + ataque, 1f + defesa, 1f + velocidade);
        if (p.Parceiro != null)
        {
            CuidadoDigimon.Atualizar(p.Parceiro); // o HP que voltou com o tempo
            parceiro.AjustarVidaInicial(p.Parceiro.vida);
        }
    }

    // ------------------------------------------------------------ Fábricas

    /// <summary>O que uma comida dá, em números: "Hunger +40 · Mood +10 · Energy +15 · ATK training".</summary>
    public static string EfeitosDaComida(DefinicaoItem d)
    {
        if (d == null) return "";
        var l = new List<string>();
        string S(float v) => (v > 0 ? "+" : "") + Mathf.RoundToInt(v);
        if (d.Fome != 0) l.Add($"Hunger {S(d.Fome)}");
        if (d.Humor != 0) l.Add($"Mood {S(d.Humor)}");
        if (d.Energia != 0) l.Add($"Energy {S(d.Energia)}");
        if (d.Amizade != 0) l.Add($"Friendship {S(d.Amizade)}");
        if (d.Treino.HasValue && d.PontosTreino > 0) l.Add($"{CuidadoDigimon.Sigla(d.Treino.Value)} training");
        if (d.PontosTodos > 0) l.Add("all stats training");
        return string.Join("  ·  ", l);
    }

    private static DefinicaoItem Comida(string id, string nome, string desc, float fome, float humor = 0f, float energia = 0f,
        int xp = -1, StatusTreino? treino = null, int amizade = 0, float peso = 5f, int todos = 0)
    {
        var def = new DefinicaoItem
        {
            Id = id, Nome = nome, Descricao = desc, Icone = "UI/Itens/" + id, Categoria = CategoriaItem.Comida, Peso = peso,
            Fome = fome, Humor = humor, Energia = energia, Xp = xp >= 0 ? xp : Mathf.RoundToInt(fome * 0.4f),
            Treino = treino, PontosTreino = treino.HasValue ? 2 : 0, Amizade = amizade, PontosTodos = todos
        };
        def.Usar = p =>
        {
            var d = Parceiro(p); if (d == null) return null;
            switch (CuidadoDigimon.Comer(p, d, def))
            {
                case CuidadoDigimon.ResultadoComida.Cheio: return Falhou($"{NomeDe(d)} is full.");
                case CuidadoDigimon.ResultadoComida.SemComida: return Falhou($"No {nome} left.");
            }
            var efeito = string.IsNullOrEmpty(CuidadoDigimon.UltimoEfeito) ? "" : $"\n{CuidadoDigimon.UltimoEfeito}";
            return (def.Humor < 0 ? $"{NomeDe(d)} ate the {nome}... yuck!" : $"{NomeDe(d)} ate the {nome}! Yum!") + efeito;
        };
        return def;
    }

    private static DefinicaoItem Batalha(string id, string nome, string desc, float vida = 0f, float mp = 0f, float ataque = 0f,
        float defesa = 0f, float velocidade = 0f, float peso = 3f)
    {
        var def = new DefinicaoItem
        {
            Id = id, Nome = nome, Descricao = desc, Icone = "UI/Itens/" + id, Categoria = CategoriaItem.Batalha, Peso = peso,
            Vida = vida, Mp = mp, Ataque = ataque, Defesa = defesa, Velocidade = velocidade
        };
        def.Usar = p =>
        {
            p.itensProximaBatalha ??= new List<string>();
            if (p.itensProximaBatalha.Contains(id)) return Falhou($"{nome} is already active for your next battle.");
            p.itensProximaBatalha.Add(id);
            return $"{nome} ready! {desc}.";
        };
        return def;
    }

    /// <summary>Cura fora de combate: devolve parte do HP salvo (e, alguns, curam o ferimento).</summary>
    private static DefinicaoItem Cura(string id, string nome, string desc, int hp, bool curaFerida = false, float peso = 5f)
    {
        var def = new DefinicaoItem
        {
            Id = id, Nome = nome, Descricao = desc, Icone = "UI/Itens/" + id, Categoria = CategoriaItem.Cura, Peso = peso
        };
        def.Usar = p =>
        {
            var d = Parceiro(p); if (d == null) return null;
            var cheio = CuidadoDigimon.HpAtual(d) >= CuidadoDigimon.HpMaximo(d);
            if (cheio && !(curaFerida && d.ferido))
                return Falhou(curaFerida ? $"{NomeDe(d)} is healthy and has full HP." : $"{NomeDe(d)}'s HP is already full.");
            var curou = curaFerida && CuidadoDigimon.Curar(d);
            var ganho = CuidadoDigimon.RecuperarHp(d, hp);
            var hpTexto = ganho > 0 ? $"+{ganho} HP ({CuidadoDigimon.HpAtual(d)}/{CuidadoDigimon.HpMaximo(d)})" : "";
            if (curou) return $"{NomeDe(d)}'s wounds are healed! {hpTexto}".Trim();
            return $"{NomeDe(d)} recovered! {hpTexto}";
        };
        return def;
    }

    private static DefinicaoItem Chip(string id, string nome, StatusTreino status)
    {
        var def = new DefinicaoItem
        {
            Id = id, Nome = nome, Descricao = $"{CuidadoDigimon.Sigla(status)} grows (permanent)", Icone = "UI/Itens/" + id,
            Categoria = CategoriaItem.Chip, Peso = 0.8f
        };
        def.Usar = p =>
        {
            var d = Parceiro(p); if (d == null) return null;
            var ganho = CuidadoDigimon.SomarTreino(d, status, 5);
            if (ganho == 0) return Falhou($"{NomeDe(d)}'s {CuidadoDigimon.Sigla(status)} is at the limit of this stage. Digivolve to grow more.");
            return $"{NomeDe(d)}'s {CuidadoDigimon.Sigla(status)} +{ganho}!";
        };
        return def;
    }

    /// <summary>Prefixo do id dos Skill Disks ("skill_" + nome da técnica sem espaços).</summary>
    public const string PrefixoSkill = "skill_";

    /// <summary>Id do Skill Disk de uma técnica (ex.: "Burst Flame" → "skill_burst_flame").</summary>
    public static string IdSkill(string tecnica) =>
        PrefixoSkill + new string(tecnica.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());

    /// <summary>
    /// Skill Disk: ensina uma técnica geral ao parceiro, se ele for do elemento dela (ou ela for neutra) e já estiver
    /// no estágio mínimo. Ela entra na lista de técnicas (e é equipada se houver espaço).
    /// </summary>
    private static DefinicaoItem SkillDisk(Tecnica t)
    {
        var nome = t.Nome;
        var elemento = t.ElementoLivre ? "Any element" : $"{t.Atributo} only";
        var estagio = t.EstagioMin == DigimonStage.InTraining ? "In-Training" : t.EstagioMin.ToString();
        var def = new DefinicaoItem
        {
            Id = IdSkill(nome), Nome = $"{nome} Disk", Categoria = CategoriaItem.Skill, Peso = 0f,
            Icone = "UI/Itens/" + (t.Tipo == TipoTecnica.Suporte ? "double_floppy" : "mp_floppy"),
            Descricao = $"Teaches {nome}. {elemento}, {estagio}+",
        };
        def.Usar = p =>
        {
            var d = Parceiro(p); if (d == null) return null;
            var f = d.Ficha;
            if (f == null) return Falhou("Your partner can't learn moves right now.");
            if (!t.ElementoServe(f))
                return Falhou($"{NomeDe(d)} can't learn {nome}: only {t.Atributo} Digimon can.");
            if (f.Stage < t.EstagioMin)
                return Falhou($"{NomeDe(d)} must be {estagio} or higher to learn {nome}.");
            TecnicasDigimon.Garantir(d);
            if (!TecnicasDigimon.Aprender(d, nome)) return Falhou($"{NomeDe(d)} already knows {nome}.");
            return TecnicasDigimon.Equipada(d, nome)
                ? $"{NomeDe(d)} learned {nome}! It's equipped."
                : $"{NomeDe(d)} learned {nome}! Equip it in Profile > Moves.";
        };
        return def;
    }

    private static DigimonSalvo Parceiro(PerfilJogador p)
    {
        var d = p.Parceiro;
        if (d == null) Motivo = "You don't have a partner yet.";
        return d;
    }

    private static string NomeDe(DigimonSalvo d) => d.Ficha != null ? d.Ficha.Name.Trim() : d.especie;

    private static string Falhou(string motivo)
    {
        Motivo = motivo;
        return null;
    }
}
