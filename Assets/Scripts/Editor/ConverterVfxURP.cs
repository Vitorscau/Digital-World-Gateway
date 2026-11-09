using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Os efeitos da Hovl Studio (Magic Effects FREE) vêm com o shader "Particles/Standard Unlit" do pipeline antigo,
/// que não desenha nada no URP. Isto troca para "Universal Render Pipeline/Particles/Unlit", mantendo textura,
/// cor e o tipo de mistura (aditiva ou transparente).
/// </summary>
public static class ConverterVfxURP
{
    private const string Pasta = "Assets/Hovl Studio";

    [MenuItem("Tools/Digimon Nexus/Converter VFX da Hovl para URP")]
    public static void Converter()
    {
        var urp = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (urp == null) { Debug.LogError("[VFX] Shader de partículas do URP não encontrado."); return; }
        var feitos = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { Pasta }))
        {
            var caminho = AssetDatabase.GUIDToAssetPath(g);
            var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
            if (m == null || m.shader == null || m.shader.name != "Particles/Standard Unlit") continue;

            var tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            var escala = m.HasProperty("_MainTex") ? m.GetTextureScale("_MainTex") : Vector2.one;
            var desloc = m.HasProperty("_MainTex") ? m.GetTextureOffset("_MainTex") : Vector2.zero;
            var cor = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white;
            var aditivo = m.HasProperty("_DstBlend") && Mathf.Approximately(m.GetFloat("_DstBlend"), (float)BlendMode.One);

            // Sem o Bloom do pacote, cores muito acima de 1 viram manchas brancas: limita o brilho.
            var maior = Mathf.Max(cor.r, cor.g, cor.b);
            if (maior > 1.6f) { var k = 1.6f / maior; cor = new Color(cor.r * k, cor.g * k, cor.b * k, cor.a); }

            Undo.RecordObject(m, "Converter VFX para URP");
            m.shader = urp;
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", escala);
            m.SetTextureOffset("_BaseMap", desloc);
            m.SetColor("_BaseColor", cor);
            m.SetFloat("_Surface", 1f); // transparente
            m.SetFloat("_Blend", aditivo ? 2f : 0f); // 2 = aditivo, 0 = alfa
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", aditivo ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", aditivo ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f); // dos dois lados (os efeitos giram)
            m.shaderKeywords = new string[0];
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            feitos++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[VFX] {feitos} materiais da Hovl convertidos para URP.");
    }
}
