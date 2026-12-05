using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

// ------------------------------------------------------------ Formato de um evento (JSON)

/// <summary>Um evento, como fica no Firestore (eventos/{id}, campo "json") e na ferramenta Tools/Digimon Nexus/Eventos.</summary>
[Serializable]
public class EventoConfig
{
    public string id = "";
    public string titulo = "";
    public string descricao = "";
    /// <summary>Início e fim no horário do celular, "yyyy-MM-dd HH:mm" (o fim não conta).</summary>
    public string inicio = "";
    public string fim = "";
    /// <summary>Multiplicadores (1 = normal): EXP do Tamer, bits, crescimento do parceiro nas vitórias.</summary>
    public float xp = 1f, bits = 1f, crescimento = 1f;
    /// <summary>Espécies ou elementos que aparecem mais no mapa.</summary>
    public SpawnEvento[] spawn = new SpawnEvento[0];
    /// <summary>Chefes de raid do evento (aparecem no lugar do sorteio normal em parte das raids).</summary>
    public string[] chefesRaid = new string[0];
    /// <summary>Quanto dos ninhos com raid usa um chefe do evento (0 a 1).</summary>
    public float fracaoChefes = 0.6f;
    /// <summary>Multiplicador da chance de um ponto ter raid (1 = normal).</summary>
    public float chanceRaid = 1f;
    public MissaoEvento[] missoes = new MissaoEvento[0];

    public bool Ativo(DateTime agora) => DataDe(inicio) is DateTime a && DataDe(fim) is DateTime b && agora >= a && agora < b;

    public static DateTime? DataDe(string s) =>
        DateTime.TryParseExact((s ?? "").Trim(), new[] { "yyyy-MM-dd HH:mm", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : (DateTime?)null;
}

[Serializable]
public class SpawnEvento
{
    /// <summary>Nome da espécie ("Agumon") ou de um elemento ("Fire", "Water", "Steel"...).</summary>
    public string alvo = "";
    public float mult = 3f;
}

[Serializable]
public class MissaoEvento
{
    public string id = "";
    public string titulo = "";
    /// <summary>Um <see cref="TipoMissao"/> (ex.: "VencerBatalhas", "CapturarEspecie", "AndarMetros").</summary>
    public string tipo = "VencerBatalhas";
    public int meta = 1;
    public string especie = "", atributo = "", tipoDigimon = "", habitat = "", item = "";
    public int xp, bits;
    public ItemEvento[] itens = new ItemEvento[0];
}

[Serializable]
public class ItemEvento
{
    public string id = "";
    public int qtd = 1;
}

[Serializable]
public class ListaEventos
{
    public EventoConfig[] eventos = new EventoConfig[0];
}

/// <summary>
/// Eventos ao vivo, vindos do Firestore (coleção "eventos": um documento por evento, com o JSON dele no campo "json").
/// Mudam o jogo sem build nova enquanto estão no ar:
/// - spawn: espécies/elementos aparecem mais no mapa (_DigimonGOP);
/// - bônus: EXP do Tamer, bits das batalhas/raids e crescimento do parceiro nas vitórias;
/// - raids: chefes do evento e mais ninhos com raid (Raids; iguais para todos, porque todos leem o mesmo evento);
/// - missões do evento com recompensas (aba Special das missões).
/// Lê ao abrir o jogo e a cada 10 minutos; guarda a última lista no celular para funcionar offline.
/// No editor, a ferramenta Tools/Digimon Nexus/Eventos pode ligar um arquivo de teste (Assets/Eventos/eventos.json).
/// </summary>
public static class EventosJogo
{
    private const string ChaveCache = "eventos_cache";
    private const float Intervalo = 10f * 60f;
    public const string CaminhoTeste = "Assets/Eventos/eventos.json";
    public const string PrefTeste = "DigimonNexus.EventosTeste";

    private static List<EventoConfig> _todos = new List<EventoConfig>();
    private static readonly HashSet<string> _anunciados = new HashSet<string>();

    /// <summary>Avisa quando a lista de eventos muda (a tela de missões e o mapa se atualizam).</summary>
    public static event Action Mudou;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        CarregarCache();
#if UNITY_EDITOR
        if (UnityEditor.EditorPrefs.GetBool(PrefTeste, false) && System.IO.File.Exists(CaminhoTeste))
        {
            Definir(Ler(System.IO.File.ReadAllText(CaminhoTeste)), false);
            Debug.Log($"[Eventos] Usando o arquivo de teste {CaminhoTeste} ({_todos.Count} eventos).");
        }
        else
#endif
            Rede.Rodar(Vigiar());
        SceneManager.sceneLoaded += (cena, _) => { if (cena.name == Cenas.Mapa) Rede.Rodar(Anunciar()); };
    }

    // ------------------------------------------------------------ Leitura

    private static IEnumerator Vigiar()
    {
        while (true)
        {
            while (!Rede.Online) yield return new WaitForSecondsRealtime(5f);
            var ler = Rede.Banco.Collection("eventos").GetSnapshotAsync();
            string erro = null;
            yield return Rede.Esperar(ler, e => erro = e);
            if (erro == null && ler.Result != null)
            {
                var lista = new List<EventoConfig>();
                foreach (var doc in ler.Result.Documents)
                {
                    var json = Rede.Ler<string>(doc, "json", null);
                    var e = LerUm(json);
                    if (e == null) continue;
                    if (string.IsNullOrEmpty(e.id)) e.id = doc.Id;
                    lista.Add(e);
                }
                Definir(lista, true);
            }
            yield return new WaitForSecondsRealtime(Intervalo);
        }
    }

    public static EventoConfig LerUm(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonUtility.FromJson<EventoConfig>(json); }
        catch (Exception ex) { Debug.LogWarning("[Eventos] JSON inválido: " + ex.Message); return null; }
    }

    public static List<EventoConfig> Ler(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<EventoConfig>();
        try
        {
            var l = JsonUtility.FromJson<ListaEventos>(json);
            return l?.eventos != null ? l.eventos.Where(e => e != null).ToList() : new List<EventoConfig>();
        }
        catch (Exception ex) { Debug.LogWarning("[Eventos] JSON inválido: " + ex.Message); return new List<EventoConfig>(); }
    }

    private static void CarregarCache()
    {
        try { _todos = Ler(PlayerPrefs.GetString(ChaveCache, "")); }
        catch { _todos = new List<EventoConfig>(); }
    }

    private static void Definir(List<EventoConfig> lista, bool guardar)
    {
        _todos = lista ?? new List<EventoConfig>();
        _especiais = null;
        if (guardar)
        {
            PlayerPrefs.SetString(ChaveCache, JsonUtility.ToJson(new ListaEventos { eventos = _todos.ToArray() }));
            PlayerPrefs.Save();
        }
        Mudou?.Invoke();
    }

    // ------------------------------------------------------------ Consultas

    /// <summary>Os eventos no ar agora (pelo relógio do celular).</summary>
    public static List<EventoConfig> Ativos()
    {
        var agora = DateTime.Now;
        return _todos.Where(e => e != null && e.Ativo(agora)).ToList();
    }

    private static float Produto(Func<EventoConfig, float> campo)
    {
        var m = 1f;
        foreach (var e in Ativos()) m *= Mathf.Clamp(campo(e) <= 0f ? 1f : campo(e), 0.1f, 10f);
        return Mathf.Clamp(m, 0.1f, 10f);
    }

    public static float MultXp => Produto(e => e.xp);
    public static float MultBits => Produto(e => e.bits);
    public static float MultCrescimento => Produto(e => e.crescimento);
    public static float MultChanceRaid => Produto(e => e.chanceRaid);

    /// <summary>Quanto mais esta espécie aparece no mapa agora (pela espécie ou pelo elemento dela). 1 = normal.</summary>
    public static float MultSpawn(DigimonBase f)
    {
        if (f == null) return 1f;
        var nome = CatalogoDigimon.Normalizar(f.name);
        var elemento = f.Atribute.ToString();
        var m = 1f;
        foreach (var e in Ativos())
        {
            if (e.spawn == null) continue;
            foreach (var s in e.spawn)
            {
                if (s == null || string.IsNullOrWhiteSpace(s.alvo)) continue;
                var alvo = s.alvo.Trim();
                var bate = CatalogoDigimon.Normalizar(alvo) == nome || string.Equals(alvo, elemento, StringComparison.OrdinalIgnoreCase)
                           || (string.Equals(alvo, "Neutral", StringComparison.OrdinalIgnoreCase) && f.Atribute == DigimonAttribute.Null);
                if (bate) m = Mathf.Max(m, Mathf.Clamp(s.mult, 0f, 50f));
            }
        }
        return m;
    }

    /// <summary>Os chefes de raid dos eventos no ar (só os que existem e estão disponíveis), e quanto das raids usa eles.</summary>
    public static (List<DigimonBase> chefes, float fracao) ChefesRaid()
    {
        var lista = new List<DigimonBase>();
        var fracao = 0f;
        foreach (var e in Ativos())
        {
            if (e.chefesRaid == null || e.chefesRaid.Length == 0) continue;
            fracao = Mathf.Max(fracao, Mathf.Clamp01(e.fracaoChefes));
            foreach (var n in e.chefesRaid)
            {
                var f = CatalogoDigimon.Buscar(n);
                if (f != null && CatalogoDigimon.Disponivel(f) && !lista.Contains(f)) lista.Add(f);
            }
        }
        return (lista, lista.Count > 0 ? fracao : 0f);
    }

    // ------------------------------------------------------------ Missões (viram EventoEspecial da tela de missões)

    private static List<EventoEspecial> _especiais;

    /// <summary>Os eventos no ar que têm missões, no formato da tela de missões (progresso salvo por "evento/missão").</summary>
    public static List<EventoEspecial> ComoEspeciais()
    {
        if (_especiais == null)
        {
            _especiais = new List<EventoEspecial>();
            foreach (var e in _todos)
            {
                if (e?.missoes == null || e.missoes.Length == 0) continue;
                var ini = EventoConfig.DataDe(e.inicio);
                var fim = EventoConfig.DataDe(e.fim);
                if (ini == null || fim == null) continue;
                _especiais.Add(new EventoEspecial
                {
                    Id = "ev_" + e.id,
                    Titulo = e.titulo,
                    Descricao = e.descricao,
                    Inicio = ini.Value,
                    Fim = fim.Value.AddDays(-1), // EventoEspecial conta o dia do fim inteiro
                    Missoes = e.missoes.Where(m => m != null).Select(Converter).ToArray(),
                });
            }
        }
        var agora = DateTime.Now;
        return _especiais.Where(x => _todos.Any(e => "ev_" + e.id == x.Id && e.Ativo(agora))).ToList();
    }

    private static DefinicaoMissao Converter(MissaoEvento m)
    {
        var d = new DefinicaoMissao
        {
            Id = string.IsNullOrEmpty(m.id) ? m.titulo : m.id,
            Titulo = m.titulo,
            Meta = Mathf.Max(1, m.meta),
            Especie = string.IsNullOrEmpty(m.especie) ? null : m.especie,
            Item = string.IsNullOrEmpty(m.item) ? null : m.item,
            RecompensaXp = Mathf.Max(0, m.xp),
            RecompensaBits = Mathf.Max(0, m.bits),
            RecompensaItens = (m.itens ?? new ItemEvento[0]).Where(i => i != null && !string.IsNullOrEmpty(i.id))
                .Select(i => new RecompensaItem(i.id, Mathf.Max(1, i.qtd))).ToArray(),
        };
        if (Enum.TryParse(m.tipo, true, out TipoMissao tipo)) d.Tipo = tipo;
        if (Enum.TryParse(m.atributo, true, out DigimonAttribute atr)) d.Atributo = atr;
        if (Enum.TryParse(m.tipoDigimon, true, out DigimonType td)) d.TipoDigimon = td;
        if (Enum.TryParse(m.habitat, true, out HabitatDigimon hab)) d.Habitat = hab;
        return d;
    }

    // ------------------------------------------------------------ Aviso no mapa

    /// <summary>Ao entrar no mapa: avisa os eventos no ar (cada um uma vez por sessão).</summary>
    private static IEnumerator Anunciar()
    {
        yield return new WaitForSecondsRealtime(2.5f);
        while (Dialogo.Aberto) yield return new WaitForSecondsRealtime(1f);
        foreach (var e in Ativos())
        {
            if (!_anunciados.Add(e.id)) continue;
            AvisoNaTela.Mostrar($"Event: {e.titulo}" + (string.IsNullOrEmpty(e.descricao) ? "" : $" — {e.descricao}"));
            yield return new WaitForSecondsRealtime(3.5f);
        }
    }

    /// <summary>Texto curto dos bônus de um evento (ex.: "2x EXP · 1.5x bits · Agumon 3x").</summary>
    public static string ResumoBonus(EventoConfig e)
    {
        var partes = new List<string>();
        if (e.xp > 1.001f) partes.Add($"{e.xp:0.#}x EXP");
        if (e.bits > 1.001f) partes.Add($"{e.bits:0.#}x bits");
        if (e.crescimento > 1.001f) partes.Add($"{e.crescimento:0.#}x growth");
        if (e.spawn != null) foreach (var s in e.spawn) if (s != null && !string.IsNullOrEmpty(s.alvo)) partes.Add($"{s.alvo} {s.mult:0.#}x");
        if (e.chefesRaid != null && e.chefesRaid.Length > 0) partes.Add("Raid: " + string.Join(", ", e.chefesRaid));
        if (e.chanceRaid > 1.001f) partes.Add($"{e.chanceRaid:0.#}x raids");
        return string.Join("  ·  ", partes);
    }
}
