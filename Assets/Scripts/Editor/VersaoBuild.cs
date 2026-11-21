using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Número da build: sobe 1 a cada build gerada e fica em Resources/versao_build.txt ("numero|data"). O jogo lê esse
/// número (VersaoJogo) e compara com o publicado no Firestore para avisar quando o APK está desatualizado.
/// Também vira o versionCode do Android e o último número da versão ("0.2.N").
/// </summary>
public class VersaoBuild : IPreprocessBuildWithReport
{
    public const string Caminho = "Assets/Resources/versao_build.txt";

    public int callbackOrder => -10;

    public void OnPreprocessBuild(BuildReport report) => Subir();

    public static int Atual()
    {
        if (!File.Exists(Caminho)) return 0;
        var texto = File.ReadAllText(Caminho).Trim();
        var bar = texto.IndexOf('|');
        return int.TryParse(bar >= 0 ? texto.Substring(0, bar) : texto, out var n) ? n : 0;
    }

    /// <summary>Próximo número de build (grava o arquivo e a versão do Android).</summary>
    public static void Subir()
    {
        // Nunca abaixo do versionCode atual (a Play Store só aceita números maiores).
        var n = Mathf.Max(Atual(), PlayerSettings.Android.bundleVersionCode) + 1;
        Directory.CreateDirectory(Path.GetDirectoryName(Caminho));
        File.WriteAllText(Caminho, $"{n}|{DateTime.Now:yyyy-MM-dd HH:mm}");
        AssetDatabase.ImportAsset(Caminho);
        PlayerSettings.Android.bundleVersionCode = n;
        var partes = PlayerSettings.bundleVersion.Split('.');
        PlayerSettings.bundleVersion = (partes.Length >= 2 ? partes[0] + "." + partes[1] : "0.2") + "." + n; // ex.: 0.2.12
        Debug.Log($"[Versão] Build {n} (versão {PlayerSettings.bundleVersion}).");
    }

    [MenuItem("Tools/Digimon Nexus/Versão: mostrar build atual")]
    private static void Mostrar() => EditorUtility.DisplayDialog("Versão", $"Build atual: {Atual()}\nVersão: {PlayerSettings.bundleVersion}", "OK");
}
