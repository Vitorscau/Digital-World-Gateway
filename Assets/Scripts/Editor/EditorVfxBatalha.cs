using UnityEditor;
using UnityEngine;

/// <summary>
/// Cria (ou completa) Resources/VFX/VfxBatalha.asset com os efeitos padrão dos pacotes importados.
/// Chaves que já existem no asset não são mexidas (o que foi ajustado no Inspector fica).
/// </summary>
public static class EditorVfxBatalha
{
    private const string Caminho = "Assets/Resources/VFX/VfxBatalha.asset";
    private const string CFXR = "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/";
    private const string Hovl = "Assets/Hovl Studio/Magic effects pack/Prefabs/";
    private const string Eric = "Assets/Eric VFX Studio/Free Game VFX/Prefab/";

    // chave, prefab, escala, duração
    private static readonly (string, string, float, float)[] Padrao =
    {
        // Impacto de cada elemento (no alvo, quando o golpe acerta).
        ("impacto_Fire", CFXR + "Fire/CFXR3 Hit Fire B (Air).prefab", 0.9f, 2f),
        ("impacto_Water", CFXR + "Liquids/CFXR Water Splash (Smaller).prefab", 1f, 2f),
        ("impacto_Plant", CFXR + "Nature/CFXR3 Hit Leaves A (Lit).prefab", 0.9f, 2f),
        ("impacto_Electric", Hovl + "Hits and explosions/Electro hit.prefab", 0.6f, 2f),
        ("impacto_Earth", Hovl + "Hits and explosions/Stones hit.prefab", 0.6f, 2f),
        ("impacto_Wind", Hovl + "Smoke effects/Dust puff.prefab", 0.6f, 2f),
        ("impacto_Light", Hovl + "Hits and explosions/Holy hit.prefab", 0.6f, 2f),
        ("impacto_Dark", Eric + "FX_Purple_Hit_02.prefab", 0.8f, 2f),
        ("impacto_Neutral", CFXR + "Impacts/CFXR Hit D 3D (Yellow).prefab", 0.9f, 2f),
        // Estilos.
        ("explosao", CFXR + "Explosions/CFXR Explosion 1.prefab", 0.8f, 3f),
        ("projetil_Fire", CFXR + "Fire/CFXR4 Sun.prefab", 0.55f, 3f), // bola de fogo (o FX_Fireball parecia meteoro)
        ("meteoro", Eric + "FX_Fireball.prefab", 0.5f, 3f), // bola de meteoro (Pyro Sphere)
        ("sopro_Fire", CFXR + "Fire/CFXR Fire Breath.prefab", 0.8f, 2f),
        ("pilar", Eric + "FX_LightPillar.prefab", 0.6f, 2.5f),
        ("tremor", CFXR + "Impacts/CFXR2 Ground Hit.prefab", 0.6f, 2.5f),
        ("corte", CFXR + "Sword Trails/Plain/CFXR4 Sword Hit PLAIN (Cross).prefab", 0.8f, 2f),
        ("corte_Fire", CFXR + "Sword Trails/Fire/CFXR4 Sword Hit FIRE (Cross).prefab", 0.8f, 2f),
        ("corte_Water", CFXR + "Sword Trails/Ice/CFXR4 Sword Hit ICE (Cross).prefab", 0.8f, 2f),
        ("relampago", CFXR + "Electric/CFXR3 Hit Electric C (Air).prefab", 0.9f, 2f),
        ("aura", Hovl + "Character auras/Buff.prefab", 0.5f, 2.5f),
        ("fogo_corpo", CFXR + "Fire/CFXR Fire.prefab", 1.1f, 6f), // chama cartoon saindo do corpo (Fire Rocket)
    };

    [MenuItem("Tools/Digimon Nexus/VFX de batalha (criar ou completar)")]
    public static void CriarOuCompletar()
    {
        var lib = AssetDatabase.LoadAssetAtPath<VfxBatalha>(Caminho);
        if (lib == null)
        {
            System.IO.Directory.CreateDirectory("Assets/Resources/VFX");
            lib = ScriptableObject.CreateInstance<VfxBatalha>();
            AssetDatabase.CreateAsset(lib, Caminho);
        }
        var novos = 0;
        foreach (var (chave, prefab, escala, duracao) in Padrao)
        {
            if (lib.Itens.Exists(i => i.Chave == chave)) continue;
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            if (go == null) { Debug.LogWarning("[VFX] Não achei " + prefab); continue; }
            lib.Itens.Add(new VfxBatalha.Item { Chave = chave, Prefab = go, Escala = escala, Duracao = duracao });
            novos++;
        }
        EditorUtility.SetDirty(lib);
        AssetDatabase.SaveAssets();
        Selection.activeObject = lib;
        Debug.Log($"[VFX] {novos} efeitos adicionados em {Caminho}.");
    }
}
