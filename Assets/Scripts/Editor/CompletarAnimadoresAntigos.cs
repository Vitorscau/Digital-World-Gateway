using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Os Digimon antigos (Agumon, Patamon, Gabumon, Biyomon...) têm Animators só com "idle" e "move", mas os FBX deles
/// trazem também attack01/02, damage, guard, win, down e eat. Este menu liga essas animações aos mesmos triggers que o
/// importador dos modelos novos usa (Attack, Special, Damage, Guard, Win, Down, Eat), sem mexer no que já existe.
/// </summary>
public static class CompletarAnimadoresAntigos
{
    private static readonly string[] Triggers = { "Attack", "Special", "Damage", "Guard", "Win", "Down", "Eat" };

    [MenuItem("Tools/Digimon Nexus/Completar animações dos Digimon antigos")]
    public static void Completar()
    {
        var feitos = new List<string>();
        var vistos = new HashSet<AnimatorController>();
        // Animators das fichas e também dos prefabs dos modelos (o Digimon selvagem do mapa vai para a batalha
        // com o modelo dele, que às vezes usa outro Animator — ex.: Agumon Black com "Gabumon_AnimatorController 1").
        var controllers = Resources.LoadAll<DigimonBase>("Digimons").Select(Controller).ToList();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Characters" }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (prefab == null) continue;
            foreach (var an in prefab.GetComponentsInChildren<Animator>(true))
                controllers.Add(an.runtimeAnimatorController as AnimatorController);
        }
        foreach (var ctrl in controllers)
        {
            if (ctrl == null || !vistos.Add(ctrl)) continue;
            // Os modelos novos têm o próprio conserto na batalha (Resources/Digimons/animacoes_quebradas.txt).
            if (AssetDatabase.GetAssetPath(ctrl).Contains("/DigimonLinks/")) continue;
            var mudou = Completar(ctrl);
            // Golpe corpo a corpo limpo (attack01) e o estado "getup" para levantar depois do arremesso.
            if (ConsertarAttack01.ConsertarController(ctrl)) mudou = true;
            if (mudou) feitos.Add(ctrl.name);
        }
        AssetDatabase.SaveAssets();
        Debug.Log(feitos.Count == 0
            ? "[Animações] Nenhum Animator antigo para completar."
            : $"[Animações] Completados {feitos.Count}: {string.Join(", ", feitos)}");
    }

    private static AnimatorController Controller(DigimonBase ficha)
    {
        if (ficha == null || ficha.Prefab == null) return null;
        var an = ficha.Prefab.GetComponentInChildren<Animator>();
        var ctrl = an != null ? an.runtimeAnimatorController as AnimatorController : null;
        if (ctrl == null && ficha.Animator != null) ctrl = ficha.Animator.runtimeAnimatorController as AnimatorController;
        return ctrl;
    }

    /// <summary>
    /// Clipe com curvas repetidas (o mesmo osso animado duas vezes, uma em metros e outra em centímetros): o Mecanim
    /// mistura as duas e o Digimon encolhe ou "explode". Acontece no attack01 de vários FBX antigos (ex.: Patamon).
    /// </summary>
    private static bool Quebrado(AnimationClip clip)
    {
        if (clip == null) return false;
        var b = AnimationUtility.GetCurveBindings(clip);
        return b.Select(x => x.path + "|" + x.propertyName + "|" + x.type).Distinct().Count() < b.Length;
    }

    /// <summary>Acrescenta as ações que faltam e troca as que usam clipe quebrado. Retorna true se mudou algo.</summary>
    private static bool Completar(AnimatorController ctrl)
    {
        var sm = ctrl.layers[0].stateMachine;
        var idle = sm.defaultState;
        if (idle == null || idle.motion == null) return false;

        // As outras animações estão no mesmo FBX do idle (clipes quebrados ficam de fora).
        var fonte = AssetDatabase.GetAssetPath(idle.motion);
        var clipes = AssetDatabase.LoadAllAssetsAtPath(fonte).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview") && !Quebrado(c)).ToList();
        AnimationClip C(string n) => clipes.FirstOrDefault(c => c.name == n);

        // Já completado antes: só troca o ataque se ele ficou com um clipe quebrado.
        if (ctrl.parameters.Any(p => p.name == "Down"))
        {
            var mudou = false;
            foreach (var s in sm.states)
                if (s.state.motion is AnimationClip atual && Quebrado(atual) && AssetDatabase.GetAssetPath(atual) == fonte)
                {
                    var troca = C("attack02") ?? C("special01");
                    if (troca == null) continue;
                    s.state.motion = troca;
                    mudou = true;
                }
            if (mudou) EditorUtility.SetDirty(ctrl);
            return mudou;
        }
        if (C("down") == null) return false;

        foreach (var t in Triggers)
            if (ctrl.parameters.All(p => p.name != t)) ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);

        // Triggers que o Animator já usa (ex.: estados "Attack"/"Special" feitos à mão): esses ficam como estão.
        var usados = new HashSet<string>(sm.anyStateTransitions.SelectMany(t => t.conditions).Select(c => c.parameter));
        foreach (var s in sm.states)
            foreach (var t in s.state.transitions)
                foreach (var c in t.conditions) usados.Add(c.parameter);
        foreach (var t in idle.transitions)
            foreach (var c in t.conditions) usados.Add(c.parameter);

        void Acao(string trigger, AnimationClip clip, string nome, Vector3 pos, bool voltaAoIdle)
        {
            if (clip == null || usados.Contains(trigger) || sm.states.Any(s => s.state.name == nome)) return;
            var s = sm.AddState(nome, pos);
            s.motion = clip;
            var t = sm.AddAnyStateTransition(s);
            t.AddCondition(AnimatorConditionMode.If, 0, trigger);
            t.hasExitTime = false; t.duration = 0.05f; t.canTransitionToSelf = false;
            if (!voltaAoIdle) return;
            var fim = s.AddTransition(idle);
            fim.hasExitTime = true; fim.exitTime = 0.95f; fim.duration = 0.1f;
        }
        // Sem attack01 (ex.: Gabumon), o ataque usa o attack02; o especial usa attack02 ou special01.
        Acao("Attack", C("attack01") ?? C("attack02"), "attack01", new Vector3(600, -120), true);
        Acao("Special", C("attack02") ?? C("special01"), "attack02", new Vector3(600, -40), true);
        Acao("Damage", C("damage"), "damage", new Vector3(600, 40), true);
        Acao("Guard", C("guard"), "guard", new Vector3(600, 120), true);
        Acao("Win", C("win"), "win", new Vector3(600, 200), true);
        Acao("Down", C("down"), "down", new Vector3(600, 280), false);
        Acao("Eat", C("eat"), "eat", new Vector3(600, 360), true);

        EditorUtility.SetDirty(ctrl);
        return true;
    }
}
