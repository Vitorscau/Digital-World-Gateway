using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Sprites V-Pet coloridas (biblioteca do Google Drive:
/// https://drive.google.com/drive/folders/1EgoXHwlXNiurD4X_9WEgoyzm9OuWf_tf — só as pastas coloridas).
/// As folhas baixadas ficam em Assets/Arte/VPet/Completos (48x64, 12 quadros de 16x16) e
/// Assets/Arte/VPet/SoParado (16x16, só o quadro parado).
/// "Instalar" copia para Resources/Digimons/SpritesVPet as de cada espécie do jogo (com o nome do jogo).
/// Elas têm prioridade sobre as do Digimon World (SpritesDW).
/// A biblioteca usa muitos nomes japoneses: <see cref="Apelidos"/> liga os nomes do jogo aos dela.
/// </summary>
public static class EditorSpritesVPet
{
    public const string PastaCompletos = "Assets/Arte/VPet/Completos";
    public const string PastaSoParado = "Assets/Arte/VPet/SoParado";
    private const string Saida = "Assets/Resources/" + SpritesDigimon.PastaVPet;

    /// <summary>Nome no jogo → nome na biblioteca (quando são diferentes).</summary>
    public static readonly Dictionary<string, string> Apelidos = new Dictionary<string, string>
    {
        { "AeroVeedramon", "AeroV-dramon" }, { "Armageddemon", "Armagemon" }, { "Beelzemon", "Beelzebumon" },
        { "Beelzemon_Blast_Mode", "Beelzebumon_Blast" }, { "Beelzemon_X", "Beelzebumon_X" }, { "Belphemon_Rage_Mode", "Belphemon_Rage" },
        { "Biyomon", "Piyomon" }, { "BlackGarurumon", "Garurumon_Black" }, { "BlackGatomon", "BlackTailmon" },
        { "BlackMetalGarurumon", "MetalGarurumon_Black" }, { "BlackGreymon", "Greymon_Black" }, { "BlackMetalGreymon", "MetalGreymon_Black" },
        { "Bukamon", "Pukamon" }, { "Chaosdromon", "Chaosdramon" }, { "ChaosGallantmon", "ChaosDukemon" }, { "Chibomon", "Chicomon" },
        { "Craniamon_X", "Craniummon_X" }, { "Daemon", "Demon" }, { "DemiDevimon", "PicoDevimon" }, { "DemiVeemon", "Chibimon" },
        { "ExVeemon", "XV-mon" }, { "Frigimon", "Yukidarumon" }, { "Gallantmon", "Dukemon" }, { "Gallantmon_X", "Dukemon_X" },
        { "Gallantmon_Crimson_Mode", "Dukemon_Crimson" }, { "Gargomon", "Galgomon" }, { "Gatomon", "Tailmon" },
        { "Growlmon", "Growmon" }, { "WarGrowlmon", "MegaloGrowmon" }, { "HerculesKabuterimon", "HerakleKabuterimon" },
        { "IceLeomon", "Panjyamon" }, { "Imperialdramon_Fighter_Mode", "Imperialdramon_Fighter" },
        { "Imperialdramon_Paladin_Mode", "Imperialdramon_Paladin" }, { "Kentaurosmon_X", "Sleipmon_X" }, { "Kimeramon", "Chimairamon" },
        { "Lucemon_Chaos_Mode", "Lucemon_Falldown" }, { "Machinedramon", "Mugendramon" }, { "MagnaAngemon", "HolyAngemon" },
        { "Magnadramon", "Holydramon" }, { "MegaKabuterimon", "AtlurKabuterimon_Red" }, { "Meicrackmon_Vicious_Mode", "Meicrackmon_Vicious" },
        { "Millenniummon", "Millenniumon" }, { "Motimon", "Mochimon" }, { "Omnimon", "Omegamon" }, { "Omnimon_Alter_S", "Omegamon_Alter-S" },
        { "Omnimon_Alter_B", "Omegamon_Alter-B" }, { "Omnimon_X", "Omegamon_X" }, { "Omnimon_Zwart", "Omegamon_Zwart" },
        { "Omnimon_Zwart_D", "Omegamon_Zwart_D" }, { "Omnimon_Merciful_Mode", "Omegamon_Merciful" },
        { "Phoenixmon", "Hououmon" }, { "Pichimon", "Pitchmon" }, { "Piedmon", "Piemon" }, { "Piximon", "Piccolomon" },
        { "PlatinumSukamon", "PlatinumScumon" }, { "Puppetmon", "Pinochimon" }, { "Cherrymon", "Jureimon" },
        { "Rosemon_Burst_Mode", "Rosemon_Burst" }, { "RustTyranomon", "RustTyrannomon" }, { "Salamon", "Plotmon" },
        { "ShogunGekomon", "TonosamaGekomon" }, { "SkullMeramon", "DeathMeramon" }, { "Sorcermon", "Sorcerymon" },
        { "Sukamon", "Scumon" }, { "Syakomon", "Shakomon" }, { "UlforceVeedramon", "UlforceV-dramon" },
        { "UlforceVeedramon_X", "UlforceV-dramon_X" }, { "Veedramon", "V-dramon" }, { "Veemon", "V-mon" },
        { "Vegiemon", "Vegimon" }, { "Wizardmon", "Wizarmon" }, { "Yokomon", "Pyocomon" },
        { "ShadowWereGarurumon", "WereGarurumon_Black" }, { "ShineGreymon_Burst_Mode", "ShineGreymon_Burst" },
        { "ShineGreymon_Ruin_Mode", "ShineGreymon_Ruin" }, { "MirageGaogamon_Burst_Mode", "MirageGaogamon_Burst" },
        { "Ravemon_Burst_Mode", "Ravmon_Burst" }, { "Ophanimon_Falldown_Mode", "Ophanimon_Falldown" },
        { "Leopardmon_Leopard_Mode", "Duftmon_Leopard" }, { "Leopardmon_X", "Duftmon_X" }, { "GrapLeomon", "Grappleomon" },
        { "Armadillomon", "Armadimon" }, { "DoruGreymon", "DORUguremon" }, { "GranLocomon", "GrandLocomon" },
        { "Belphemon_Sleep_Mode", "Belphemon_Sleep" }, { "Crusadermon", "LordKnightmon" },
    };

    /// <summary>Nomes da biblioteca que servem para a espécie (o próprio nome e o apelido), já normalizados.</summary>
    public static IEnumerable<string> Nomes(DigimonBase f)
    {
        yield return CatalogoDigimon.Normalizar(f.name);
        if (!string.IsNullOrEmpty(f.Name)) yield return CatalogoDigimon.Normalizar(f.Name);
        if (Apelidos.TryGetValue(f.name, out var a)) yield return CatalogoDigimon.Normalizar(a);
    }

    [MenuItem("Tools/Digimon Nexus/Sprites V-Pet/Instalar sprites baixadas")]
    public static void Instalar()
    {
        var completos = Indice(PastaCompletos);
        var soParado = Indice(PastaSoParado);
        Directory.CreateDirectory(Saida);
        int c = 0, p = 0;
        var faltam = new List<string>();
        foreach (var f in CatalogoDigimon.Todos.Where(x => x != null && x.Prefab != null).Distinct())
        {
            string origem = null;
            foreach (var n in Nomes(f))
                if (completos.TryGetValue(n, out origem)) break;
            var completa = origem != null;
            if (origem == null)
                foreach (var n in Nomes(f))
                    if (soParado.TryGetValue(n, out origem)) break;
            var destino = $"{Saida}/{CatalogoDigimon.Normalizar(f.name)}.png";
            if (origem == null) { faltam.Add(f.name); continue; }
            File.Copy(origem, destino, true);
            if (completa) c++; else p++;
        }
        AssetDatabase.Refresh();
        foreach (var arq in Directory.GetFiles(Saida, "*.png")) Importar(arq.Replace('\\', '/'));
        SpritesDigimon.LimparCache();
        Debug.Log($"[Sprites V-Pet] {c} com animação, {p} só parado. Sem sprite V-Pet ({faltam.Count}): {string.Join(", ", faltam)}");
    }

    private static Dictionary<string, string> Indice(string pasta)
    {
        var d = new Dictionary<string, string>();
        if (!Directory.Exists(pasta)) return d;
        foreach (var arq in Directory.GetFiles(pasta, "*.png"))
        {
            var chave = CatalogoDigimon.Normalizar(Path.GetFileNameWithoutExtension(arq));
            if (!d.ContainsKey(chave)) d[chave] = arq;
        }
        return d;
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
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.SaveAndReimport();
    }
}
