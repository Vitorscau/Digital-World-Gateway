using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Dados de cada espécie tirados do Digimon Story: Time Stranger (Resources/Digimons/dados_ts.txt, gerado pelo
/// editor a partir do Game8): tipo ("Machine", "Dragon"...), personalidade e as afinidades com cada elemento.
///
/// Como no Time Stranger, o dano de um elemento depende da ESPÉCIE de quem leva (não do elemento dela):
/// fraco (x1,5), muito fraco (x2), resiste (x0,5) ou imune (x0). Espécie sem dados usa a tabela antiga de
/// elementos (CalculoDano.VantagemAtributo).
/// Formato: chave|nome no TS|tipo|personalidade|Fire:W,Water:R,... (W fraco, V muito fraco, R resiste, I imune).
/// </summary>
public static class DadosTS
{
    public const float Fraco = 1.5f, MuitoFraco = 2f, Resiste = 0.5f, Imune = 0f;

    public class Especie
    {
        public string NomeTS, Tipo, Personalidade;
        public readonly Dictionary<DigimonAttribute, char> Afinidade = new Dictionary<DigimonAttribute, char>();
    }

    private static Dictionary<string, Especie> _porChave;

    public static Especie De(DigimonBase f)
    {
        if (f == null) return null;
        if (_porChave == null) Carregar();
        return _porChave.TryGetValue(CatalogoDigimon.Normalizar(f.name), out var e) ? e : null;
    }

    /// <summary>Multiplicador do dano de <paramref name="elemento"/> nesta espécie (null = sem dados do TS).</summary>
    public static float? Multiplicador(DigimonBase defensor, DigimonAttribute elemento)
    {
        var e = De(defensor);
        if (e == null) return null;
        if (!e.Afinidade.TryGetValue(elemento, out var c)) return 1f;
        switch (c)
        {
            case 'W': return Fraco;
            case 'V': return MuitoFraco;
            case 'R': return Resiste;
            case 'I': return Imune;
            default: return 1f;
        }
    }

    /// <summary>Texto das afinidades (ex.: "Weak: Water, Electric · Resists: Fire, Steel").</summary>
    public static string Resumo(DigimonBase f)
    {
        var e = De(f);
        if (e == null) return null;
        var grupos = new[] { ('V', "Very weak"), ('W', "Weak"), ('R', "Resists"), ('I', "Immune") };
        var partes = new List<string>();
        foreach (var (c, nome) in grupos)
        {
            var lista = new List<string>();
            foreach (var kv in e.Afinidade) if (kv.Value == c) lista.Add(kv.Key.ToString());
            if (lista.Count > 0) partes.Add($"{nome}: {string.Join(", ", lista)}");
        }
        return string.Join("  ·  ", partes);
    }

    /// <summary>
    /// Nome da personalidade como no Time Stranger: a da espécie (dados_ts) ou, para quem não existe no TS, o nome do
    /// TS que corresponde ao jeito de lutar dele na arena (a personalidade continua influenciando a IA).
    /// </summary>
    public static string NomePersonalidade(DigimonBase f)
    {
        var e = De(f);
        if (e != null && !string.IsNullOrEmpty(e.Personalidade)) return e.Personalidade;
        switch (f != null ? f.Personalities : DigimonPersonalities.Fighter)
        {
            case DigimonPersonalities.Durable: return "Devoted";
            case DigimonPersonalities.Lively: return "Zealous";
            case DigimonPersonalities.Defender: return "Tolerant";
            case DigimonPersonalities.Brainy: return "Strategic";
            case DigimonPersonalities.Nimble: return "Opportunistic";
            case DigimonPersonalities.Builder: return "Sociable";
            case DigimonPersonalities.Searcher: return "Sly";
            default: return "Reckless";
        }
    }

    // ------------------------------------------------------------ Bônus de status da personalidade

    /// <summary>
    /// Bônus de status de cada personalidade, como no Time Stranger (16 personalidades em 4 grupos: Philanthropy,
    /// Valor, Wisdom e Amicability; fonte: PCGamesN). No TS é um bônus fixo por nível (+2 a +4 pontos); aqui não há
    /// nível, então cada ponto vira <see cref="PorPonto"/> no valor da luta e no teto do estágio (+4 = +12%).
    /// Índices como em StatusEspecie.Status: HP 0, SP 1, ATK 2, DEF 3, INT 4, SPD 5, SPI 6.
    /// </summary>
    private const float PorPonto = 0.03f;

    private static readonly Dictionary<string, (int s, int pontos)[]> BonusPorPersonalidade = new Dictionary<string, (int, int)[]>
    {
        // Philanthropy
        { "Adoring", new[] { (6, 4), (3, 2) } },        // SPI +4, DEF +2
        { "Devoted", new[] { (6, 3), (4, 3) } },        // SPI +3, INT +3
        { "Tolerant", new[] { (6, 3), (1, 4) } },       // SPI +3, SP +4
        { "Overprotective", new[] { (0, 4), (6, 3) } }, // HP +4, SPI +3
        // Valor
        { "Zealous", new[] { (2, 3), (5, 3) } },        // ATK +3, SPD +3
        { "Brave", new[] { (2, 3), (1, 2) } },          // ATK +3, SP +2
        { "Reckless", new[] { (2, 2), (0, 4) } },       // ATK +2, HP +4
        { "Daring", new[] { (2, 2), (3, 3) } },         // ATK +2, DEF +3
        // Wisdom
        { "Enlightened", new[] { (4, 2), (1, 4) } },    // INT +2, SP +4
        { "Sly", new[] { (4, 2), (0, 4) } },            // INT +2, HP +4
        { "Astute", new[] { (4, 3), (5, 2) } },         // INT +3, SPD +2
        { "Strategic", new[] { (4, 2), (6, 3) } },      // INT +2, SPI +3
        // Amicability
        { "Opportunistic", new[] { (3, 3), (6, 3) } },  // DEF +3, SPI +3
        { "Friendly", new[] { (3, 3), (2, 3) } },       // DEF +3, ATK +3
        { "Sociable", new[] { (3, 3), (1, 4) } },       // DEF +3, SP +4
        { "Compassionate", new[] { (3, 4), (0, 2) } },  // DEF +4, HP +2
    };

    private static readonly string[] SiglaStatus = { "HP", "SP", "ATK", "DEF", "INT", "SPD", "SPI" };
    private static readonly Dictionary<DigimonBase, float[]> _bonusCache = new Dictionary<DigimonBase, float[]>();

    /// <summary>Multiplicador do status <paramref name="s"/> pela personalidade da espécie (1 = sem bônus).</summary>
    public static float BonusPersonalidade(DigimonBase f, int s)
    {
        if (f == null || s < 0 || s >= SiglaStatus.Length) return 1f;
        if (!_bonusCache.TryGetValue(f, out var m))
        {
            m = new float[SiglaStatus.Length];
            for (var i = 0; i < m.Length; i++) m[i] = 1f;
            if (BonusPorPersonalidade.TryGetValue(NomePersonalidade(f), out var lista))
                foreach (var (st, pontos) in lista) m[st] += pontos * PorPonto;
            _bonusCache[f] = m;
        }
        return m[s];
    }

    /// <summary>Texto curto do bônus (ex.: "INT +6%  SP +12%").</summary>
    public static string TextoBonus(DigimonBase f) =>
        f != null && BonusPorPersonalidade.TryGetValue(NomePersonalidade(f), out var lista)
            ? string.Join("  ", System.Linq.Enumerable.Select(lista, x => $"{SiglaStatus[x.s]} +{Mathf.RoundToInt(x.pontos * PorPonto * 100f)}%"))
            : "";

    public static void Recarregar() { _porChave = null; _bonusCache.Clear(); }

    private static void Carregar()
    {
        _porChave = new Dictionary<string, Especie>();
        var texto = Resources.Load<TextAsset>("Digimons/dados_ts");
        if (texto == null) return;
        foreach (var linha in texto.text.Split('\n'))
        {
            var l = linha.Trim();
            if (l.Length == 0 || l.StartsWith("#")) continue;
            var c = l.Split('|');
            if (c.Length < 5) continue;
            var e = new Especie { NomeTS = c[1], Tipo = c[2], Personalidade = c[3] };
            foreach (var par in c[4].Split(','))
            {
                var kv = par.Split(':');
                if (kv.Length != 2 || kv[1].Length == 0) continue;
                if (!ElementoTS(kv[0], out var a)) continue;
                e.Afinidade[a] = char.ToUpperInvariant(kv[1][0]);
            }
            _porChave[CatalogoDigimon.Normalizar(c[0])] = e;
        }
    }

    /// <summary>Nome do elemento no Time Stranger → o nosso (Ice não existe aqui: fica de fora).</summary>
    public static bool ElementoTS(string s, out DigimonAttribute a)
    {
        switch (s.Trim().ToLowerInvariant())
        {
            case "fire": a = DigimonAttribute.Fire; return true;
            case "water": a = DigimonAttribute.Water; return true;
            case "plant": a = DigimonAttribute.Plant; return true;
            case "elec": case "electric": a = DigimonAttribute.Electric; return true;
            case "earth": a = DigimonAttribute.Earth; return true;
            case "wind": a = DigimonAttribute.Wind; return true;
            case "light": a = DigimonAttribute.Light; return true;
            case "dark": a = DigimonAttribute.Dark; return true;
            case "steel": case "metal": a = DigimonAttribute.Steel; return true;
            case "null": case "neutral": a = DigimonAttribute.Null; return true;
            default: a = DigimonAttribute.Null; return false;
        }
    }
}
