using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Gera sprites pixel art (tira 96x32: parado, respirando, feliz) a partir do modelo 3D, para as espécies
/// que não têm sprite V-Pet nem do Digimon World. Salva em Resources/Digimons/SpritesVPet/&lt;nome&gt;.png.
/// </summary>
public static class GerarSpritesPixel
{
    public const int Lado = 32;
    private const int Render = 512;
    private const int Cores = 14;
    private const string Saida = "Assets/Resources/" + SpritesDigimon.PastaVPet;

    [MenuItem("Tools/Digimon Nexus/Sprites V-Pet/Gerar sprites pixel dos que faltam")]
    public static void GerarFaltando()
    {
        var lista = CatalogoDigimon.Todos.Where(f => f != null && f.Prefab != null && !SpritesDigimon.Tem(f)).Distinct().ToList();
        var feitos = new List<string>();
        try
        {
            for (var i = 0; i < lista.Count; i++)
            {
                EditorUtility.DisplayProgressBar("Sprites pixel", lista[i].name, i / (float)lista.Count);
                if (Gerar(lista[i])) feitos.Add(lista[i].name);
            }
        }
        finally { EditorUtility.ClearProgressBar(); }
        AssetDatabase.Refresh();
        foreach (var n in feitos) Importar($"{Saida}/{CatalogoDigimon.Normalizar(n)}.png");
        SpritesDigimon.LimparCache();
        Debug.Log($"[Sprites pixel] {feitos.Count} geradas: {string.Join(", ", feitos)}");
    }

    public static bool Gerar(DigimonBase f, float giro = 205f)
    {
        var tira = Tira(f.Prefab, giro);
        if (tira == null) return false;
        Directory.CreateDirectory(Saida);
        File.WriteAllBytes($"{Saida}/{CatalogoDigimon.Normalizar(f.name)}.png", tira.EncodeToPNG());
        Object.DestroyImmediate(tira);
        return true;
    }

    /// <summary>Os 3 quadros lado a lado (96x32).</summary>
    public static Texture2D Tira(GameObject prefab, float giro = 205f)
    {
        var parado = Foto(prefab, giro, "idle", 0f, out var caixa);
        if (parado == null) return null;
        var resp = Foto(prefab, giro, "idle", 0.5f, out _, caixa);
        var feliz = Foto(prefab, giro, "win", 0.45f, out _, caixa) ?? Foto(prefab, giro, "idle", 0.25f, out _, caixa);

        // Recorte comum aos três quadros (mesma escala), pelo contorno real do desenho.
        var area = Contorno(parado);
        if (area.width == 0) { Object.DestroyImmediate(parado); return null; }
        foreach (var t in new[] { resp, feliz })
        {
            if (t == null) continue;
            var a = Contorno(t);
            // pose que sai muito do recorte do parado (animação que move a raiz) não aumenta o recorte
            if (a.width > 0 && a.width < area.width * 1.6f && a.height < area.height * 1.6f) area = Uniao(area, a);
        }
        var lado = Mathf.Max(area.width, area.height);
        var regiao = new RectInt(Mathf.RoundToInt(area.center.x - lado / 2f), area.yMin, lado, lado);

        var base0 = Reduzir(parado, regiao);
        var cheios = base0.Count(c => c.a > 0);
        System.Func<Texture2D, Color32[]> ou = t =>
        {
            if (t == null) return null;
            var r = Reduzir(t, regiao);
            return r.Count(c => c.a > 0) < cheios * 0.6f ? null : r;
        };
        var q1 = ou(resp) ?? base0;
        var q2 = ou(feliz);
        var pulo = q2 == null; // sem pose de vitória: o feliz é um pulinho
        var quadros = new[] { base0, q1, q2 ?? base0 };
        var paleta = Paleta(quadros.SelectMany(q => q).Where(c => c.a > 0).ToList(), Cores);
        var tira = new Texture2D(Lado * 3, Lado, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        tira.SetPixels32(new Color32[Lado * 3 * Lado]);
        for (var q = 0; q < 3; q++)
        {
            var px = Contornar(Quantizar(quadros[q], paleta));
            if (q == 1) px = Descer(px, 1); // respirando: um pixel mais baixo
            if (q == 2 && pulo) px = Subir(px, 2);
            tira.SetPixels32(q * Lado, 0, Lado, Lado, px);
        }
        tira.Apply();
        foreach (var t in new[] { parado, resp, feliz }) if (t != null) Object.DestroyImmediate(t);
        return tira;
    }

    private static RectInt Contorno(Texture2D tex)
    {
        var px = tex.GetPixels32();
        int x0 = Render, y0 = Render, x1 = -1, y1 = -1;
        for (var y = 0; y < Render; y++)
        for (var x = 0; x < Render; x++)
        {
            if (px[y * Render + x].a == 0) continue;
            if (x < x0) x0 = x;
            if (x > x1) x1 = x;
            if (y < y0) y0 = y;
            if (y > y1) y1 = y;
        }
        return x1 < 0 ? new RectInt(0, 0, 0, 0) : new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    private static RectInt Uniao(RectInt a, RectInt b)
    {
        var x0 = Mathf.Min(a.xMin, b.xMin);
        var y0 = Mathf.Min(a.yMin, b.yMin);
        return new RectInt(x0, y0, Mathf.Max(a.xMax, b.xMax) - x0, Mathf.Max(a.yMax, b.yMax) - y0);
    }

    private static Texture2D Foto(GameObject prefab, float giro, string pose, float tempo, out Bounds caixa, Bounds? fixa = null)
    {
        caixa = default;
        var suporte = new GameObject("Suporte");
        suporte.transform.position = new Vector3(0, -5000, 0);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, suporte.transform);
        go.transform.localPosition = Vector3.zero;
        try
        {
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
            var anim = go.GetComponentInChildren<Animator>();
            var ctrl = anim != null ? anim.runtimeAnimatorController : null;
            var clip = ctrl != null ? (ctrl.animationClips.FirstOrDefault(c => c.name == pose) ?? ctrl.animationClips.FirstOrDefault(c => c.name.Contains(pose))) : null;
            if (clip == null && pose != "idle") return null;
            if (clip != null) clip.SampleAnimation(anim.gameObject, clip.length * tempo);
            suporte.transform.rotation = Quaternion.Euler(0, giro, 0);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;

            var b = new Bounds();
            var ok = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (!ok) { b = r.bounds; ok = true; } else b.Encapsulate(r.bounds);
            }
            if (!ok) return null;
            if (fixa.HasValue) b = fixa.Value;
            caixa = b;
            var tam = b.size.magnitude * 1.3f; // folgado: o recorte é feito depois pelo desenho

            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.enabled = false;
            cam.cullingMask = 1 << 31;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.orthographic = true;
            cam.orthographicSize = tam * 0.5f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = tam * 10f;
            cam.transform.position = b.center + new Vector3(0, tam * 0.15f, -tam * 3f);
            cam.transform.LookAt(b.center);
            var luz = new GameObject("Luz").AddComponent<Light>();
            luz.type = LightType.Directional;
            luz.cullingMask = 1 << 31;
            luz.intensity = 1.1f;
            luz.transform.rotation = Quaternion.Euler(35, -30, 0);
            var amb = RenderSettings.ambientLight;
            var modo = RenderSettings.ambientMode;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.75f, 0.75f, 0.75f);
            // Duas fotos (fundo preto e fundo branco): o que não muda é o Digimon. O alfa dos shaders não é confiável.
            var preto = Capturar(cam, Color.black);
            var branco = Capturar(cam, Color.white);
            RenderSettings.ambientLight = amb;
            RenderSettings.ambientMode = modo;
            Object.DestroyImmediate(cam.gameObject);
            Object.DestroyImmediate(luz.gameObject);
            for (var i = 0; i < preto.Length; i++)
            {
                var p = preto[i];
                var w = branco[i];
                var dif = Mathf.Abs(p.r - w.r) + Mathf.Abs(p.g - w.g) + Mathf.Abs(p.b - w.b);
                preto[i] = dif < 60 ? new Color32(p.r, p.g, p.b, 255) : new Color32(0, 0, 0, 0);
            }
            var tex = new Texture2D(Render, Render, TextureFormat.RGBA32, false);
            tex.SetPixels32(preto);
            tex.Apply();
            return tex;
        }
        finally { Object.DestroyImmediate(suporte); }
    }

    private static Color32[] Capturar(Camera cam, Color fundo)
    {
        cam.backgroundColor = fundo;
        var rt = RenderTexture.GetTemporary(Render, Render, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(Render, Render, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, Render, Render), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        var px = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        return px;
    }

    /// <summary>Região da foto → 32x32 (1 pixel de margem para o contorno): média dos pixels opacos de cada bloco.</summary>
    private static Color32[] Reduzir(Texture2D tex, RectInt regiao)
    {
        var src = tex.GetPixels32();
        var util = Lado - 2;
        var bloco = regiao.width / (float)util;
        var o = new Color32[Lado * Lado];
        for (var y = 0; y < util; y++)
        for (var x = 0; x < util; x++)
        {
            int sx0 = regiao.x + Mathf.FloorToInt(x * bloco), sx1 = Mathf.Max(regiao.x + Mathf.FloorToInt((x + 1) * bloco), sx0 + 1);
            int sy0 = regiao.y + Mathf.FloorToInt(y * bloco), sy1 = Mathf.Max(regiao.y + Mathf.FloorToInt((y + 1) * bloco), sy0 + 1);
            int r = 0, g = 0, bl = 0, n = 0, tot = 0;
            for (var j = sy0; j < sy1; j++)
            for (var i = sx0; i < sx1; i++)
            {
                tot++;
                if (i < 0 || j < 0 || i >= Render || j >= Render) continue;
                var c = src[j * Render + i];
                if (c.a == 0) continue;
                r += c.r; g += c.g; bl += c.b; n++;
            }
            o[(y + 1) * Lado + x + 1] = n == 0 || n < tot * 0.4f ? new Color32(0, 0, 0, 0) : new Color32((byte)(r / n), (byte)(g / n), (byte)(bl / n), 255);
        }
        return o;
    }

    /// <summary>K-means simples para escolher poucas cores, com saturação um pouco maior (cara de sprite).</summary>
    private static List<Color32> Paleta(List<Color32> px, int k)
    {
        if (px.Count == 0) return new List<Color32> { new Color32(0, 0, 0, 255) };
        var pts = px.Select(c => { Color.RGBToHSV(c, out var h, out var s, out var v); return (Color)Color.HSVToRGB(h, Mathf.Min(1, s * 1.2f), v); }).ToList();
        var ordem = pts.OrderBy(c => c.r * 0.3f + c.g * 0.59f + c.b * 0.11f).ToList();
        var cent = Enumerable.Range(0, Mathf.Min(k, ordem.Count)).Select(i => ordem[i * (ordem.Count - 1) / Mathf.Max(1, k - 1)]).ToList();
        for (var it = 0; it < 12; it++)
        {
            var soma = new Vector4[cent.Count];
            foreach (var p in pts)
            {
                var m = Mais(cent, p);
                soma[m] += new Vector4(p.r, p.g, p.b, 1);
            }
            for (var i = 0; i < cent.Count; i++)
                if (soma[i].w > 0) cent[i] = new Color(soma[i].x / soma[i].w, soma[i].y / soma[i].w, soma[i].z / soma[i].w);
        }
        return cent.Select(c => (Color32)c).ToList();
    }

    private static int Mais(IList<Color> cent, Color p)
    {
        int m = 0; var d = float.MaxValue;
        for (var i = 0; i < cent.Count; i++)
        {
            var dr = cent[i].r - p.r; var dg = cent[i].g - p.g; var db = cent[i].b - p.b;
            var e = dr * dr * 0.3f + dg * dg * 0.59f + db * db * 0.11f;
            if (e < d) { d = e; m = i; }
        }
        return m;
    }

    private static Color32[] Quantizar(Color32[] px, List<Color32> paleta)
    {
        var cent = paleta.Select(c => (Color)c).ToList();
        var o = new Color32[px.Length];
        for (var i = 0; i < px.Length; i++)
        {
            if (px[i].a == 0) continue;
            Color.RGBToHSV(px[i], out var h, out var s, out var v);
            o[i] = paleta[Mais(cent, Color.HSVToRGB(h, Mathf.Min(1, s * 1.2f), v))];
        }
        return o;
    }

    /// <summary>Contorno escuro de 1 pixel por fora (como nas sprites de V-Pet).</summary>
    private static Color32[] Contornar(Color32[] px)
    {
        var o = (Color32[])px.Clone();
        var linha = new Color32(24, 20, 28, 255);
        for (var y = 0; y < Lado; y++)
        for (var x = 0; x < Lado; x++)
        {
            if (px[y * Lado + x].a != 0) continue;
            if (Opaco(px, x - 1, y) || Opaco(px, x + 1, y) || Opaco(px, x, y - 1) || Opaco(px, x, y + 1)) o[y * Lado + x] = linha;
        }
        return o;
    }

    private static bool Opaco(Color32[] px, int x, int y) => x >= 0 && y >= 0 && x < Lado && y < Lado && px[y * Lado + x].a != 0;

    private static Color32[] Descer(Color32[] px, int n)
    {
        var o = new Color32[px.Length];
        for (var y = 0; y < Lado - n; y++)
        for (var x = 0; x < Lado; x++) o[y * Lado + x] = px[(y + n) * Lado + x];
        // a linha de baixo (pés) continua no lugar
        for (var x = 0; x < Lado; x++) if (px[x].a != 0) o[x] = px[x];
        return o;
    }

    private static Color32[] Subir(Color32[] px, int n)
    {
        var o = new Color32[px.Length];
        for (var y = n; y < Lado; y++)
        for (var x = 0; x < Lado; x++) o[y * Lado + x] = px[(y - n) * Lado + x];
        return o;
    }

    private static void Importar(string caminho)
    {
        var imp = AssetImporter.GetAtPath(caminho) as TextureImporter;
        if (imp == null) return;
        imp.textureType = TextureImporterType.Default;
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.alphaIsTransparency = true;
        imp.isReadable = false;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.SaveAndReimport();
    }
}
