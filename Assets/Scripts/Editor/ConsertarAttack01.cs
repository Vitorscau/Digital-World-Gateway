using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// attack01 é o golpe corpo a corpo de cada Digimon (Claw, Heavy Strike...) e attack02 o especial. Em muitos FBX o
/// attack01 vem com curvas repetidas no mesmo osso (uma em escala certa, outra errada); o Mecanim mistura as duas e
/// o Digimon encolhe ou "explode". Por isso alguns Animators usavam o attack02 no lugar.
///
/// Este menu faz, para cada Animator dos Digimon, uma cópia limpa do attack01 ("attack01_limpo.anim", ao lado do
/// Animator): em cada osso repetido fica a curva que bate com a pose do idle. O estado attack01 passa a usar a cópia
/// (ou o attack01 original, se ele já estiver bom). Como a cópia não se chama "attack01", a troca de emergência da
/// batalha (animacoes_quebradas.txt) deixa de agir nesses Digimon.
/// </summary>
public static class ConsertarAttack01
{
    private static readonly string[] Curvas = { "m_RotationCurves", "m_PositionCurves", "m_ScaleCurves" };

    [MenuItem("Tools/Digimon Nexus/Consertar attack01 (golpe corpo a corpo)")]
    public static void Consertar()
    {
        int limpos = 0, originais = 0, semClipe = 0;
        levantar = 0;
        especiais = 0;
        var vistos = new HashSet<AnimatorController>();
        foreach (var ficha in Resources.LoadAll<DigimonBase>("Digimons"))
        {
            var ctrl = Controller(ficha);
            if (ctrl == null || !vistos.Add(ctrl)) continue;
            switch (Consertar(ctrl))
            {
                case 1: limpos++; break;
                case 2: originais++; break;
                case 0: semClipe++; break;
            }
            if (AdicionarLevantar(ctrl)) levantar++;
            if (AdicionarSpecial01(ctrl)) especiais++;
            if (AdicionarSpecial02(ctrl)) especiais++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[attack01] {limpos} consertados com cópia limpa, {originais} já usavam/voltaram ao attack01 original, {semClipe} sem attack01; " +
                  $"{levantar} ganharam o estado \"getup\" (levantar); {especiais} estados \"special01\"/\"special02\" criados.");
    }

    private static int especiais;

    /// <summary>
    /// Animators cujo special01 deforma o modelo (a malha "explode" ou some): Alphamon, Angewomon, Gallantmon X,
    /// Gankoomon, Hisyaryumon, Omnimon, Omnimon Zwart D, Palmon, ShineGreymon e ToyAgumon. Ficam com o attack02.
    /// </summary>
    private static readonly HashSet<string> Special01Quebrado = new HashSet<string>
    {
        "chr416_Animator", "chr148_with_animations_Animator", "chr358_with_animations_Animator", "chr688_with_animations_Animator",
        "chr192_with_animations_Animator", "chr088_With_Animations_Animator", "g008_master_with_animations_Animator",
        "Palmon_AnimatorController", "chr094_With_Animations_Animator", "chr708_with_animations_Animator"
    };

    /// <summary>
    /// Estado "special01" com a animação de ataque especial do próprio FBX (volta sozinho para o idle no fim).
    /// A batalha toca ele nos ataques especiais (técnicas Magic) de quem tiver. Retorna true se criou.
    /// </summary>
    public static bool AdicionarSpecial01(AnimatorController ctrl) =>
        !Special01Quebrado.Contains(ctrl.name) && AdicionarEstadoDoFbx(ctrl, "special01", new Vector3(600, 520));

    /// <summary>Animators cujo special02 deforma o modelo: Gankoomon, Omnimon e UlforceVeedramon.</summary>
    private static readonly HashSet<string> Special02Quebrado = new HashSet<string>
    {
        "chr688_with_animations_Animator", "chr088_With_Animations_Animator", "chr417_Animator"
    };

    /// <summary>
    /// Estado "special02" (segunda animação de ataque especial do FBX). A batalha toca ele no segundo ataque especial
    /// do Digimon (o primeiro usa o special01). Retorna true se criou.
    /// </summary>
    public static bool AdicionarSpecial02(AnimatorController ctrl) =>
        !Special02Quebrado.Contains(ctrl.name) && AdicionarEstadoDoFbx(ctrl, "special02", new Vector3(600, 580));

    /// <summary>Estado com a animação de mesmo nome do FBX do idle, que volta sozinho para o idle no fim.</summary>
    private static bool AdicionarEstadoDoFbx(AnimatorController ctrl, string nome, Vector3 posicao)
    {
        var sm = ctrl.layers[0].stateMachine;
        var idle = sm.defaultState;
        if (idle == null || !(idle.motion is AnimationClip clipIdle)) return false;
        if (sm.states.Any(s => s.state.name == nome)) return false;
        var fonte = AssetDatabase.GetAssetPath(clipIdle);
        var clip = AssetDatabase.LoadAllAssetsAtPath(fonte).OfType<AnimationClip>().FirstOrDefault(c => c.name == nome);
        if (clip == null || Quebrado(clip)) return false;
        var estado = sm.AddState(nome, posicao);
        estado.motion = clip;
        var fim = estado.AddTransition(idle);
        fim.hasExitTime = true;
        fim.exitTime = 0.95f;
        fim.duration = 0.1f;
        EditorUtility.SetDirty(ctrl);
        return true;
    }

    private static int levantar;

    /// <summary>attack01 limpo + estado "getup" num Animator só. Retorna true se mudou algo.</summary>
    public static bool ConsertarController(AnimatorController ctrl)
    {
        var sm = ctrl.layers[0].stateMachine;
        var antes = sm.states.Select(s => s.state.motion).ToArray();
        var limpo = Consertar(ctrl) == 1 && !sm.states.Select(s => s.state.motion).SequenceEqual(antes);
        return AdicionarLevantar(ctrl) | AdicionarSpecial01(ctrl) | AdicionarSpecial02(ctrl) | limpo;
    }

    /// <summary>
    /// Estado "getup" (levantar), com a animação do próprio FBX, que volta sozinho para o idle no fim. A batalha toca
    /// ele quando o Digimon levanta depois de ser arremessado (antes ele pulava direto para a pose parada).
    /// </summary>
    private static bool AdicionarLevantar(AnimatorController ctrl)
    {
        var sm = ctrl.layers[0].stateMachine;
        var idle = sm.defaultState;
        if (idle == null || !(idle.motion is AnimationClip clipIdle)) return false;
        if (sm.states.Any(s => s.state.name == "getup")) return false;
        var fonte = AssetDatabase.GetAssetPath(clipIdle);
        var getup = AssetDatabase.LoadAllAssetsAtPath(fonte).OfType<AnimationClip>().FirstOrDefault(c => c.name == "getup");
        if (getup == null || Quebrado(getup)) return false;
        var estado = sm.AddState("getup", new Vector3(600, 440));
        estado.motion = getup;
        var fim = estado.AddTransition(idle);
        fim.hasExitTime = true;
        fim.exitTime = 0.95f;
        fim.duration = 0.1f;
        EditorUtility.SetDirty(ctrl);
        return true;
    }

    private static AnimatorController Controller(DigimonBase ficha)
    {
        if (ficha == null || ficha.Prefab == null) return null;
        var an = ficha.Prefab.GetComponentInChildren<Animator>();
        var ctrl = an != null ? an.runtimeAnimatorController as AnimatorController : null;
        if (ctrl == null && ficha.Animator != null) ctrl = ficha.Animator.runtimeAnimatorController as AnimatorController;
        return ctrl;
    }

    /// <summary>0 = sem attack01; 1 = trocado pela cópia limpa; 2 = usa o attack01 original (já estava bom).</summary>
    private static int Consertar(AnimatorController ctrl)
    {
        var sm = ctrl.layers[0].stateMachine;
        // Estado do golpe: "attack01" (padrão) ou um estado feito à mão que toca o clipe attack01 (ex.: "Attack").
        var estado = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "attack01")
                     ?? sm.states.Select(s => s.state).FirstOrDefault(s => s.motion != null && s.motion.name == "attack01");
        var idle = sm.defaultState != null ? sm.defaultState.motion as AnimationClip : null;
        if (estado == null || idle == null) return 0;

        // O attack01 original está no mesmo FBX do idle.
        var fonte = AssetDatabase.GetAssetPath(idle);
        var original = AssetDatabase.LoadAllAssetsAtPath(fonte).OfType<AnimationClip>().FirstOrDefault(c => c.name == "attack01");
        if (original == null) return 0;

        if (!Quebrado(original) && !RaizDiferente(original, idle))
        {
            if (estado.motion != original) { estado.motion = original; EditorUtility.SetDirty(ctrl); }
            return 2;
        }

        var destino = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(ctrl)).Replace('\\', '/') + "/" + ctrl.name + "_attack01_limpo.anim";
        var limpo = Limpar(original, idle);
        var existente = AssetDatabase.LoadAssetAtPath<AnimationClip>(destino);
        if (existente != null)
        {
            EditorUtility.CopySerialized(limpo, existente);
            existente.name = System.IO.Path.GetFileNameWithoutExtension(destino); // (nome do asset = nome do arquivo)
            Object.DestroyImmediate(limpo);
            limpo = existente;
            EditorUtility.SetDirty(limpo);
        }
        else
        {
            limpo.name = System.IO.Path.GetFileNameWithoutExtension(destino);
            AssetDatabase.CreateAsset(limpo, destino);
        }
        estado.motion = limpo;
        EditorUtility.SetDirty(ctrl);
        return 1;
    }

    /// <summary>
    /// A escala de algum objeto de grupo (raiz do esqueleto ou da malha) foge muito da do idle: o Digimon cresce ou
    /// encolhe inteiro durante a animação.
    /// </summary>
    private static bool RaizDiferente(AnimationClip clip, AnimationClip idle)
    {
        foreach (var b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.propertyName != "m_LocalScale.x" || b.path.Split('/').Length > 3) continue;
            var c = AnimationUtility.GetEditorCurve(clip, b);
            var r = AnimationUtility.GetEditorCurve(idle, b);
            if (c == null || r == null || c.length == 0 || r.length == 0 || Mathf.Abs(r.keys[0].value) < 1e-5f) continue;
            foreach (var k in c.keys)
            {
                var razao = k.value / r.keys[0].value;
                if (razao < 0.6f || razao > 1.6f) return true;
            }
        }
        return false;
    }

    /// <summary>O mesmo osso animado mais de uma vez (rotação, posição ou escala).</summary>
    public static bool Quebrado(AnimationClip clip)
    {
        if (clip == null) return false;
        var b = AnimationUtility.GetCurveBindings(clip);
        return b.Select(x => x.path + "|" + x.propertyName + "|" + x.type).Distinct().Count() < b.Length;
    }

    /// <summary>
    /// Cópia do clipe sem as curvas repetidas: de cada grupo repetido fica a que começa mais perto da pose do
    /// <paramref name="referencia"/> (o idle). Depois a cópia é refeita curva a curva, para o Unity montar tudo de novo.
    /// </summary>
    private static AnimationClip Limpar(AnimationClip original, AnimationClip referencia)
    {
        var copia = Object.Instantiate(original);
        var so = new SerializedObject(copia);
        var soRef = new SerializedObject(referencia);
        foreach (var nome in Curvas)
        {
            var arr = so.FindProperty(nome);
            var arrRef = soRef.FindProperty(nome);
            if (arr == null) continue;
            var pose = new Dictionary<string, Vector4>();
            if (arrRef != null)
                for (var i = 0; i < arrRef.arraySize; i++)
                {
                    var el = arrRef.GetArrayElementAtIndex(i);
                    var caminho = el.FindPropertyRelative("path").stringValue;
                    if (!pose.ContainsKey(caminho) && PrimeiroValor(el, out var v)) pose[caminho] = v;
                }
            var grupos = new Dictionary<string, List<int>>();
            for (var i = 0; i < arr.arraySize; i++)
            {
                var caminho = arr.GetArrayElementAtIndex(i).FindPropertyRelative("path").stringValue;
                if (!grupos.TryGetValue(caminho, out var lista)) grupos[caminho] = lista = new List<int>();
                lista.Add(i);
            }
            var remover = new List<int>();
            foreach (var g in grupos)
            {
                if (g.Value.Count < 2) continue;
                var manter = g.Value[0];
                if (pose.TryGetValue(g.Key, out var alvo))
                {
                    var melhor = float.MaxValue;
                    foreach (var i in g.Value)
                    {
                        if (!PrimeiroValor(arr.GetArrayElementAtIndex(i), out var v)) continue;
                        var d = nome == "m_RotationCurves" ? 1f - Mathf.Abs(Vector4.Dot(v.normalized, alvo.normalized)) : (v - alvo).magnitude;
                        if (d < melhor) { melhor = d; manter = i; }
                    }
                }
                remover.AddRange(g.Value.Where(i => i != manter));
            }
            foreach (var i in remover.OrderByDescending(i => i)) arr.DeleteArrayElementAtIndex(i);
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        // Refaz o clipe a partir das curvas que sobraram (garante que o Unity reconstrua os dados do clipe).
        var novo = new AnimationClip { name = "attack01_limpo", frameRate = original.frameRate };
        var bindings = AnimationUtility.GetCurveBindings(copia);
        var curvas = bindings.Select(b => AnimationUtility.GetEditorCurve(copia, b)).ToArray();
        // Escala dos objetos de grupo (raiz do esqueleto e da malha, poucos níveis abaixo do Animator): igual à do
        // idle. Em alguns FBX nenhuma das curvas repetidas estava certa e o Digimon crescia ou encolhia no golpe.
        for (var i = 0; i < bindings.Length; i++)
        {
            var b = bindings[i];
            if (!b.propertyName.StartsWith("m_LocalScale") || b.path.Split('/').Length > 3) continue;
            var doIdle = AnimationUtility.GetEditorCurve(referencia, b);
            if (doIdle != null) curvas[i] = doIdle;
        }
        AnimationUtility.SetEditorCurves(novo, bindings, curvas);
        AnimationUtility.SetAnimationClipSettings(novo, AnimationUtility.GetAnimationClipSettings(original));
        AnimationUtility.SetAnimationEvents(novo, AnimationUtility.GetAnimationEvents(original));
        Object.DestroyImmediate(copia);
        return novo;
    }

    private static bool PrimeiroValor(SerializedProperty elemento, out Vector4 valor)
    {
        valor = Vector4.zero;
        var chaves = elemento.FindPropertyRelative("curve.m_Curve");
        if (chaves == null || chaves.arraySize == 0) return false;
        var v = chaves.GetArrayElementAtIndex(0).FindPropertyRelative("value");
        switch (v.propertyType)
        {
            case SerializedPropertyType.Quaternion: var q = v.quaternionValue; valor = new Vector4(q.x, q.y, q.z, q.w); return true;
            case SerializedPropertyType.Vector3: valor = v.vector3Value; return true;
            case SerializedPropertyType.Vector4: valor = v.vector4Value; return true;
            default: return false;
        }
    }
}
