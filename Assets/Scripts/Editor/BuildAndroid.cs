using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Build Android sem abrir o editor (linha de comando):
/// Unity.exe -batchmode -quit -projectPath &lt;projeto&gt; -executeMethod BuildAndroid.Gerar -logFile Builds/build_log.txt
/// Gera Builds/DigimonGateway.apk e escreve o resumo em Builds/ultimo_build.txt (termina com "FIM &lt;resultado&gt;").
/// Também em Tools/Digimon Nexus/Gerar build Android.
/// </summary>
public static class BuildAndroid
{
    private const string Saida = "Builds/ultimo_build.txt";

    [MenuItem("Tools/Digimon Nexus/Gerar build Android")]
    public static void Gerar()
    {
        Directory.CreateDirectory("Builds");
        File.WriteAllText(Saida, "INICIO " + System.DateTime.Now + "\n");
        var cenas = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var op = new BuildPlayerOptions { scenes = cenas, locationPathName = "Builds/DigimonGateway.apk", target = BuildTarget.Android, options = BuildOptions.None };
        BuildReport r;
        try { r = BuildPipeline.BuildPlayer(op); }
        catch (System.Exception e)
        {
            File.AppendAllText(Saida, "Excecao: " + e + "\nFIM Failed\n");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }
        var s = r.summary;
        var erros = r.steps.SelectMany(x => x.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception).Select(m => m.content).Take(30);
        var versao = File.Exists("Assets/Resources/versao_build.txt") ? File.ReadAllText("Assets/Resources/versao_build.txt").Trim() : "?";
        File.AppendAllText(Saida, string.Join("\n", erros) + "\nFIM " + s.result + "\nTempo: " + s.totalTime + "\nErros: " + s.totalErrors +
            "  Avisos: " + s.totalWarnings + "\nTamanho: " + (s.totalSize / (1024 * 1024)) + " MB\nVersao: " + PlayerSettings.bundleVersion + " " + versao + "\n");
        if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
    }
}
