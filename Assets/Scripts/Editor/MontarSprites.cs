using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Monta as folhas de sprite dos Digimon (Resources/Digimons/SpritesVPet/nome.png) a partir de imagens baixadas:
/// - recorta quadros de uma folha (por retângulo ou pelos pedaços desenhados);
/// - tira o fundo (cor sólida ligada à borda do quadro);
/// - volta o pixel art ampliado ao tamanho original (descobre o tamanho do "pixel");
/// - junta os quadros numa tira de quadros quadrados, todos do mesmo tamanho, alinhados pelos pés
///   (o jogo usa o quadro 0 e 1 para respirar e o 2 para "feliz": SpritesDigimon / AnimarSpriteUI).
/// Usado pelos comandos do editor (sem menu: chamado direto ao importar sprites novas).
/// </summary>
public static class MontarSprites
{
    public const string Pasta = "Assets/Resources/Digimons/SpritesVPet";

    /// <summary>Imagem com y de cima (linha 0 = topo), para trabalhar como num editor de imagem.</summary>
    public class Img
    {
        public int W, H;
        public Color32[] P; // y de cima
        public Color32 this[int x, int y] { get => P[y * W + x]; set => P[y * W + x] = value; }
        public Img(int w, int h) { W = w; H = h; P = new Color32[w * h]; }
    }

    public static Img Ler(string caminho)
    {
        var t = new Texture2D(2, 2);
        t.LoadImage(File.ReadAllBytes(caminho));
        var src = t.GetPixels32();
        var img = new Img(t.width, t.height);
        for (var y = 0; y < t.height; y++)
            for (var x = 0; x < t.width; x++)
                img[x, y] = src[(t.height - 1 - y) * t.width + x];
        Object.DestroyImmediate(t);
        return img;
    }

    public static Img Recortar(Img a, RectInt r)
    {
        var b = new Img(r.width, r.height);
        for (var y = 0; y < r.height; y++)
            for (var x = 0; x < r.width; x++)
            {
                int sx = r.x + x, sy = r.y + y;
                b[x, y] = sx >= 0 && sy >= 0 && sx < a.W && sy < a.H ? a[sx, sy] : new Color32(0, 0, 0, 0);
            }
        return b;
    }

    private static bool Parecido(Color32 a, Color32 b, int tol) =>
        Mathf.Abs(a.r - b.r) <= tol && Mathf.Abs(a.g - b.g) <= tol && Mathf.Abs(a.b - b.b) <= tol;

    /// <summary>Tira o fundo: a cor do canto (ou a dada), só onde ela está ligada à borda (não fura o desenho).</summary>
    public static void TirarFundo(Img a, Color32? fundo = null, int tol = 12)
    {
        var f = fundo ?? a[0, 0];
        // Fundo transparente: só o que é transparente sai (o contorno preto não pode ser confundido com o (0,0,0) do fundo).
        var soTransparente = f.a <= 20;
        var visto = new bool[a.W * a.H];
        var fila = new Queue<int>();
        void Por(int x, int y)
        {
            if (x < 0 || y < 0 || x >= a.W || y >= a.H) return;
            var i = y * a.W + x;
            if (visto[i]) return;
            var c = a.P[i];
            if (c.a > 20 && (soTransparente || !Parecido(c, f, tol))) return;
            visto[i] = true;
            fila.Enqueue(i);
        }
        for (var x = 0; x < a.W; x++) { Por(x, 0); Por(x, a.H - 1); }
        for (var y = 0; y < a.H; y++) { Por(0, y); Por(a.W - 1, y); }
        while (fila.Count > 0)
        {
            var i = fila.Dequeue();
            a.P[i] = new Color32(0, 0, 0, 0);
            int x = i % a.W, y = i / a.W;
            Por(x + 1, y); Por(x - 1, y); Por(x, y + 1); Por(x, y - 1);
        }
    }

    /// <summary>Retângulo do que está desenhado (alfa > 20).</summary>
    public static RectInt Limites(Img a)
    {
        int x0 = a.W, y0 = a.H, x1 = -1, y1 = -1;
        for (var y = 0; y < a.H; y++)
            for (var x = 0; x < a.W; x++)
                if (a[x, y].a > 20) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); }
        return x1 < 0 ? new RectInt(0, 0, 1, 1) : new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
    }

    /// <summary>Tamanho do "pixel" de um pixel art ampliado (o maior divisor comum das sequências de cor igual).</summary>
    public static int TamanhoDoPixel(Img a)
    {
        int Mdc(int x, int y) { while (y != 0) { var t = x % y; x = y; y = t; } return x; }
        var g = 0;
        for (var y = 0; y < a.H && g != 1; y++)
        {
            var corrida = 1;
            for (var x = 1; x <= a.W; x++)
            {
                if (x < a.W && a[x, y].Equals(a[x - 1, y])) { corrida++; continue; }
                g = g == 0 ? corrida : Mdc(g, corrida);
                corrida = 1;
            }
        }
        return Mathf.Max(1, g);
    }

    /// <summary>
    /// Tamanho do "pixel" quando a ampliação não é exata (bordas deslocadas): o comprimento de faixa de cor mais comum.
    /// </summary>
    public static int TamanhoDoPixelComum(Img a)
    {
        var hist = new Dictionary<int, int>();
        for (var y = 0; y < a.H; y += 2)
        {
            var corrida = 1;
            for (var x = 1; x <= a.W; x++)
            {
                if (x < a.W && a[x, y].Equals(a[x - 1, y])) { corrida++; continue; }
                if (a[x - 1, y].a > 20) hist[corrida] = hist.TryGetValue(corrida, out var n) ? n + 1 : 1;
                corrida = 1;
            }
        }
        int melhor = 1, vezes = 0;
        foreach (var kv in hist) if (kv.Key > 1 && kv.Value > vezes) { melhor = kv.Key; vezes = kv.Value; }
        return melhor;
    }

    /// <summary>Onde a grade de blocos começa (a sobra mais comum das trocas de cor), em x ou em y.</summary>
    private static int Deslocamento(Img a, int k, bool emX)
    {
        var conta = new int[k];
        for (var j = 0; j < (emX ? a.H : a.W); j += 2)
            for (var i = 1; i < (emX ? a.W : a.H); i++)
            {
                var c0 = emX ? a[i - 1, j] : a[j, i - 1];
                var c1 = emX ? a[i, j] : a[j, i];
                if (!c0.Equals(c1)) conta[i % k]++;
            }
        var melhor = 0;
        for (var i = 1; i < k; i++) if (conta[i] > conta[melhor]) melhor = i;
        return melhor;
    }

    /// <summary>Reduz um pixel art ampliado de volta ao tamanho original (pega o centro de cada bloco, na grade certa).</summary>
    public static Img Reduzir(Img a, int k)
    {
        if (k <= 1) return a;
        var ox = Deslocamento(a, k, true);
        var oy = Deslocamento(a, k, false);
        var b = new Img((a.W - ox) / k + 1, (a.H - oy) / k + 1);
        for (var y = 0; y < b.H; y++)
            for (var x = 0; x < b.W; x++)
            {
                int sx = ox + x * k + k / 2 - (ox > 0 ? k : 0), sy = oy + y * k + k / 2 - (oy > 0 ? k : 0);
                b[x, y] = sx >= 0 && sy >= 0 && sx < a.W && sy < a.H ? a[sx, sy] : new Color32(0, 0, 0, 0);
            }
        return b;
    }

    /// <summary>Encolhe uma arte grande (não pixel art) para caber em <paramref name="max"/> px (média dos blocos).</summary>
    public static Img Encolher(Img a, int max)
    {
        var k = Mathf.CeilToInt(Mathf.Max(a.W, a.H) / (float)max);
        if (k <= 1) return a;
        var b = new Img(a.W / k, a.H / k);
        for (var y = 0; y < b.H; y++)
            for (var x = 0; x < b.W; x++)
            {
                float r = 0, g = 0, bb = 0, al = 0;
                for (var dy = 0; dy < k; dy++)
                    for (var dx = 0; dx < k; dx++)
                    {
                        var c = a[x * k + dx, y * k + dy];
                        var w = c.a / 255f;
                        r += c.r * w; g += c.g * w; bb += c.b * w; al += w;
                    }
                b[x, y] = al > 0.001f ? new Color32((byte)(r / al), (byte)(g / al), (byte)(bb / al), (byte)(al / (k * k) > 0.45f ? 255 : 0)) : new Color32(0, 0, 0, 0);
            }
        return b;
    }

    /// <summary>Os pedaços desenhados (componentes ligados) de uma região, em ordem de leitura. Ignora sujeira pequena.</summary>
    public static List<RectInt> Pedacos(Img a, int minPixels = 20)
    {
        var visto = new bool[a.W * a.H];
        var lista = new List<RectInt>();
        var fila = new Queue<int>();
        for (var i = 0; i < a.P.Length; i++)
        {
            if (visto[i] || a.P[i].a <= 20) continue;
            int x0 = a.W, y0 = a.H, x1 = 0, y1 = 0, n = 0;
            visto[i] = true;
            fila.Enqueue(i);
            while (fila.Count > 0)
            {
                var j = fila.Dequeue();
                n++;
                int x = j % a.W, y = j / a.W;
                x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                for (var dy = -1; dy <= 1; dy++)
                    for (var dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= a.W || ny >= a.H) continue;
                        var k = ny * a.W + nx;
                        if (visto[k] || a.P[k].a <= 20) continue;
                        visto[k] = true;
                        fila.Enqueue(k);
                    }
            }
            if (n >= minPixels) lista.Add(new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
        }
        lista.Sort((p, q) => Mathf.Abs(p.y - q.y) > 8 ? p.y.CompareTo(q.y) : p.x.CompareTo(q.x));
        return lista;
    }

    /// <summary>Quadro deslocado (respirar: desce 1 px; feliz: sobe).</summary>
    public static Img Deslocar(Img a, int dy)
    {
        var b = new Img(a.W, a.H);
        for (var y = 0; y < a.H; y++)
            for (var x = 0; x < a.W; x++)
            {
                var sy = y - dy;
                if (sy >= 0 && sy < a.H) b[x, y] = a[x, sy];
            }
        return b;
    }

    /// <summary>
    /// Junta os quadros (já recortados no desenho) numa tira de quadros quadrados do mesmo tamanho, alinhados pelos
    /// pés (embaixo, no meio), e grava em SpritesVPet/nome.png (importação de pixel art: pontos nítidos).
    /// </summary>
    public static string Gravar(string nome, List<Img> quadros, int folga = 1)
    {
        var lado = 0;
        foreach (var q in quadros) lado = Mathf.Max(lado, Mathf.Max(q.W, q.H));
        lado += folga * 2;
        var tira = new Texture2D(lado * quadros.Count, lado, TextureFormat.RGBA32, false);
        tira.SetPixels32(new Color32[tira.width * tira.height]);
        for (var i = 0; i < quadros.Count; i++)
        {
            var q = quadros[i];
            var ox = i * lado + (lado - q.W) / 2;
            var oy = folga; // pés embaixo
            for (var y = 0; y < q.H; y++)
                for (var x = 0; x < q.W; x++)
                {
                    var c = q[x, y];
                    if (c.a <= 20) continue;
                    // a textura tem y de baixo: a linha de baixo do quadro fica no "oy"
                    tira.SetPixel(ox + x, oy + (q.H - 1 - y), c);
                }
        }
        tira.Apply();
        Directory.CreateDirectory(Pasta);
        var caminho = $"{Pasta}/{nome.ToLowerInvariant()}.png";
        File.WriteAllBytes(caminho, tira.EncodeToPNG());
        Object.DestroyImmediate(tira);
        AssetDatabase.ImportAsset(caminho, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(caminho);
        imp.textureType = TextureImporterType.Default;
        imp.isReadable = true;
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        return caminho;
    }

    /// <summary>Um desenho só (sem animação): quadro 0 normal, 1 respirando (1 px abaixo), 2 feliz (pulinho).</summary>
    public static List<Img> TresQuadros(Img desenho)
    {
        var r = Limites(desenho);
        var d = Recortar(desenho, new RectInt(r.x, r.y - 2, r.width, r.height + 2)); // 2 px livres em cima para o pulo
        return new List<Img> { d, Deslocar(d, 1), Deslocar(d, -2) };
    }

    /// <summary>Recorta cada quadro no próprio desenho (todos com a mesma base, pelos pés).</summary>
    public static Img Justo(Img a)
    {
        var r = Limites(a);
        return Recortar(a, r);
    }
}
