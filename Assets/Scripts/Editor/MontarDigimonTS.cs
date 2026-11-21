using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Monta Digimon a partir dos modelos do Digimon Story: Time Stranger (FBX "chrNNN.fbx" exportado do Blender, sem
/// animações): malha "outline" (casco de contorno) desligada, materiais OToon (corpo "a01", região dos olhos "b01" nas
/// malhas ".001/.002", olho "e01") e as animações de outro Digimon com o mesmo esqueleto (ex.: Goblimon), copiadas
/// para os ossos deste modelo (rotações iguais; posições na proporção de cada osso).
/// </summary>
public static class MontarDigimonTS
{
    private const string MaterialModelo = "Assets/Characters/Patamon Tsukaimon/Tsukaimon_Cell_Shading_Mat.mat";
    private const string PrefabReferencia = "Assets/Characters/Palmon/Palmon.prefab";
    private const string Ripple = "Assets/Particles/Ripple_PS.prefab";
    private const BindingFlags Privado = BindingFlags.NonPublic | BindingFlags.Static;

    /// <param name="pasta">Pasta do modelo (Assets/Characters/DigimonLinks/Nome).</param>
    /// <param name="fbx">Caminho do FBX do Time Stranger.</param>
    /// <param name="corpo">Textura do corpo (a01). <paramref name="regiaoOlhos"/>: b01. <paramref name="olho"/>: e01.</param>
    /// <param name="animacoesDe">Prefab de onde vêm as animações (mesmo esqueleto).</param>
    /// <param name="extras">Material (trecho do nome, ex.: "_e01") → textura própria, conferido antes das regras padrão.
    /// Texturas de efeito ("chr_f03", chamas) recortam pelo alfa e aparecem dos dois lados.</param>
    public static GameObject Montar(string pasta, string fbx, string nome, DigimonStage estagio, string corpo, string regiaoOlhos, string olho, string animacoesDe,
        Dictionary<string, string> extras = null)
    {
        var fonte = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(fonte);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        try
        {
            go.name = nome;
            go.transform.position = Vector3.zero;
            var animOriginal = go.GetComponent<Animator>();
            if (animOriginal != null) Object.DestroyImmediate(animOriginal);

            // Tudo dentro de um "Corpo" (com o Animator): dá para subir o modelo até o chão sem mexer nos caminhos.
            var c = new GameObject("Corpo").transform;
            c.SetParent(go.transform, false);
            foreach (var filho in go.transform.Cast<Transform>().Where(t => t != c).ToList()) filho.SetParent(c, true);

            // Materiais.
            var modelo = AssetDatabase.LoadAssetAtPath<Material>(MaterialModelo);
            Directory.CreateDirectory(pasta + "/Materials");
            foreach (var r in c.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.name == "outline") { r.gameObject.SetActive(false); continue; } // casco de contorno: deixa o Digimon vermelho
                // Pelo material original: "_eye_" = pupila (p01); "_f01/_f02" = região dos olhos (b01); o resto = corpo (a01).
                var mat = r.sharedMaterial != null ? r.sharedMaterial.name.ToLowerInvariant() : r.name.ToLowerInvariant();
                var extra = extras?.FirstOrDefault(kv => mat.Contains(kv.Key.ToLowerInvariant())).Value;
                var png = extra ?? (mat.Contains("_eye") || r.name.StartsWith("eye_") ? olho : mat.Contains("_f0") ? regiaoOlhos : corpo);
                r.sharedMaterials = Enumerable.Repeat(Material(pasta, png, modelo), r.sharedMaterials.Length).ToArray();
            }

            // Animações do outro Digimon, nos ossos deste; sem doador (esqueleto que não combina com nenhum), geradas aqui.
            var clipes = string.IsNullOrEmpty(animacoesDe) ? AnimacoesGeradas.Gerar(pasta, c) : CopiarAnimacoes(pasta, animacoesDe, c);
            var animator = c.gameObject.AddComponent<Animator>();
            var controller = typeof(ImportarDigimonLinks).GetMethod("Controller", Privado);
            var ac = (UnityEditor.Animations.AnimatorController)controller.Invoke(null, new object[] { pasta, nome.Replace(" ", "_") + "_TS", clipes });
            // Controller que já existia (montagem anterior): cada estado aponta de novo para o clipe do mesmo nome.
            foreach (var st in ac.layers[0].stateMachine.states)
            {
                var clip = clipes.FirstOrDefault(x => x.name == st.state.name);
                if (clip != null) st.state.motion = clip;
            }
            EditorUtility.SetDirty(ac);
            animator.runtimeAnimatorController = ac;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var idle = clipes.FirstOrDefault(x => x.name == "idle");
            if (idle != null) idle.SampleAnimation(c.gameObject, 0f);

            // Tamanho pelo estágio (como o importador), pés no chão, colisor e a ondinha.
            var limites = Limites(go);
            c.localPosition += Vector3.up * -limites.min.y;
            limites = Limites(go);
            var multiplicador = (float)typeof(ImportarDigimonLinks).GetMethod("Multiplicador", Privado).Invoke(null, new object[] { estagio });
            var referencia = Limites((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabReferencia)), true).size.y;
            var escala = referencia * multiplicador / limites.size.y;
            go.transform.localScale = Vector3.one * escala;

            var col = go.AddComponent<CapsuleCollider>();
            col.center = limites.center;
            col.height = limites.size.y;
            col.radius = Mathf.Max(limites.size.x, limites.size.z) * 0.5f;
            col.direction = 1;
            var ripple = AssetDatabase.LoadAssetAtPath<GameObject>(Ripple);
            if (ripple != null)
            {
                var rp = (GameObject)PrefabUtility.InstantiatePrefab(ripple, go.transform);
                rp.transform.localPosition = new Vector3(limites.center.x, limites.min.y + limites.size.y * 0.02f, limites.center.z);
                rp.transform.localRotation = Quaternion.identity;
                rp.transform.localScale = ripple.transform.localScale * (escala / 1346.933f);
            }

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{pasta}/{nome.Replace(" ", "_")}.prefab");
            typeof(ImportarDigimonLinks).GetMethod("Ficha", Privado).Invoke(null, new object[] { nome, prefab, estagio });
            AssetDatabase.SaveAssets();
            return prefab;
        }
        finally { Object.DestroyImmediate(go); }
    }

    private static Material Material(string pasta, string png, Material modelo)
    {
        var caminho = $"{pasta}/Materials/{Path.GetFileNameWithoutExtension(png)}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (m != null) return m;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
        m = new Material(modelo) { name = Path.GetFileNameWithoutExtension(png) };
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        if (Path.GetFileNameWithoutExtension(png).StartsWith("chr_f"))
        {
            // Efeito (chama): recorta pelo alfa em vez de virar um quadrado, visível dos dois lados.
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.3f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
        }
        AssetDatabase.CreateAsset(m, caminho);
        return m;
    }

    /// <summary>Nome padrão do clipe ("..._attack01_limpo" → "attack01", "special01" → "skill").</summary>
    private static string NomePadrao(string n)
    {
        foreach (var p in new[] { "idle", "move", "attack01", "attack02", "damage2", "damage", "guard", "win", "down", "eat", "getup" })
            if (n.Contains(p)) return p;
        return n.Contains("special") ? "skill" : n;
    }

    private static List<AnimationClip> CopiarAnimacoes(string pasta, string prefabOrigem, Transform destino)
    {
        var origem = AssetDatabase.LoadAssetAtPath<GameObject>(prefabOrigem);
        var animOrigem = origem.GetComponentInChildren<Animator>();
        var juntaOrigem = origem.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "GRP_joint") ?? animOrigem.transform;
        var juntaDestino = destino.GetComponentsInChildren<Transform>(true).First(t => t.name == "GRP_joint");
        // Ossos deste modelo pelo nome (a hierarquia dos dois esqueletos pode não ser igual): nome → caminho no Animator.
        var ossosDestino = new Dictionary<string, string>();
        foreach (var t in juntaDestino.GetComponentsInChildren<Transform>(true))
            if (t != juntaDestino && !ossosDestino.ContainsKey(t.name)) ossosDestino[t.name] = AnimationUtility.CalculateTransformPath(t, destino);

        // Proporção de cada osso (posição de descanso aqui / lá); sem medida, a do J_center.
        Transform Achar(Transform raiz, string nome) => raiz.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == nome);
        float Proporcao(string osso)
        {
            var a = Achar(juntaOrigem, osso); var b = Achar(juntaDestino, osso);
            if (a == null || b == null || a.localPosition.magnitude < 1e-6f) return -1f;
            return b.localPosition.magnitude / a.localPosition.magnitude;
        }
        var geral = Proporcao("J_center");
        if (geral <= 0f) geral = 1f;

        var lista = new List<AnimationClip>();
        foreach (var clipe in animOrigem.runtimeAnimatorController.animationClips.Distinct())
        {
            var nome = NomePadrao(clipe.name);
            if (lista.Any(x => x.name == nome)) continue;
            var novo = new AnimationClip { name = nome, frameRate = clipe.frameRate };
            foreach (var b in AnimationUtility.GetCurveBindings(clipe))
            {
                if (b.propertyName.StartsWith("m_LocalScale")) continue;
                // Só ossos (dentro do GRP_joint), achados pelo nome; a raiz e o GRP_joint (escala/eixo do outro modelo) ficam fora,
                // e osso que este modelo não tem (dedos diferentes) também.
                var nomeOsso = b.path.Substring(b.path.LastIndexOf('/') + 1);
                if (nomeOsso == "GRP_joint" || !ossosDestino.TryGetValue(nomeOsso, out var caminho)) continue;
                var curva = AnimationUtility.GetEditorCurve(clipe, b);
                if (b.propertyName.StartsWith("m_LocalPosition"))
                {
                    var osso = caminho.Substring(caminho.LastIndexOf('/') + 1);
                    var k = Proporcao(osso);
                    if (k <= 0f) k = geral;
                    var chaves = curva.keys;
                    for (var i = 0; i < chaves.Length; i++) { chaves[i].value *= k; chaves[i].inTangent *= k; chaves[i].outTangent *= k; }
                    curva.keys = chaves;
                }
                novo.SetCurve(caminho, typeof(Transform), b.propertyName, curva);
            }
            var cfg = AnimationUtility.GetAnimationClipSettings(clipe);
            AnimationUtility.SetAnimationClipSettings(novo, cfg);
            // O arquivo tem o nome do clipe: o Unity renomeia o clipe com o nome do arquivo, e o Animator procura "idle", "attack01"...
            var caminhoClipe = $"{pasta}/Anim/{nome}.anim";
            Directory.CreateDirectory($"{pasta}/Anim");
            var existente = AssetDatabase.LoadAssetAtPath<AnimationClip>(caminhoClipe);
            if (existente != null)
            {
                EditorUtility.CopySerialized(novo, existente); // refaz no mesmo arquivo (sem apagar)
                existente.name = nome;
                EditorUtility.SetDirty(existente);
                lista.Add(existente);
            }
            else
            {
                AssetDatabase.CreateAsset(novo, caminhoClipe);
                lista.Add(novo);
            }
        }
        return lista;
    }

    private static Bounds Limites(GameObject go, bool destruir = false)
    {
        try
        {
            var ok = false;
            var b = new Bounds();
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var m = new Mesh();
                r.BakeMesh(m, true);
                var mat = r.transform.localToWorldMatrix;
                foreach (var v in m.vertices)
                {
                    var p = go.transform.InverseTransformPoint(mat.MultiplyPoint3x4(v));
                    if (!ok) { b = new Bounds(p, Vector3.zero); ok = true; } else b.Encapsulate(p);
                }
                Object.DestroyImmediate(m);
            }
            if (destruir) b = new Bounds(b.center, b.size * go.transform.localScale.y);
            return b;
        }
        finally { if (destruir) Object.DestroyImmediate(go); }
    }
}
