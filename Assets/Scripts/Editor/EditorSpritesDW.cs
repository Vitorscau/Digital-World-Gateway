using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Recorta as sprites pixel art dos Digimon da folha de ícones do Digimon World 1
/// (Assets/Arte/DigimonWorld/icones_dw1.png) para Resources/Digimons/SpritesDW (usadas só quando não há sprite V-Pet).
///
/// A folha tem 7 cópias (blocos de 256 px), cada uma com outra paleta: em cada cópia só alguns Digimon estão
/// com as cores certas. A ferramenta escolhe a paleta de cada um comparando as cores com o modelo 3D, e dá para
/// trocar clicando. Cada Digimon ocupa 32x32 com 4 quadros de 16x16, na ordem oficial do Digimon World 1.
/// Também gera o fundo de paisagem do retrato da HUD.
/// </summary>
public class EditorSpritesDW : EditorWindow
{
    private const string Folha = "Assets/Arte/DigimonWorld/icones_dw1.png";
    private const string ArquivoPaletas = "Assets/Arte/DigimonWorld/paletas.txt";
    private const string Saida = "Assets/Resources/" + SpritesDigimon.PastaDW; // as V-Pet (SpritesVPet) têm prioridade sobre estas
    private const string PaisagemOriginal = "Assets/Arte/DigimonWorld/paisagem_original.png";
    private const string PainelHud = "Assets/Resources/UI/Figma/hud_painel_parceiro.png";
    private const string SaidaPaisagem = "Assets/Resources/UI/Figma/retrato_paisagem.png";
    private const string SaidaMascara = "Assets/Resources/UI/Figma/retrato_mascara.png";
    private const int Blocos = 7, Colunas = 8;

    /// <summary>Os Digimon da folha, na ordem do Digimon World 1 (8 por linha, 32x32 cada).</summary>
    private static readonly string[] Ordem =
    {
        "Botamon", "Koromon", "Agumon", "Betamon", "Greymon", "Devimon", "Airdramon", "Tyrannomon",
        "Meramon", "Seadramon", "Numemon", "MetalGreymon", "Mamemon", "Monzaemon", "Punimon", "Tsunomon",
        "Gabumon", "Elecmon", "Kabuterimon", "Angemon", "Birdramon", "Garurumon", "Frigimon", "Whamon",
        "Vegiemon", "SkullGreymon", "MetalMamemon", "Vademon", "Poyomon", "Tokomon", "Patamon", "Kunemon",
        "Unimon", "Ogremon", "Shellmon", "Centarumon", "Bakemon", "Drimogemon", "Sukamon", "Andromon",
        "Giromon", "Etemon", "Yuramon", "Tanemon", "Biyomon", "Palmon", "Monochromon", "Leomon",
        "Coelamon", "Kokatorimon", "Kuwagamon", "Mojyamon", "Nanimon", "Megadramon", "Piximon", "Digitamamon",
        "Penguinmon", "Ninjamon", "Phoenixmon", "HerculesKabuterimon", "MegaSeadramon", "WereGarurumon", "Panjyamon", "Gigadramon",
        "MetalEtemon", "Myotismon", "Yanmamon", "Gotsumon", "Flarerizamon", "WaruMonzaemon", "SnowAgumon", "Hyogamon",
        "PlatinumSukamon", "Dokunemon", "ShimaUnimon", "Tankmon", "RedVegiemon", "JMojyamon", "NiseDrimogemon", "Goburimon",
        "MudFrigimon", "Psychemon", "ModokiBetamon", "ToyAgumon", "Piddomon", "Aruraumon", "Geremon", "Vermilimon",
        "Fugamon", "Tekkamon", "MoriShellmon", "Guardromon", "Muchomon", "Icemon", "Akatorimon", "Tsukaimon",
        "Sharmamon", "ClearAgumon", "Weedmon", "IceDevimon", "Darkrizamon", "SandYanmamon", "SnowGoburimon", "BlueMeramon",
        "Gururumon", "Saberdramon", "Soulmon", "Rockmon", "Otamamon", "Gekomon", "Tentomon", "WaruSeadramon",
    };

    /// <summary>Nomes do Digimon World que no jogo têm outro nome.</summary>
    private static readonly Dictionary<string, string> Apelidos = new Dictionary<string, string>
    {
        { "Panjyamon", "IceLeomon" }, { "Goburimon", "Goblimon" }, { "Myotismon", "Vamdemon" },
    };

    private class Item
    {
        public int Slot;
        public DigimonBase Ficha;
        public int Paleta = -1;
        public Texture2D[] Previas;
    }

    private Texture2D _folha;
    private List<Item> _itens = new List<Item>();
    private Vector2 _rolagem;
    private string _busca = "";

    [MenuItem("Tools/Digimon Nexus/Sprites do Digimon World")]
    private static void Abrir() => GetWindow<EditorSpritesDW>("Sprites DW").minSize = new Vector2(620, 500);

    private void OnEnable() => Carregar();

    private void Carregar()
    {
        _itens.Clear();
        _folha = LerPng(Folha);
        if (_folha == null) return;
        var escolhidas = LerPaletas();
        for (var s = 0; s < Ordem.Length; s++)
        {
            var ficha = Buscar(Ordem[s]);
            if (ficha == null || ficha.Prefab == null) continue;
            var it = new Item { Slot = s, Ficha = ficha, Previas = new Texture2D[Blocos] };
            for (var b = 0; b < Blocos; b++) it.Previas[b] = Recortar(s, b, 0, 1);
            if (escolhidas.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var p)) it.Paleta = p;
            _itens.Add(it);
        }
    }

    private static DigimonBase Buscar(string nome)
    {
        var f = CatalogoDigimon.Buscar(nome);
        if (f == null && Apelidos.TryGetValue(nome, out var outro)) f = CatalogoDigimon.Buscar(outro);
        return f;
    }

    private void OnGUI()
    {
        if (_folha == null)
        {
            EditorGUILayout.HelpBox("Folha não encontrada: " + Folha, MessageType.Error);
            return;
        }
        EditorGUILayout.LabelField($"{_itens.Count} Digimon do jogo estão na folha do Digimon World. Clique na paleta certa de cada um.", EditorStyles.wordWrappedLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Escolher paletas automaticamente (pelo modelo 3D)", GUILayout.Height(26)))
            EscolherAutomatico(_itens.Where(i => i.Paleta < 0).ToList());
        if (GUILayout.Button("Refazer todas", GUILayout.Height(26), GUILayout.Width(110)) &&
            EditorUtility.DisplayDialog("Sprites DW", "Escolher de novo as paletas de todos (perde as escolhas feitas à mão)?", "Sim", "Não"))
            EscolherAutomatico(_itens);
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Gerar sprites", GUILayout.Height(30))) Gerar(_itens);
        if (GUILayout.Button("Gerar fundo do retrato (HUD)", GUILayout.Height(30), GUILayout.Width(200))) GerarFundoRetrato();
        EditorGUILayout.EndHorizontal();
        _busca = EditorGUILayout.TextField(_busca, EditorStyles.toolbarSearchField);

        _rolagem = EditorGUILayout.BeginScrollView(_rolagem);
        foreach (var it in _itens)
        {
            if (_busca.Length > 0 && it.Ficha.name.IndexOf(_busca, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField((it.Paleta < 0 ? "  " : "✓ ") + it.Ficha.name, GUILayout.Width(170));
            for (var b = 0; b < Blocos; b++)
            {
                var r = GUILayoutUtility.GetRect(52, 52, GUILayout.Width(52), GUILayout.Height(52));
                EditorGUI.DrawRect(r, b == it.Paleta ? new Color(1f, 0.85f, 0.1f) : new Color(0.22f, 0.22f, 0.22f));
                var dentro = new Rect(r.x + 3, r.y + 3, r.width - 6, r.height - 6);
                EditorGUI.DrawRect(dentro, new Color(0.35f, 0.6f, 0.9f));
                GUI.DrawTexture(dentro, it.Previas[b], ScaleMode.ScaleToFit, true);
                if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
                {
                    it.Paleta = b;
                    SalvarPaletas();
                    Event.current.Use();
                }
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
    }

    // ------------------------------------------------------------ Recorte

    private static Texture2D LerPng(string caminho)
    {
        if (!File.Exists(caminho)) return null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.LoadImage(File.ReadAllBytes(caminho));
        return t;
    }

    private static bool Fundo(Color c) => c.a < 0.1f || (c.g > 0.9f && c.r < 0.15f && c.b < 0.15f); // verde puro da folha

    /// <summary>Recorta <paramref name="n"/> quadros de 16x16 a partir do quadro <paramref name="primeiro"/>, numa tira, sem o fundo verde.</summary>
    private Texture2D Recortar(int slot, int bloco, int primeiro, int n)
    {
        var t = new Texture2D(16 * n, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var h = _folha.height;
        var sx = bloco * 256 + (slot % Colunas) * 32;
        var sy = (slot / Colunas) * 32;
        for (var q = 0; q < n; q++)
        {
            var f = primeiro + q;
            var fx = sx + (f % 2) * 16;
            var fy = sy + (f / 2) * 16;
            for (var x = 0; x < 16; x++)
            for (var y = 0; y < 16; y++)
            {
                var c = _folha.GetPixel(fx + x, h - 1 - (fy + y));
                t.SetPixel(q * 16 + x, 15 - y, Fundo(c) ? new Color(0, 0, 0, 0) : c);
            }
        }
        t.Apply();
        return t;
    }

    private void Gerar(List<Item> itens)
    {
        Directory.CreateDirectory(Saida);
        var sem = itens.Where(i => i.Paleta < 0).ToList();
        if (sem.Count > 0) EscolherAutomatico(sem);
        var feitos = 0;
        foreach (var it in itens)
        {
            var tira = Recortar(it.Slot, it.Paleta, 0, 4);
            var caminho = $"{Saida}/{CatalogoDigimon.Normalizar(it.Ficha.name)}.png";
            File.WriteAllBytes(caminho, tira.EncodeToPNG());
            DestroyImmediate(tira);
            feitos++;
        }
        AssetDatabase.Refresh();
        foreach (var it in itens) Importar($"{Saida}/{CatalogoDigimon.Normalizar(it.Ficha.name)}.png", false);
        SpritesDigimon.LimparCache();
        Debug.Log($"[Sprites DW] {feitos} sprites geradas em {Saida}.");
    }

    private static void Importar(string caminho, bool sprite)
    {
        var imp = AssetImporter.GetAtPath(caminho) as TextureImporter;
        if (imp == null) return;
        imp.textureType = sprite ? TextureImporterType.Sprite : TextureImporterType.Default;
        if (sprite) imp.spriteImportMode = SpriteImportMode.Single; // "Multiple" não carrega com Resources.Load<Sprite>
        imp.filterMode = FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.SaveAndReimport();
    }

    // ------------------------------------------------------------ Paleta automática

    /// <summary>Para cada Digimon, a cópia da folha cujas cores mais parecem com as do modelo 3D.</summary>
    private void EscolherAutomatico(List<Item> itens)
    {
        try
        {
            for (var i = 0; i < itens.Count; i++)
            {
                var it = itens[i];
                EditorUtility.DisplayProgressBar("Sprites DW", "Comparando cores: " + it.Ficha.name, (float)i / itens.Count);
                var alvo = HistogramaModelo(it.Ficha);
                if (alvo == null) { it.Paleta = 0; continue; }
                var melhor = 0;
                var menor = float.MaxValue;
                for (var b = 0; b < Blocos; b++)
                {
                    var tira = Recortar(it.Slot, b, 0, 4);
                    var d = Distancia(alvo, Histograma(tira.GetPixels()));
                    DestroyImmediate(tira);
                    if (d < menor) { menor = d; melhor = b; }
                }
                it.Paleta = melhor;
            }
        }
        finally { EditorUtility.ClearProgressBar(); }
        SalvarPaletas();
    }

    private static float[] HistogramaModelo(DigimonBase ficha)
    {
        RetratoDigimon.LimparCache(ficha, destruir: false);
        var rt = RetratoDigimon.Obter(ficha, 96) as RenderTexture;
        RetratoDigimon.LimparCache(ficha, destruir: false);
        if (rt == null) return null;
        var ant = RenderTexture.active;
        RenderTexture.active = rt;
        var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
        t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        t.Apply();
        RenderTexture.active = ant;
        rt.Release();
        DestroyImmediate(rt);
        var h = Histograma(t.GetPixels());
        DestroyImmediate(t);
        return h;
    }

    /// <summary>
    /// Distribuição de cores: 12 faixas de matiz para as cores vivas e 3 de claridade para as acinzentadas.
    /// Ignora o transparente e o contorno escuro (a sprite tem contorno; o modelo, sombra).
    /// </summary>
    private static float[] Histograma(Color[] px)
    {
        var h = new float[15];
        var total = 0f;
        foreach (var c in px)
        {
            if (c.a < 0.5f || Fundo(c)) continue;
            Color.RGBToHSV(c, out var hue, out var sat, out var val);
            if (val < 0.2f) continue;
            int bin;
            if (sat < 0.22f) bin = 12 + Mathf.Clamp((int)(val * 3f), 0, 2);
            else bin = Mathf.Clamp((int)(hue * 12f), 0, 11);
            h[bin] += 1f;
            total += 1f;
        }
        if (total > 0) for (var i = 0; i < h.Length; i++) h[i] /= total;
        return h;
    }

    private static float Distancia(float[] a, float[] b)
    {
        var d = 0f;
        for (var i = 0; i < a.Length; i++) d += Mathf.Abs(a[i] - b[i]);
        return d;
    }

    private static Dictionary<string, int> LerPaletas()
    {
        var d = new Dictionary<string, int>();
        if (!File.Exists(ArquivoPaletas)) return d;
        foreach (var l in File.ReadAllLines(ArquivoPaletas))
        {
            var p = l.Split('=');
            if (p.Length == 2 && int.TryParse(p[1].Trim(), out var v)) d[p[0].Trim()] = v;
        }
        return d;
    }

    private void SalvarPaletas()
    {
        var linhas = _itens.Where(i => i.Paleta >= 0).Select(i => CatalogoDigimon.Normalizar(i.Ficha.name) + "=" + i.Paleta);
        File.WriteAllLines(ArquivoPaletas, linhas);
    }

    // ------------------------------------------------------------ Fundo do retrato da HUD

    /// <summary>Margem (em pixels da imagem do painel, que tem o dobro da medida do Figma) entre a borda e a paisagem.</summary>
    private const int RespiroMascara = 12;

    /// <summary>Encolhe a área opaca da máscara <paramref name="r"/> pixels para dentro (erosão quadrada, por linhas e colunas).</summary>
    private static void Encolher(Color[] px, int w, int h, int r)
    {
        var cheio = new bool[w * h];
        for (var i = 0; i < px.Length; i++) cheio[i] = px[i].a > 0.5f;
        var tmp = new bool[w * h];
        // Horizontal: fica cheio só se todos os vizinhos até r para os lados estiverem cheios.
        for (var y = 0; y < h; y++)
        {
            var corrida = 0; // quantos cheios seguidos até aqui (vindo da esquerda)
            var esq = new int[w];
            for (var x = 0; x < w; x++) { corrida = cheio[y * w + x] ? corrida + 1 : 0; esq[x] = corrida; }
            corrida = 0;
            for (var x = w - 1; x >= 0; x--)
            {
                corrida = cheio[y * w + x] ? corrida + 1 : 0;
                tmp[y * w + x] = esq[x] > r && corrida > r;
            }
        }
        // Vertical, sobre o resultado horizontal.
        for (var x = 0; x < w; x++)
        {
            var corrida = 0;
            var baixo = new int[h];
            for (var y = 0; y < h; y++) { corrida = tmp[y * w + x] ? corrida + 1 : 0; baixo[y] = corrida; }
            corrida = 0;
            for (var y = h - 1; y >= 0; y--)
            {
                corrida = tmp[y * w + x] ? corrida + 1 : 0;
                cheio[y * w + x] = baixo[y] > r && corrida > r;
            }
        }
        for (var i = 0; i < px.Length; i++) px[i] = cheio[i] ? Color.white : new Color(1, 1, 1, 0);
    }

    // ------------------------------------------------------------ Balões de necessidade (estilo Digimon World)

    private const string FolhaBaloes = "Assets/Arte/DigimonWorld/baloes_dw.png";
    public const string SaidaBaloes = "Assets/Resources/UI/Baloes";

    /// <summary>
    /// Recorta da folha de balões do Digimon World (ripada por Romsstar) o balão de fala e as animações de cada
    /// necessidade, em tiras de quadros 16x16: carne (fome), cocô, sono (Zzz) e gotas (triste).
    /// O fundo cinza claro da folha vira transparente.
    /// </summary>
    [MenuItem("Tools/Digimon Nexus/Gerar balões de necessidade")]
    public static void GerarBaloes()
    {
        var folha = LerPng(FolhaBaloes);
        if (folha == null) { Debug.LogError("[Balões] Falta " + FolhaBaloes); return; }
        Directory.CreateDirectory(SaidaBaloes);
        var fundo = folha.GetPixel(0, folha.height - 1);

        // Retângulos na folha (x, y a partir de cima, largura, altura).
        Salvar("balao", folha, fundo, 31, 33, new RectInt(4, 5, 31, 33));
        Salvar("carne", folha, fundo, 16, 16, new RectInt(44, 5, 16, 16), new RectInt(60, 5, 16, 16), new RectInt(76, 5, 16, 16), new RectInt(92, 5, 16, 16));
        Salvar("coco", folha, fundo, 16, 16, new RectInt(44, 45, 16, 16), new RectInt(60, 45, 16, 16), new RectInt(76, 45, 16, 16));
        Rosa($"{SaidaBaloes}/coco.png"); // o cocô do jogo é rosa (Care e ataques)
        Salvar("triste", folha, fundo, 16, 16, new RectInt(44, 66, 5, 5), new RectInt(59, 66, 7, 9), new RectInt(76, 66, 5, 12), new RectInt(92, 66, 5, 14));

        // Sono: os três "Z" (grande, médio, pequeno) subindo na diagonal, aparecendo um de cada vez.
        var zs = new[] { new RectInt(117, 66, 6, 7), new RectInt(128, 66, 5, 6), new RectInt(138, 66, 4, 5) };
        var ondeZ = new[] { new Vector2Int(1, 8), new Vector2Int(7, 4), new Vector2Int(12, 0) }; // canto de cima à esquerda no quadro
        var sono = new Texture2D(16 * 4, 16, TextureFormat.RGBA32, false);
        Limpar(sono);
        for (var q = 0; q < 4; q++)
            for (var z = 0; z < Mathf.Min(q + 1, 3); z++)
                Copiar(folha, fundo, zs[z], sono, q * 16 + ondeZ[z].x, ondeZ[z].y);
        sono.Apply();
        File.WriteAllBytes($"{SaidaBaloes}/sono.png", sono.EncodeToPNG());

        AssetDatabase.Refresh();
        foreach (var n in new[] { "balao", "carne", "coco", "triste", "sono" }) Importar($"{SaidaBaloes}/{n}.png", false);
        Debug.Log("[Balões] Gerados em " + SaidaBaloes);
    }

    /// <summary>Cada retângulo vira um quadro (centralizado na largura, apoiado embaixo) de uma tira.</summary>
    private static void Salvar(string nome, Texture2D folha, Color fundo, int qw, int qh, params RectInt[] quadros)
    {
        var t = new Texture2D(qw * quadros.Length, qh, TextureFormat.RGBA32, false);
        Limpar(t);
        for (var i = 0; i < quadros.Length; i++)
        {
            var r = quadros[i];
            Copiar(folha, fundo, r, t, i * qw + (qw - r.width) / 2, qh - r.height);
        }
        t.Apply();
        File.WriteAllBytes($"{SaidaBaloes}/{nome}.png", t.EncodeToPNG());
    }

    /// <summary>Troca o marrom por rosa (mantém o contorno escuro e o brilho de cada pixel).</summary>
    private static void Rosa(string caminho)
    {
        var t = LerPng(caminho);
        var px = t.GetPixels();
        for (var i = 0; i < px.Length; i++)
        {
            var c = px[i];
            if (c.a < 0.5f) continue;
            Color.RGBToHSV(c, out var h, out var s, out var v);
            if (s < 0.25f || v < 0.2f) continue; // contorno e branco ficam
            var n = Color.HSVToRGB(0.91f, Mathf.Clamp01(s * 0.75f), Mathf.Clamp01(v * 1.15f + 0.05f));
            n.a = c.a;
            px[i] = n;
        }
        t.SetPixels(px);
        t.Apply();
        File.WriteAllBytes(caminho, t.EncodeToPNG());
    }

    private static void Limpar(Texture2D t)
    {
        var vazio = new Color[t.width * t.height];
        t.SetPixels(vazio);
    }

    /// <summary>Copia um retângulo da folha (y de cima) para a textura (dx, dy de cima), sem o fundo.</summary>
    private static void Copiar(Texture2D folha, Color fundo, RectInt r, Texture2D destino, int dx, int dy)
    {
        for (var x = 0; x < r.width; x++)
        for (var y = 0; y < r.height; y++)
        {
            var c = folha.GetPixel(r.x + x, folha.height - 1 - (r.y + y));
            if (Mathf.Abs(c.r - fundo.r) + Mathf.Abs(c.g - fundo.g) + Mathf.Abs(c.b - fundo.b) < 0.06f) continue;
            destino.SetPixel(dx + x, destino.height - 1 - (dy + y), c);
        }
    }

    /// <summary>
    /// Recorta a paisagem pixelada para o quadro do retrato da HUD e gera a máscara no formato do quadro
    /// (a parte azul "em torre" da barra do parceiro, sem a borda branca).
    /// </summary>
    public static void GerarFundoRetrato()
    {
        var paisagem = LerPng(PaisagemOriginal);
        var painel = LerPng(PainelHud);
        if (paisagem == null || painel == null) { Debug.LogError("[Sprites DW] Faltam " + PaisagemOriginal + " ou " + PainelHud); return; }

        // Paisagem: um recorte do meio (céu, montanhas e campo), na proporção do quadro (157 x 171).
        const float proporcao = 157f / 171f;
        var ch = Mathf.RoundToInt(paisagem.height * 0.68f);
        var cw = Mathf.RoundToInt(ch * proporcao);
        var x0 = (paisagem.width - cw) / 2;
        var y0 = Mathf.RoundToInt(paisagem.height * 0.06f); // de baixo para cima: tira um pouco do chão
        var recorte = new Texture2D(cw, ch, TextureFormat.RGBA32, false);
        recorte.SetPixels(paisagem.GetPixels(x0, y0, cw, ch));
        recorte.Apply();
        File.WriteAllBytes(SaidaPaisagem, recorte.EncodeToPNG());

        // Máscara: pixels azuis da "torre" do painel (até onde começa a faixa de baixo).
        var mw = painel.width;
        var mh = painel.height;
        var mascara = new Texture2D(mw, mh, TextureFormat.RGBA32, false);
        var limiteX = Mathf.RoundToInt(mw * 333f / 1996f);
        var px = painel.GetPixels();
        var saida = new Color[px.Length];
        for (var y = 0; y < mh; y++)
        for (var x = 0; x < mw; x++)
        {
            var c = px[y * mw + x];
            var azul = c.a > 0.9f && c.b > 0.75f && c.r < 0.45f;
            saida[y * mw + x] = azul && x < limiteX ? Color.white : new Color(1, 1, 1, 0);
        }
        // Respiro: a imagem fica um pouco para dentro da borda branca, com uma faixa do azul do painel em volta.
        Encolher(saida, mw, mh, RespiroMascara);
        mascara.SetPixels(saida);
        mascara.Apply();
        File.WriteAllBytes(SaidaMascara, mascara.EncodeToPNG());

        AssetDatabase.Refresh();
        Importar(SaidaPaisagem, true);
        Importar(SaidaMascara, true);
        Debug.Log("[Sprites DW] Fundo do retrato gerado.");
    }
}
