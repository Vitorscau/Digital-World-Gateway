using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Anel do chão (Ripple) dos Digimon do mapa.
/// - Selvagens: vermelho se for difícil (DP mais de 15% acima do parceiro); fáceis e parecidos ficam brancos. Assim dá para ver a força antes da luta.
/// - Todos: o anel aparece por cima de tudo (construções, pinos...), menos dos Digimon: usa o shader
///   Resources/Shaders/AnelMapa (ZTest Always, fila 2400) e os Digimon do mapa vão para a fila 2450, desenhados depois.
/// </summary>
public static class CorDificuldade
{
    private static readonly Color Dificil = new Color(1f, 0.18f, 0.15f);
    private const int FilaDigimon = 2450; // depois do anel (2400), ainda na passada opaca do URP (até 2500)

    private static readonly Dictionary<Texture, Material> _aneis = new Dictionary<Texture, Material>();
    private static Shader _shader;

    /// <summary>Cor pela razão DP do inimigo / DP do parceiro: acima de 1,15 = difícil (vermelho); o resto, branco.</summary>
    public static Color Cor(int dpInimigo, int dpParceiro)
    {
        if (dpParceiro <= 0) return Color.white;
        var r = dpInimigo / (float)dpParceiro;
        return r > 1.15f ? Dificil : Color.white; // só os difíceis ficam vermelhos; fáceis e parecidos, brancos
    }

    /// <summary>Já apareceu um selvagem com o anel vermelho (o Jijimon explica a cor na primeira vez).</summary>
    public static bool ApareceuVermelho { get; private set; }

    /// <summary>Selvagem: anel visível e colorido pela dificuldade.</summary>
    public static void Aplicar(WildDigimon w)
    {
        if (w == null || w.Ficha == null) return;
        var parceiro = PerfilJogador.Atual.Parceiro;
        var dp = CrescimentoDigimon.DP(Digimon.Selvagem(w.Ficha, Mathf.Max(1, w.Nivel)));
        var cor = Cor(dp, parceiro != null ? CrescimentoDigimon.DP(parceiro) : 0);
        if (cor == Dificil) ApareceuVermelho = true;
        PrepararMapa(w.gameObject, cor);
    }

    /// <summary>
    /// Digimon do mapa (selvagem ou parceiro): o anel passa a aparecer por cima das construções e o modelo é desenhado
    /// depois dele. <paramref name="cor"/> pinta o anel (null = branco).
    /// </summary>
    public static void PrepararMapa(GameObject go, Color? cor = null)
    {
        if (go == null) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer pr && r.name.StartsWith("Ripple"))
            {
                if (pr.sharedMaterial != null) pr.sharedMaterial = MaterialAnel(pr.sharedMaterial);
                PintarAnel(r.GetComponent<ParticleSystem>(), cor ?? Color.white);
                continue;
            }
            if (r is ParticleSystemRenderer) continue;
            // Modelo do Digimon: fila depois do anel (cópias dos materiais só deste Digimon).
            var mats = r.materials;
            foreach (var m in mats)
                if (m != null && m.renderQueue < FilaDigimon) m.renderQueue = FilaDigimon;
            r.materials = mats;
        }
    }

    private static void PintarAnel(ParticleSystem ps, Color cor)
    {
        if (ps == null) return;
        var main = ps.main;
        main.startColor = cor;
        // Os anéis que já estão na tela também mudam de cor.
        var particulas = new ParticleSystem.Particle[ps.main.maxParticles];
        var n = ps.GetParticles(particulas);
        for (var i = 0; i < n; i++) particulas[i].startColor = cor;
        ps.SetParticles(particulas, n);
    }

    /// <summary>Material do anel com o shader que desenha por cima das construções (um por textura).</summary>
    private static Material MaterialAnel(Material original)
    {
        if (original.shader != null && original.shader.name == "DigimonNexus/AnelMapa") return original;
        var tex = original.mainTexture;
        if (tex == null) return original;
        if (_aneis.TryGetValue(tex, out var m) && m != null) return m;
        if (_shader == null) _shader = Resources.Load<Shader>("Shaders/AnelMapa");
        if (_shader == null) return original;
        m = new Material(_shader) { name = original.name + "_Mapa", mainTexture = tex };
        m.SetFloat("_Forca", 3.5f); // o anel original some rápido; mais forte para dar para ver a cor
        _aneis[tex] = m;
        return m;
    }
}
