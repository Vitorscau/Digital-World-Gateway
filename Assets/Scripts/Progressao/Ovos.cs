using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public class OvoSalvo
{
    public string id;
    public int km;            // 2, 5 ou 10
    public string tipo;       // Fresh do Digitama (aparência do ovo e quem nasce)
    public string incubadora; // id da incubadora onde está ("" = guardado)
    public float metros;      // metros andados desde que entrou na incubadora
    public long ganhoEm;      // quando foi coletado (Unix)
}

[Serializable]
public class IncubadoraSalva
{
    public string id;
    public int usos;          // usos que restam (-1 = infinita)
}

/// <summary>
/// Ovos (estilo Pokémon GO): saem de Encrypted Data, raids e da recompensa diária; vão para uma incubadora e
/// chocam depois de andar 2, 5 ou 10 km. Quanto maior a distância, mais raro o Digimon.
/// - Incubadora infinita (sempre tem uma) + incubadoras de 3 usos (item "incubator").
/// - Cabem <see cref="Maximo"/> ovos guardados.
/// - Ao chocar, o bebê (Fresh) entra no Storage (a HUD do mapa mostra a tela de nascimento).
/// </summary>
public static class Ovos
{
    public const int Maximo = 9;
    public const string Infinita = "infinita";
    public const string ItemIncubadora = "incubator";
    public const int UsosIncubadora = 3;

    /// <summary>Quem pode nascer de cada distância (os Fresh dos Digitama).</summary>
    private static readonly Dictionary<int, string[]> Pools = new Dictionary<int, string[]>
    {
        { 2, new[] { "Botamon", "Punimon", "Poyomon", "Pichimon", "Yuramon", "Jyarimon" } },
        { 5, new[] { "Pabumon", "Kuramon", "Conomon", "Zerimon", "YukimiBotamon", "Botamon", "Punimon", "Choromon" } },
        { 10, new[] { "Dodomon", "Chibomon", "Zerimon", "YukimiBotamon", "Conomon" } },
    };

    public static readonly int[] Distancias = { 2, 5, 10 };

    public static Color CorDaDistancia(int km) =>
        km >= 10 ? new Color(0.72f, 0.4f, 1f) : km >= 5 ? new Color(1f, 0.62f, 0.25f) : new Color(0.45f, 0.9f, 0.4f);

    public static Digitamas.Tipo TipoDe(OvoSalvo o) =>
        Array.Find(Digitamas.Tipos, t => string.Equals(t.Fresh, o?.tipo, StringComparison.OrdinalIgnoreCase)) ?? Digitamas.Tipos[0];

    /// <summary>Garante a incubadora infinita (saves antigos e jogos novos).</summary>
    public static void Garantir(PerfilJogador p)
    {
        p.ovos ??= new List<OvoSalvo>();
        p.incubadoras ??= new List<IncubadoraSalva>();
        if (!p.incubadoras.Exists(i => i.id == Infinita)) p.incubadoras.Insert(0, new IncubadoraSalva { id = Infinita, usos = -1 });
    }

    // ------------------------------------------------------------ Ganhar

    /// <summary>Sorteia a distância: 2 km comum, 5 km às vezes, 10 km raro.</summary>
    public static int SortearKm(System.Random rnd, double bonusRaro = 0)
    {
        var r = rnd.NextDouble();
        if (r < 0.1 + bonusRaro) return 10;
        if (r < 0.45 + bonusRaro) return 5;
        return 2;
    }

    /// <summary>Dá um ovo ao jogador (se couber). Retorna o ovo ou null se a bolsa de ovos estiver cheia.</summary>
    public static OvoSalvo Ganhar(PerfilJogador p, int km, System.Random rnd = null)
    {
        Garantir(p);
        if (p.ovos.Count >= Maximo) return null;
        rnd ??= new System.Random();
        var pool = Pools[Distancias.Contains(km) ? km : 2]
            .Where(f => CatalogoDigimon.Disponivel(f)).ToArray();
        if (pool.Length == 0) pool = Digitamas.Todos.Select(t => t.Fresh).ToArray();
        var ovo = new OvoSalvo
        {
            id = Guid.NewGuid().ToString("N").Substring(0, 10),
            km = km,
            tipo = pool[rnd.Next(pool.Length)],
            incubadora = "",
            ganhoEm = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        };
        p.ovos.Add(ovo);
        return ovo;
    }

    // ------------------------------------------------------------ Incubar

    public static bool Livre(PerfilJogador p, IncubadoraSalva inc) => !p.ovos.Exists(o => o.incubadora == inc.id);

    /// <summary>Põe o ovo numa incubadora livre (a infinita primeiro). Retorna a mensagem para mostrar.</summary>
    public static string Incubar(PerfilJogador p, OvoSalvo ovo)
    {
        Garantir(p);
        if (!string.IsNullOrEmpty(ovo.incubadora)) return "This egg is already incubating.";
        var inc = p.incubadoras.FirstOrDefault(i => Livre(p, i));
        if (inc == null)
        {
            if (p.GastarItem(ItemIncubadora))
            {
                inc = new IncubadoraSalva { id = "inc_" + Guid.NewGuid().ToString("N").Substring(0, 6), usos = UsosIncubadora };
                p.incubadoras.Add(inc);
            }
            else return "No free incubator. Find Incubators in Encrypted Data!";
        }
        ovo.incubadora = inc.id;
        ovo.metros = 0f;
        p.Salvar();
        return inc.usos < 0 ? $"Incubating! Walk {ovo.km} km to hatch it." : $"Incubating! (Incubator: {inc.usos} uses left)";
    }

    // ------------------------------------------------------------ Andar e chocar

    /// <summary>Soma os metros andados nos ovos das incubadoras (chamado com a caminhada do mapa).</summary>
    public static void Andar(PerfilJogador p, float metros)
    {
        if (p?.ovos == null || metros <= 0f) return;
        foreach (var o in p.ovos)
            if (!string.IsNullOrEmpty(o.incubadora)) o.metros = Mathf.Min(o.km * 1000f, o.metros + metros);
    }

    public static bool Pronto(OvoSalvo o) => !string.IsNullOrEmpty(o.incubadora) && o.metros >= o.km * 1000f;

    public static OvoSalvo ProximoPronto(PerfilJogador p) => p?.ovos?.FirstOrDefault(Pronto);

    /// <summary>Choca o ovo: o bebê entra no Storage, a incubadora gasta um uso. Retorna o Digimon novo.</summary>
    public static DigimonSalvo Chocar(PerfilJogador p, OvoSalvo o)
    {
        if (o == null || !p.ovos.Contains(o)) return null;
        var inc = p.incubadoras.Find(i => i.id == o.incubadora);
        if (inc != null && inc.usos > 0 && --inc.usos <= 0) p.incubadoras.Remove(inc);
        p.ovos.Remove(o);
        var d = p.AdicionarNaColecao(o.tipo, 1);
        p.ovosChocados++;
        // Bebês de 10 km já nascem mais apegados.
        if (o.km >= 10) CuidadoDigimon.Amizade(d, 5);
        else if (o.km >= 5) CuidadoDigimon.Amizade(d, 2);
        p.GanharXp(PerfilJogador.XpTamer(o.km * 100));
        p.Salvar();
        return d;
    }

    // ------------------------------------------------------------ Foto do ovo (para a interface)

    private static readonly Dictionary<string, RenderTexture> _fotos = new Dictionary<string, RenderTexture>();

    /// <summary>Foto 3D do Digitama (renderizada uma vez por tipo, fundo transparente).</summary>
    public static Texture Foto(string tipo)
    {
        if (_fotos.TryGetValue(tipo ?? "", out var rt) && rt != null && rt.IsCreated()) return rt;
        var t = Array.Find(Digitamas.Tipos, x => x.Fresh == tipo) ?? Digitamas.Tipos[0];
        const int camada = 31;
        var raiz = new GameObject("FotoOvo");
        raiz.transform.position = new Vector3(0f, -6000f, 0f);
        var ovo = Digitamas.Criar(t, raiz.transform);
        foreach (var tr in raiz.GetComponentsInChildren<Transform>()) tr.gameObject.layer = camada;
        var cam = new GameObject("CamOvo").AddComponent<Camera>();
        cam.transform.SetParent(raiz.transform, false);
        cam.transform.localPosition = new Vector3(0f, Digitamas.Altura * 0.55f, -3.1f);
        cam.transform.LookAt(raiz.transform.position + Vector3.up * Digitamas.Altura * 0.5f);
        cam.fieldOfView = 30f;
        cam.cullingMask = 1 << camada;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0, 0, 0, 0);
        var luz = new GameObject("LuzOvo").AddComponent<Light>();
        luz.transform.SetParent(raiz.transform, false);
        luz.type = LightType.Directional;
        luz.transform.rotation = Quaternion.Euler(35f, -30f, 0f);
        luz.cullingMask = 1 << camada;
        rt = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32) { name = "FotoOvo_" + t.Fresh };
        rt.Create();
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(raiz); // já: senão o próximo ovo sai na mesma foto
        _fotos[tipo ?? ""] = rt;
        return rt;
    }
}
