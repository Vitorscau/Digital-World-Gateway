using UnityEditor;
using UnityEngine;

/// <summary>
/// Ícones dos itens (pixel art do Digimon World 1) em Resources/UI/Itens: sprite único, filtro Point
/// (pixels nítidos), sem mipmap e sem compressão.
/// </summary>
public class ImportadorIconesItens : AssetPostprocessor
{
    private const string Pasta = "Assets/Resources/UI/Itens/";
    private const string PastaTipos = "Assets/Resources/UI/Tipos/"; // Vírus/Data/Vacina/Free na cor de cada elemento
    private const string PastaHud = "Assets/Resources/UI/Batalha/";  // formas do HUD da batalha (Figma), brancas para pintar

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Pasta) && !assetPath.StartsWith(PastaTipos) && !assetPath.StartsWith(PastaHud)) return;
        var imp = (TextureImporter)assetImporter;
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        // Formas do HUD da batalha aparecem num tamanho quebrado (1,5x): filtro suave para não serrilhar.
        imp.filterMode = assetPath.StartsWith(PastaHud) ? FilterMode.Bilinear : FilterMode.Point;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.npotScale = TextureImporterNPOTScale.None;
    }
}
