using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Salva em Assets/Resources/MateriaisBuild os materiais-modelo que o jogo copia em vez de montar por código
/// (ver MateriaisBuild). Assim as variações de shader que eles usam (transparente, aditivo, cor por vértice) entram no
/// build do celular. Roda sozinho antes de cada build e pelo menu.
/// </summary>
public class GerarMateriaisBuild : IPreprocessBuildWithReport
{
    private const string Pasta = "Assets/Resources/" + MateriaisBuild.Pasta;

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report) => Gerar();

    [MenuItem("Tools/Digimon Nexus/Gerar materiais do build")]
    public static void Gerar()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(Pasta)) AssetDatabase.CreateFolder("Assets/Resources", MateriaisBuild.Pasta);

        Salvar("ParticulaBatalha", () => EfeitosBatalha.CriarMaterialBase(true));
        Salvar("ParticulaBatalhaAlfa", () => EfeitosBatalha.CriarMaterialBase(false));
        Salvar("ArenaRede_Linhas", ArenaRede.CriarMaterialLinhas);
        Salvar("SemLuz", () => Formas.CriarSemLuz(false));
        Salvar("SemLuzTransparente", () => Formas.CriarSemLuz(true));
        AssetDatabase.SaveAssets();
        Debug.Log("[MateriaisBuild] Modelos salvos em " + Pasta);
    }

    private static void Salvar(string nome, Func<Material> criar)
    {
        var novo = criar();
        novo.name = nome;
        var caminho = Pasta + "/" + nome + ".mat";
        var existente = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (existente == null)
        {
            AssetDatabase.CreateAsset(novo, caminho);
            return;
        }
        // Mesmo arquivo (mesmo GUID): só atualiza o conteúdo.
        EditorUtility.CopySerialized(novo, existente);
        existente.name = nome;
        EditorUtility.SetDirty(existente);
        UnityEngine.Object.DestroyImmediate(novo);
    }
}
