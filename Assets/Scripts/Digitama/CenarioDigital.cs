using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Cenário 3D no visual do mapa (céu verde-petróleo com névoa, chão com circuito, rotatória com parque e dados
/// flutuando). Usado na escolha do Digitama e na área de cuidado sem AR.
/// </summary>
public static class CenarioDigital
{
    public static readonly Color CorCeu = Hex("#3D6878");
    public static readonly Color CorChao = Hex("#78F898");
    public static readonly Color CorParque = Hex("#08A888");
    public static readonly Color CorRua = Hex("#58A090");
    public static readonly Color CorBorda = Hex("#F0F8C0");
    public static readonly Color CorPredio = Hex("#D8D0F8");

    private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;

    /// <summary>Céu, luz e névoa (a névoa começa em <paramref name="nevoaInicio"/> e fecha em <paramref name="nevoaFim"/>).</summary>
    public static void Ambiente(Camera cam, float nevoaInicio = 6f, float nevoaFim = 16f)
    {
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = CorCeu;
        FundoDegrade(cam);
        if (Object.FindFirstObjectByType<Light>() == null)
        {
            var sol = new GameObject("Luz").AddComponent<Light>();
            sol.type = LightType.Directional;
            sol.intensity = 1.0f;
            sol.color = new Color(0.9f, 0.95f, 1f);
            sol.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
        }
        RenderSettings.ambientLight = new Color(0.6f, 0.66f, 0.7f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = CorCeu;
        RenderSettings.fogStartDistance = nevoaInicio;
        RenderSettings.fogEndDistance = nevoaFim;
    }

    /// <summary>Chão com o material do mapa e a rotatória (rua com bordas e parque no meio) em volta de <paramref name="centro"/>.</summary>
    public static void Chao(Vector3 centro, float raioRotatoria, float escalaChao = 4f, Vector2? circuito = null)
    {
        var chao = GameObject.CreatePrimitive(PrimitiveType.Plane);
        chao.name = "Chao";
        chao.transform.position = centro;
        chao.transform.localScale = Vector3.one * escalaChao;
        chao.GetComponent<Renderer>().material = MaterialChaoDoMapa(circuito ?? new Vector2(4f, 4f));
        // O collider do plano fica: os toques no chão (chamar o Digimon) acertam ele.

        Disco("Borda", centro, raioRotatoria + 0.75f, 0f, 0.004f, CorBorda);
        Disco("Rua", centro, raioRotatoria + 0.65f, raioRotatoria - 0.65f, 0.008f, CorRua);
        Disco("BordaParque", centro, raioRotatoria - 0.55f, 0f, 0.006f, CorBorda);
        Disco("Parque", centro, raioRotatoria - 0.65f, 0f, 0.01f, CorParque);
    }

    /// <summary>Fundo em degradê na cor do céu do mapa (mais escuro no alto) atrás de tudo.</summary>
    public static void FundoDegrade(Camera cam)
    {
        var go = new GameObject("Fundo", typeof(Canvas));
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceCamera;
        c.worldCamera = cam;
        c.planeDistance = cam.farClipPlane * 0.95f;
        c.sortingOrder = -100;
        var img = new GameObject("Degrade", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        img.transform.SetParent(go.transform, false);
        FigmaUI.Esticar(img.rectTransform);
        var t = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (var y = 0; y < 64; y++)
            t.SetPixel(0, y, Color.Lerp(CorCeu, new Color(CorCeu.r * 0.55f, CorCeu.g * 0.55f, CorCeu.b * 0.55f), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(56f, 63f, y))));
        t.Apply();
        img.texture = t;
        img.raycastTarget = false;
    }

    /// <summary>Cópia do material do chão do mapa, com o circuito repetido <paramref name="escala"/> vezes.</summary>
    public static Material MaterialChaoDoMapa(Vector2 escala)
    {
        var tema = Resources.Load<Niantic.Lightship.Maps.MapaLivreTheme>("MapaLivre/TemaOriginal");
        if (tema == null || tema.Ground == null) return Material(CorChao);
        var m = new Material(tema.Ground);
        if (m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", escala);
        m.mainTextureScale = escala;
        return m;
    }

    /// <summary>Disco (ou anel, se raioDentro > 0) achatado no chão.</summary>
    public static GameObject Disco(string nome, Vector3 centro, float raioFora, float raioDentro, float altura, Color cor)
    {
        const int lados = 96;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (var i = 0; i <= lados; i++)
        {
            var a = i / (float)lados * Mathf.PI * 2f;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            verts.Add(d * raioDentro);
            verts.Add(d * raioFora);
        }
        for (var i = 0; i < lados; i++)
        {
            var p = i * 2;
            tris.Add(p); tris.Add(p + 3); tris.Add(p + 1);
            tris.Add(p); tris.Add(p + 2); tris.Add(p + 3);
        }
        var m = new Mesh { name = nome };
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        var go = new GameObject(nome);
        go.transform.position = centro + Vector3.up * altura;
        go.AddComponent<MeshFilter>().sharedMesh = m;
        go.AddComponent<MeshRenderer>().sharedMaterial = Material(cor);
        return go;
    }

    /// <summary>Pontinhos de luz subindo devagar (dados do Digital World) num círculo de <paramref name="raio"/>.</summary>
    public static ParticleSystem Particulas(Vector3 centro, float raio = 5f, float tamanho = 1f)
    {
        var go = new GameObject("Dados");
        go.transform.position = centro;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 6f;
        main.startSpeed = 0.25f * tamanho;
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f * tamanho, 0.1f * tamanho);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(CorBorda.r, CorBorda.g, CorBorda.b, 0.85f), new Color(CorPredio.r, CorPredio.g, CorPredio.b, 0.85f));
        main.maxParticles = 120;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emissao = ps.emission;
        emissao.rateOverTime = 14f;
        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Circle;
        forma.radius = raio;
        forma.rotation = new Vector3(-90f, 0f, 0f);
        var cor = ps.colorOverLifetime;
        cor.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        cor.color = g;
        go.GetComponent<ParticleSystemRenderer>().material = Formas.MaterialSemLuz(Color.white, Formas.Brilho().texture, true);
        return ps;
    }

    public static Material Material(Color cor)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        m.color = cor;
        return m;
    }
}
