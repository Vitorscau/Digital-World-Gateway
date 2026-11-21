using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Folhas de fotos para conferir prefabs de Digimon (pose idle aplicada no Animator, esteja ele na raiz ou num filho
/// "Corpo"), 10 por linha. Usado ao importar modelos novos para achar outline vermelho e modelos deitados.
/// </summary>
public static class FotosConferencia
{
    /// <summary>Gera folha_N.png e folhas.txt (posição -> nome) em <paramref name="saida"/>.</summary>
    public static void Folhas(IList<(string nome, GameObject prefab)> lista, string saida, int lado = 192, float giro = 200f, System.Action<GameObject> ajustar = null, string pose = "idle", float tempo = 0f)
    {
        const int colunas = 10, porFolha = 60;
        Directory.CreateDirectory(saida);
        var nomes = new System.Text.StringBuilder();
        for (var f = 0; f * porFolha < lista.Count; f++)
        {
            var parte = lista.Skip(f * porFolha).Take(porFolha).ToList();
            var linhas = Mathf.CeilToInt(parte.Count / (float)colunas);
            var folha = new Texture2D(colunas * lado, linhas * lado, TextureFormat.RGBA32, false);
            folha.SetPixels32(Enumerable.Repeat(new Color32(40, 40, 48, 255), folha.width * folha.height).ToArray());
            nomes.AppendLine($"--- folha {f + 1}");
            for (var i = 0; i < parte.Count; i++)
            {
                nomes.AppendLine($"{i / colunas + 1}.{i % colunas + 1} {parte[i].nome}");
                var foto = Foto(parte[i].prefab, lado, giro, ajustar, pose, tempo);
                if (foto == null) continue;
                folha.SetPixels((i % colunas) * lado, folha.height - (i / colunas + 1) * lado, lado, lado, foto.GetPixels());
                Object.DestroyImmediate(foto);
            }
            folha.Apply();
            File.WriteAllBytes(Path.Combine(saida, $"folha_{f + 1}.png"), folha.EncodeToPNG());
            Object.DestroyImmediate(folha);
        }
        File.WriteAllText(Path.Combine(saida, "folhas.txt"), nomes.ToString());
    }

    public static Texture2D Foto(GameObject prefab, int lado, float giro = 200f, System.Action<GameObject> ajustar = null, string pose = "idle", float tempo = 0f)
    {
        var suporte = new GameObject("Suporte");
        suporte.transform.position = new Vector3(0, -5000, 0);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, suporte.transform);
        go.transform.localPosition = Vector3.zero;
        try
        {
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
            ajustar?.Invoke(go);
            var anim = go.GetComponentInChildren<Animator>();
            var ctrl = anim != null ? anim.runtimeAnimatorController : null;
            var idle = ctrl != null ? (ctrl.animationClips.FirstOrDefault(c => c.name == pose) ?? ctrl.animationClips.FirstOrDefault(c => c.name.Contains(pose))) : null;
            if (idle != null) idle.SampleAnimation(anim.gameObject, idle.length * tempo);
            suporte.transform.rotation = Quaternion.Euler(0, giro, 0);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;

            var b = new Bounds();
            var ok = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (!ok) { b = r.bounds; ok = true; } else b.Encapsulate(r.bounds);
            }
            if (!ok) return null;
            var tam = Mathf.Max(b.size.y, b.size.x, b.size.z * 0.6f);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.enabled = false;
            cam.cullingMask = 1 << 31;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.16f, 0.19f, 1f);
            cam.fieldOfView = 26f;
            var dist = tam * 0.62f / Mathf.Tan(13f * Mathf.Deg2Rad);
            cam.nearClipPlane = dist * 0.01f;
            cam.farClipPlane = dist * 10f;
            // Câmera na altura do chão do modelo + um pouco: mostra se ele está de pé (pés embaixo) ou deitado.
            cam.transform.position = b.center + new Vector3(0, tam * 0.08f, -dist);
            cam.transform.LookAt(b.center);
            var luz = new GameObject("Luz").AddComponent<Light>();
            luz.type = LightType.Directional;
            luz.cullingMask = 1 << 31;
            luz.transform.rotation = Quaternion.Euler(40, 20, 0);
            var rt = RenderTexture.GetTemporary(lado, lado, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(lado, lado, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, lado, lado), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(cam.gameObject);
            Object.DestroyImmediate(luz.gameObject);
            return tex;
        }
        finally { Object.DestroyImmediate(suporte); }
    }
}
