using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Gera Resources/Digimons/indice.txt com o nome de cada ficha (DigimonBase) de Resources/Digimons. A tela de
/// carregamento usa a lista para carregar as fichas aos poucos (Resources.LoadAsync uma a uma), sem travar a tela,
/// e mostrar o progresso de verdade. Roda sozinho antes de cada build e pelo menu.
/// </summary>
public class GerarIndiceDigimons : IPreprocessBuildWithReport
{
    private const string Caminho = "Assets/Resources/Digimons/indice.txt";

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report) => Gerar();

    [MenuItem("Tools/Digimon Nexus/Gerar índice das fichas")]
    public static void Gerar()
    {
        var nomes = AssetDatabase.FindAssets("t:DigimonBase", new[] { "Assets/Resources/Digimons" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => Path.GetDirectoryName(p).Replace('\\', '/') == "Assets/Resources/Digimons") // só as fichas da pasta (Resources.Load usa o caminho)
            .Select(Path.GetFileNameWithoutExtension)
            .OrderBy(n => n, System.StringComparer.Ordinal)
            .ToList();
        var texto = string.Join("\n", nomes) + "\n";
        if (File.Exists(Caminho) && File.ReadAllText(Caminho) == texto) return;
        File.WriteAllText(Caminho, texto);
        AssetDatabase.ImportAsset(Caminho);
        Debug.Log($"[Índice] {nomes.Count} fichas em {Caminho}.");
    }
}
