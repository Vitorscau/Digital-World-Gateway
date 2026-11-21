using UnityEngine;

/// <summary>
/// Chama cartoon animada (Resources/VFX/Fogo/fogo_cartoon_4x4.png: 16 quadros em 4x4) saindo de um ponto numa
/// direção — o fogo que sai da boca do Agumon antes do Pepper Breath (forma=chama no estilo Projetil).
/// </summary>
public partial class CriaturaArena
{
    private static Texture2D _texChamaCartoon;

    /// <summary>
    /// Cria a chama em <paramref name="pos"/>, saindo na direção <paramref name="dir"/>, presa em <paramref name="pai"/>.
    /// Para parar: Stop(StopEmitting) e Destroy depois de ~0,6 s.
    /// </summary>
    private ParticleSystem ChamaCartoon(Vector3 pos, Vector3 dir, float tamanho, Transform pai, Color? cor = null)
    {
        if (_texChamaCartoon == null) _texChamaCartoon = Resources.Load<Texture2D>("VFX/Fogo/fogo_cartoon_4x4");
        if (_texChamaCartoon == null) return null;
        var go = new GameObject("ChamaCartoon");
        go.transform.position = pos;
        go.transform.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 1e-6f ? dir.normalized : transform.forward);
        if (pai != null) go.transform.SetParent(pai, true);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 3f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(tamanho * 1.2f, tamanho * 2.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(tamanho * 0.8f, tamanho * 1.25f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        main.startColor = cor.HasValue ? new ParticleSystem.MinMaxGradient(Color.Lerp(Color.white, cor.Value, 0.35f)) : new ParticleSystem.MinMaxGradient(Color.white);
        main.gravityModifier = -0.15f; // sobe um pouco, como fogo
        main.simulationSpace = ParticleSystemSimulationSpace.World; // fica para trás quando ele se mexe
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = 40;

        var emissao = ps.emission;
        emissao.rateOverTime = 22f;
        emissao.SetBursts(new[] { new ParticleSystem.Burst(0f, 3) });

        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.angle = 14f;
        forma.radius = tamanho * 0.12f;

        // Os 16 quadros da folha, do começo ao fim da vida de cada chama.
        var folha = ps.textureSheetAnimation;
        folha.enabled = true;
        folha.mode = ParticleSystemAnimationMode.Grid;
        folha.numTilesX = 4;
        folha.numTilesY = 4;
        folha.animation = ParticleSystemAnimationType.WholeSheet;
        folha.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        folha.cycleCount = 1;

        // Cresce um pouco e some no fim.
        var tamanhoVida = ps.sizeOverLifetime;
        tamanhoVida.enabled = true;
        tamanhoVida.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(0.3f, 1f), new Keyframe(1f, 1.15f)));
        var corVida = ps.colorOverLifetime;
        corVida.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
        corVida.color = g;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.sharedMaterial = EfeitosBatalha.MaterialDe(_texChamaCartoon, false);
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.sortingFudge = -2f; // na frente do Digimon

        ps.Play();
        return ps;
    }
}
