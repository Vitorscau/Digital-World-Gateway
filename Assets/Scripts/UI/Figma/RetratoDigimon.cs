using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gera o retrato de um Digimon (foto do modelo 3D com fundo transparente) para as telas
/// Profile, Storage e Scan. Cada espécie é fotografada uma vez e guardada.
/// </summary>
public static class RetratoDigimon
{
    private const int Camada = 31; // camada só para as fotos
    private static readonly Dictionary<string, RenderTexture> _cache = new Dictionary<string, RenderTexture>();

    /// <summary>Giro (graus) aplicado ao modelo para ele ficar de frente para a câmera, levemente de lado.</summary>
    public static float Giro = 200f;

    /// <summary>Joga fora as fotos guardadas de uma espécie (ou de todas, com null), para tirar de novo.</summary>
    public static void LimparCache(DigimonBase ficha = null, bool destruir = true)
    {
        var apagar = new List<string>();
        foreach (var k in _cache.Keys)
            if (ficha == null || k.StartsWith(ficha.name + "_")) apagar.Add(k);
        foreach (var k in apagar)
        {
            var rt = _cache[k];
            _cache.Remove(k);
            if (destruir && rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
        }
    }

    public static Texture Obter(DigimonBase ficha, int tamanho = 512)
    {
        if (ficha == null) return null;
        var chave = ficha.name + "_" + tamanho;
        if (_cache.TryGetValue(chave, out var pronta) && pronta != null && pronta.IsCreated()) return pronta;

        var origem = ficha.Prefab;
        if (origem == null) return null;

        // Um objeto pai segura o giro: a animação de pose pode reescrever a rotação do próprio modelo.
        var suporte = new GameObject("RetratoSuporte") { hideFlags = HideFlags.HideAndDontSave }; // não suja a cena (prévia no Editor)
        suporte.transform.position = new Vector3(0, -1000, 0); // não muito longe: precisão dos vértices
        var go = Object.Instantiate(origem, suporte.transform, false);
        go.transform.localPosition = Vector3.zero;
        try
        {
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
            foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
            var anim = go.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.enabled = true;
                if (anim.runtimeAnimatorController == null && ficha.Animator != null)
                    anim.runtimeAnimatorController = ficha.Animator.runtimeAnimatorController;
                anim.applyRootMotion = false;
                anim.Update(0f); // pose parada
            }
            var ajuste = AjusteRetrato.Corpo(ficha); // ajuste da espécie (ferramenta Ajuste de Retrato)
            suporte.transform.rotation = Quaternion.Euler(0, Giro + ajuste.Giro, 0);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Camada;

            // Tamanho padrão (1 unidade de altura): modelos de 1 cm ficariam picotados.
            var bruto = Limites(go, out var temMalha);
            if (temMalha && bruto.size.y > 1e-6f) suporte.transform.localScale = Vector3.one / bruto.size.y;

            // Enquadramento pelo tamanho real do modelo.
            var limites = Limites(go, out var ok);
            if (!ok) return null;
            var altura = Mathf.Max(limites.size.y, limites.size.x * 0.9f);
            var camGo = new GameObject("CameraRetrato") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.cullingMask = 1 << Camada;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.fieldOfView = 26f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = altura * 50f;
            var zoom = Mathf.Max(0.05f, ajuste.Zoom);
            var distancia = altura * 0.6f / zoom / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            // Deslocamento: a câmera anda para o lado contrário (o quadro mostra 1,2 x altura / zoom).
            var quadro = altura * 1.2f / zoom;
            var alvo = limites.center + Vector3.up * altura * 0.02f - new Vector3(ajuste.X, ajuste.Y, 0f) * quadro;
            camGo.transform.position = alvo + new Vector3(0, altura * 0.08f, -distancia);
            camGo.transform.LookAt(alvo);

            var rt = new RenderTexture(tamanho, tamanho, 24, RenderTextureFormat.ARGB32) { name = "Retrato_" + ficha.name, antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;

            var neblina = RenderSettings.fog;
            RenderSettings.fog = false; // o mapa usa névoa; a foto não
            cam.Render();
            RenderSettings.fog = neblina;

            cam.targetTexture = null;
            Object.DestroyImmediate(camGo);
            _cache[chave] = rt;
            return rt;
        }
        finally
        {
            Object.DestroyImmediate(suporte); // leva o modelo junto
        }
    }

    private static Bounds Limites(GameObject go, out bool ok) => LimitesReais(go, out ok);

    /// <summary>
    /// Limites da malha na pose atual (a malha deformada pelos ossos). Os limites comuns de um SkinnedMeshRenderer
    /// vêm do arquivo e não acompanham a pose nem a escala dos ossos: em muitos modelos ficavam bem maiores ou
    /// deslocados, e o retrato saía mal enquadrado.
    /// </summary>
    public static Bounds LimitesReais(GameObject go, out bool ok)
    {
        ok = false;
        var b = new Bounds();
        var malha = new Mesh();
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            if (r is SkinnedMeshRenderer s && s.sharedMesh != null)
            {
                s.BakeMesh(malha, true);
                var m = s.transform.localToWorldMatrix;
                foreach (var v in malha.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    if (float.IsNaN(p.x + p.y + p.z) || float.IsInfinity(p.x + p.y + p.z)) continue;
                    if (!ok) { b = new Bounds(p, Vector3.zero); ok = true; }
                    else b.Encapsulate(p);
                }
            }
            else if (r is MeshRenderer)
            {
                if (!ok) { b = r.bounds; ok = true; }
                else b.Encapsulate(r.bounds);
            }
        }
        Object.DestroyImmediate(malha);
        return b;
    }

    /// <summary>
    /// Ponto para centralizar o rosto: o marcador do centro do rosto que muitos modelos trazem
    /// (CharacterFaceCenterTarget); sem ele, o osso da cabeça (J_head, head...); sem ele, a boca (J_mouth, com o rosto um
    /// pouco acima) ou o pescoço (J_neck, com o rosto mais acima). <paramref name="acima"/> = quanto subir a partir
    /// do osso, em fração do quadro. Null se o modelo não tiver nenhum desses ossos.
    /// </summary>
    public static Transform Rosto(GameObject go, out float acima)
    {
        acima = 0f;
        Transform marcador = null, cabeca = null, boca = null, pescoco = null;
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
        {
            var n = t.name.ToLowerInvariant();
            if (marcador == null && n == "characterfacecentertarget") marcador = t;
            else if (cabeca == null && (n == "j_head" || n == "head" || n == "bip001 head")) cabeca = t;
            else if (boca == null && n == "j_mouth") boca = t;
            else if (pescoco == null && n == "j_neck") pescoco = t;
        }
        if (marcador != null) return marcador;
        if (cabeca != null) return cabeca;
        if (boca != null) { acima = 0.12f; return boca; }
        if (pescoco != null) { acima = 0.28f; return pescoco; }
        return null;
    }
}
