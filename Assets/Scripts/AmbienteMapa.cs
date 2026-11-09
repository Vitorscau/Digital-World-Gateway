using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ambiente da cena do mapa, montado por código ao abrir a cena:
/// - Céu: cúpula com degradê (azul mais forte no alto, claro no horizonte) e nuvens suaves, presa na câmera.
///   A névoa do mapa passa a ter a cor do horizonte, então o chão some no céu sem emenda.
/// - Vaga-lumes: bem poucos, piscando devagar na área em volta do jogador (a área em que dá para interagir).
/// </summary>
public class AmbienteMapa : MonoBehaviour
{
    // Cores do céu: vêm do tema do mapa (CeuAlto, CeuMeio, CeuHorizonte), editáveis no Inspector do tema.
    private Color CorZenite = new Color(0.16f, 0.42f, 0.72f);
    private Color CorMeio = new Color(0.45f, 0.72f, 0.92f);
    private Color CorHorizonte = new Color(0.78f, 0.9f, 0.95f);

    [Tooltip("Raio da área interagível em volta do jogador (unidades da cena), onde ficam os vaga-lumes.")]
    public float raioArea = 40f;

    private Transform _jogador, _ceu;
    private Camera _cam;
    private ParticleSystem _vagalumes;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
        AoCarregar(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void AoCarregar(Scene cena, LoadSceneMode modo)
    {
        if (cena.name != Cenas.Mapa || FindFirstObjectByType<AmbienteMapa>() != null) return;
        new GameObject("AmbienteMapa").AddComponent<AmbienteMapa>();
    }

    private void Start()
    {
        _cam = Camera.main;
        var jogador = GameObject.Find("Player");
        _jogador = jogador != null ? jogador.transform : null;
        var mapa = FindFirstObjectByType<Niantic.Lightship.Maps.LightshipMapManager>();
        var tema = mapa != null ? mapa.Theme : null;
        if (tema != null)
        {
            CorZenite = tema.CeuAlto;
            CorMeio = tema.CeuMeio;
            CorHorizonte = tema.CeuHorizonte;
        }
        MontarCeu();
        _vagalumes = MontarVagalumes();
    }

    private void LateUpdate()
    {
        if (_cam == null) _cam = Camera.main;
        if (_cam != null && _ceu != null) _ceu.position = _cam.transform.position;
        // O mapa ajusta a névoa pelo tema; aqui ela fica na cor do horizonte do céu.
        if (RenderSettings.fog) RenderSettings.fogColor = CorHorizonte;
        if (_jogador != null)
        {
            if (_vagalumes != null) _vagalumes.transform.position = _jogador.position;
        }
    }

    // ------------------------------------------------------------ Céu

    /// <summary>Refaz o céu com as cores do tema (o Editor de Tema chama com o jogo rodando).</summary>
    public void AplicarTema(Niantic.Lightship.Maps.MapaLivreTheme tema)
    {
        if (tema == null) return;
        CorZenite = tema.CeuAlto;
        CorMeio = tema.CeuMeio;
        CorHorizonte = tema.CeuHorizonte;
        if (_ceu != null) Destroy(_ceu.gameObject);
        MontarCeu();
    }

    private void MontarCeu()
    {
        var esfera = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        esfera.name = "Ceu";
        Destroy(esfera.GetComponent<Collider>());
        esfera.transform.SetParent(transform, false);
        // Menor que o início da névoa (não desbota) e maior que a distância da câmera ao jogador.
        esfera.transform.localScale = Vector3.one * 600f;
        var r = esfera.GetComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        var m = Formas.MaterialSemLuz(Color.white, TexturaCeu());
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f); // vista de dentro
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Background; // desenhada antes de tudo
        if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
        r.sharedMaterial = m;
        _ceu = esfera.transform;
        if (_cam != null)
        {
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = CorHorizonte;
            _cam.farClipPlane = Mathf.Max(_cam.farClipPlane, 700f);
        }
    }

    /// <summary>Degradê vertical (v = 0 embaixo, 1 em cima) com nuvens suaves perto do horizonte.</summary>
    private Texture2D TexturaCeu()
    {
        const int w = 256, h = 128;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Repeat, name = "CeuDoMapa" };
        var px = new Color[w * h];
        for (var y = 0; y < h; y++)
        {
            var v = y / (h - 1f);
            // Abaixo do horizonte (v < 0,5) repete a cor do horizonte; acima, vai clareando → azul.
            var alto = Mathf.Clamp01((v - 0.5f) / 0.5f);
            var cor = alto < 0.25f
                ? Color.Lerp(CorHorizonte, CorMeio, Mathf.SmoothStep(0f, 1f, alto / 0.25f))
                : Color.Lerp(CorMeio, CorZenite, Mathf.SmoothStep(0f, 1f, (alto - 0.25f) / 0.75f));
            for (var x = 0; x < w; x++)
            {
                // Nuvens: ruído suave numa faixa logo acima do horizonte.
                var faixa = Mathf.Clamp01(1f - Mathf.Abs(alto - 0.22f) / 0.18f);
                var n = Mathf.PerlinNoise(x / (float)w * 6f, v * 9f) * 0.7f + Mathf.PerlinNoise(x / (float)w * 15f, v * 20f) * 0.3f;
                var nuvem = Mathf.Clamp01((n - 0.55f) * 3f) * faixa * 0.55f;
                px[y * w + x] = Color.Lerp(cor, Color.white, nuvem);
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // ------------------------------------------------------------ Vaga-lumes

    private ParticleSystem MontarVagalumes()
    {
        var go = new GameObject("Vagalumes");
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 1.8f); // metade do tamanho de antes
        // Mais transparentes (alfa 0,5): brilham de leve sem chamar atenção.
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 1f, 0.45f, 0.5f), new Color(1f, 0.95f, 0.55f, 0.5f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 14;   // bem poucos
        main.gravityModifier = -0.002f;

        var emissao = ps.emission;
        emissao.rateOverTime = 2.2f;

        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Circle;
        forma.radius = raioArea;
        forma.rotation = new Vector3(-90f, 0f, 0f); // deitado no chão
        forma.position = new Vector3(0f, 3f, 0f);

        // Voam devagar, mudando de direção.
        var ruido = ps.noise;
        ruido.enabled = true;
        ruido.strength = 1.6f;
        ruido.frequency = 0.25f;
        ruido.scrollSpeed = 0.2f;

        // Acendem e apagam (piscam) ao longo da vida.
        var cor = ps.colorOverLifetime;
        cor.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.2f, 0.35f),
                    new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0.3f, 0.75f), new GradientAlphaKey(0f, 1f) });
        cor.color = g;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = EfeitosBatalha.MaterialDe(EfeitosBatalha.Tex("light_01"), true);
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }


}
