using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Efeitos prontos (VFX dos pacotes Cartoon FX Remaster, Hovl Magic Effects e Eric VFX) usados nos ataques.
/// O asset fica em Resources/VFX/VfxBatalha (criado por Tools/Digimon Nexus/VFX de batalha) e liga cada chave
/// ("impacto_Fire", "explosao", "corte"...) a um prefab e uma escala. Dá para trocar os prefabs e ajustar as
/// escalas no Inspector. Chave sem prefab: nada acontece (fica só o efeito desenhado por código).
/// </summary>
[CreateAssetMenu(menuName = "Digimon Nexus/VFX de batalha")]
public class VfxBatalha : ScriptableObject
{
    [Serializable]
    public class Item
    {
        public string Chave;
        public GameObject Prefab;
        [Tooltip("Multiplica o tamanho pedido pelo ataque (os prefabs vêm em tamanhos diferentes).")]
        public float Escala = 1f;
        [Tooltip("Some depois de tantos segundos (efeitos em loop, como auras).")]
        public float Duracao = 2.5f;
    }

    public List<Item> Itens = new List<Item>();

    private static VfxBatalha _atual;
    private static bool _carregado;
    private Dictionary<string, Item> _porChave;

    public static VfxBatalha Atual
    {
        get
        {
            if (!_carregado) { _atual = Resources.Load<VfxBatalha>("VFX/VfxBatalha"); _carregado = true; }
            return _atual;
        }
    }

    public Item Buscar(string chave)
    {
        if (_porChave == null)
        {
            _porChave = new Dictionary<string, Item>(StringComparer.OrdinalIgnoreCase);
            foreach (var i in Itens)
                if (i != null && !string.IsNullOrEmpty(i.Chave) && i.Prefab != null) _porChave[i.Chave] = i;
        }
        return _porChave.TryGetValue(chave, out var it) ? it : null;
    }

    private void OnValidate() => _porChave = null;

    public static bool Tem(string chave) => Atual != null && Atual.Buscar(chave) != null;

    /// <summary>
    /// Toca o efeito da chave em <paramref name="pos"/>, com o tamanho do ataque (em unidades do mundo).
    /// Com <paramref name="seguir"/>, ele acompanha o objeto. Retorna o efeito criado (ou null).
    /// </summary>
    /// <param name="cor">Tinge o efeito todo com esta cor (ex.: Blue Blaster azul no lugar do fogo laranja).</param>
    /// <param name="largura">Largura em relação ao comprimento (1 = normal; 0,4 = 40% da largura, mesmo alcance).</param>
    /// <param name="rapidez">Acelera o efeito (1,25 = dura 20% menos, mesmo alcance).</param>
    public static GameObject Tocar(string chave, Vector3 pos, Quaternion giro, float tamanho, Transform seguir = null,
        Color? cor = null, float largura = 1f, float rapidez = 1f)
    {
        var lib = Atual;
        var it = lib != null ? lib.Buscar(chave) : null;
        if (it == null) return null;
        var go = Instantiate(it.Prefab, pos, giro);
        if (seguir != null) go.transform.SetParent(seguir, true);
        var s = Mathf.Max(0.0001f, tamanho * it.Escala * EfeitosBatalha.Escala);
        go.transform.localScale = new Vector3(s * largura, s * largura, s); // z = para onde o efeito vai
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            var main = ps.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy; // a escala do objeto vale para as partículas
            main.stopAction = ParticleSystemStopAction.None;
            if (!Mathf.Approximately(rapidez, 1f)) main.simulationSpeed *= Mathf.Max(0.1f, rapidez);
            if (cor.HasValue) Tingir(ps, cor.Value);
        }
        // Luzes dos efeitos pesam no celular e clareiam a arena inteira: fora.
        foreach (var l in go.GetComponentsInChildren<Light>(true)) l.enabled = false;
        var raiz = go.GetComponent<ParticleSystem>();
        if (raiz != null) raiz.Play(true); // (os prefabs já tocam sozinhos; isto garante depois da troca de escala)
        Destroy(go, it.Duracao);
        return go;
    }

    /// <summary>
    /// Troca as cores de um sistema de partículas pela cor dada, mantendo o brilho relativo e a transparência
    /// (o fogo laranja vira fogo azul, com o miolo mais claro e as bordas mais escuras como no original).
    /// </summary>
    private static void Tingir(ParticleSystem ps, Color cor)
    {
        var main = ps.main;
        main.startColor = TingirGradiente(main.startColor, cor);
        var col = ps.colorOverLifetime;
        if (col.enabled) col.color = TingirGradiente(col.color, cor);
        var tr = ps.trails;
        if (tr.enabled) tr.colorOverLifetime = TingirGradiente(tr.colorOverLifetime, cor);
    }

    private static ParticleSystem.MinMaxGradient TingirGradiente(ParticleSystem.MinMaxGradient g, Color cor)
    {
        switch (g.mode)
        {
            case ParticleSystemGradientMode.Color: return Tingir(g.color, cor);
            case ParticleSystemGradientMode.TwoColors: return new ParticleSystem.MinMaxGradient(Tingir(g.colorMin, cor), Tingir(g.colorMax, cor));
            case ParticleSystemGradientMode.Gradient: return new ParticleSystem.MinMaxGradient(Tingir(g.gradient, cor));
            case ParticleSystemGradientMode.TwoGradients: return new ParticleSystem.MinMaxGradient(Tingir(g.gradientMin, cor), Tingir(g.gradientMax, cor));
            default: return g;
        }
    }

    /// <summary>Mesma claridade, cor nova (o branco do miolo continua quase branco).</summary>
    private static Color Tingir(Color c, Color cor)
    {
        var luz = Mathf.Max(c.r, c.g, c.b);
        Color.RGBToHSV(c, out _, out var sat, out _);
        // Pouca saturação (branco/cinza) fica mais clara; colorido vira a cor nova na mesma claridade.
        // (as partículas se somam umas às outras: a cor fica um pouco mais escura para não desbotar em ciano/branco)
        var novo = Color.Lerp(Color.white * luz * 0.9f, cor * luz * 0.85f, Mathf.Clamp01(sat * 1.3f + 0.6f));
        novo.a = c.a;
        return novo;
    }

    private static Gradient Tingir(Gradient g, Color cor)
    {
        if (g == null) return null;
        var chaves = g.colorKeys;
        for (var i = 0; i < chaves.Length; i++) chaves[i].color = Tingir(chaves[i].color, cor);
        var novo = new Gradient { mode = g.mode };
        novo.SetKeys(chaves, g.alphaKeys);
        return novo;
    }

    /// <summary>Chave de impacto do elemento (ex.: "impacto_Fire").</summary>
    public static string Impacto(DigimonAttribute a) => "impacto_" + (a == DigimonAttribute.Null || a == DigimonAttribute.Steel ? "Neutral" : a.ToString()); // Null/Steel usam o impacto neutro
}
