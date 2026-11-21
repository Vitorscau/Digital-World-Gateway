using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Animações feitas por código para modelos sem animação e sem um doador com o mesmo esqueleto (Coronamon do Time
/// Stranger). Partem da pose de descanso do modelo (de pé, braços soltos) e giram os ossos em torno dos eixos do
/// próprio modelo (X = inclinar para frente, Y = virar, Z = de lado), herdando o movimento do osso pai.
/// Clipes: idle, move, attack01, attack02, damage, guard, win, down, eat.
/// </summary>
public static class AnimacoesGeradas
{
    private const float Quadros = 30f;

    private class Osso
    {
        public Transform T;
        public Quaternion RestLocal;
        public Quaternion RestModelo; // rotação no espaço do "Corpo" (o Animator)
        public string Caminho;
    }

    private class Pose
    {
        public readonly Dictionary<string, Vector3> Giro = new Dictionary<string, Vector3>(); // graus nos eixos do modelo
        public Vector3 Centro;                                                             // deslocamento do J_center (em alturas)
        public void G(string osso, float x, float y = 0f, float z = 0f)
        {
            Giro.TryGetValue(osso, out var v);
            Giro[osso] = v + new Vector3(x, y, z);
        }
    }

    public static List<AnimationClip> Gerar(string pasta, Transform corpo)
    {
        var junta = corpo.GetComponentsInChildren<Transform>(true).First(t => t.name == "GRP_joint");
        var ossos = new Dictionary<string, Osso>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in junta.GetComponentsInChildren<Transform>(true))
            if (t != junta && !ossos.ContainsKey(t.name))
                ossos[t.name] = new Osso
                {
                    T = t, RestLocal = t.localRotation, Caminho = AnimationUtility.CalculateTransformPath(t, corpo),
                    RestModelo = Quaternion.Inverse(corpo.rotation) * t.rotation,
                };
        // Altura do modelo (espaço do Corpo) para dosar os deslocamentos.
        var altura = 1f;
        var smr = corpo.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.gameObject.activeInHierarchy).ToList();
        if (smr.Count > 0)
        {
            var b = smr[0].bounds;
            foreach (var r in smr) b.Encapsulate(r.bounds);
            altura = corpo.InverseTransformVector(Vector3.up * b.size.y).magnitude;
        }
        var centro = ossos.TryGetValue("J_center", out var oc) ? oc : null;
        var restCentro = centro != null ? centro.T.localPosition : Vector3.zero;

        // Papéis ("@peito", "@braco_l"...) → o osso deste esqueleto. Cada geração/espécie do Time Stranger nomeia de um jeito
        // (J_arm_l, J_ude_L, J_wing_l, J_hand01_L do caranguejo...); o primeiro que existir vale.
        var candidatos = new Dictionary<string, string[]>
        {
            { "@centro", new[] { "J_center" } },
            { "@peito", new[] { "J_chest01", "J_chest", "J_spine02", "J_mune", "J_spine01", "J_body" } },
            { "@cabeca", new[] { "J_head", "J_atama", "J_neck" } },
            { "@braco_l", new[] { "J_arm_l", "J_ude_L", "J_wing_l", "J_hand01_L" } },
            { "@braco_r", new[] { "J_arm_r", "J_ude_R", "J_wing_r", "J_hand01_R" } },
            { "@cotovelo_l", new[] { "J_elbow_l", "J_ancon_l", "J_hiji_L", "J_wingA01_l", "J_hand02_L" } },
            { "@cotovelo_r", new[] { "J_elbow_r", "J_ancon_r", "J_hiji_R", "J_wingA01_r", "J_hand02_R" } },
            { "@perna_l", new[] { "J_leg_l", "J_momo_L", "J_foot_l", "J_foot01_A_L", "J_leg01_l" } },
            { "@perna_r", new[] { "J_leg_r", "J_momo_R", "J_foot_r", "J_foot01_A_R", "J_leg01_r" } },
            { "@joelho_l", new[] { "J_knee_l", "J_hiza_L1", "J_hiza_L", "J_ankle_l", "J_foot02_A_L", "J_leg02_l" } },
            { "@joelho_r", new[] { "J_knee_r", "J_hiza_R1", "J_hiza_R", "J_ankle_r", "J_foot02_A_R", "J_leg02_r" } },
        };
        var papel = new Dictionary<string, string>();
        foreach (var kv in candidatos)
        {
            var achado = kv.Value.FirstOrDefault(ossos.ContainsKey);
            if (achado != null) papel[kv.Key] = achado;
        }
        string Real(string nome) => nome.StartsWith("@") ? (papel.TryGetValue(nome, out var r) ? r : null) : nome;

        // Lado esquerdo do modelo: o braço "_l" está do lado +X ou -X? (o giro "de lado" dos braços depende disso)
        var bracoL = Real("@braco_l");
        var ladoL = bracoL != null ? Mathf.Sign(corpo.InverseTransformPoint(ossos[bracoL].T.position).x) : 1f;
        if (ladoL == 0f) ladoL = 1f;

        // Modelo em pose T (braços esticados para os lados): um giro de base baixa cada braço até ficar solto ao lado do
        // corpo (um pouco aberto). Vale em todas as animações, antes dos giros de cada pose.
        var giroBase = new Dictionary<string, Quaternion>();
        foreach (var lado in new[] { "l", "r" })
        {
            var b = Real("@braco_" + lado);
            if (b == null) continue;
            // Pinças (caranguejo) e asas ficam como o modelo veio: abertas é a pose natural delas.
            if (b.IndexOf("hand01", StringComparison.OrdinalIgnoreCase) >= 0 || b.IndexOf("wing", StringComparison.OrdinalIgnoreCase) >= 0) continue;
            var ob = ossos[b];
            var ponta = Real("@cotovelo_" + lado) is string cot && ossos.ContainsKey(cot) ? ossos[cot].T : (ob.T.childCount > 0 ? ob.T.GetChild(0) : null);
            if (ponta == null) continue;
            var dir = corpo.InverseTransformPoint(ponta.position) - corpo.InverseTransformPoint(ob.T.position);
            if (dir.sqrMagnitude < 1e-10f || Vector3.Angle(dir, Vector3.down) < 50f) continue; // já está caído
            var s = Mathf.Sign(dir.x == 0f ? (lado == "l" ? ladoL : -ladoL) : dir.x);
            var alvo = new Vector3(s * 0.35f, -1f, dir.z * 0.2f).normalized;
            giroBase[b] = Quaternion.FromToRotation(dir.normalized, alvo);
        }

        // Atalhos de nomes (o esqueleto do Time Stranger novo): grupos de ossos.
        string[] Cauda() => ossos.Keys.Where(k => k.StartsWith("J_tail", StringComparison.OrdinalIgnoreCase) && !k.StartsWith("J_tailF", StringComparison.OrdinalIgnoreCase)).ToArray();
        string[] Cabelo() => ossos.Keys.Where(k => k.StartsWith("J_hair", StringComparison.OrdinalIgnoreCase) || k.StartsWith("J_tophair", StringComparison.OrdinalIgnoreCase)).ToArray();

        // Braço para frente: giro negativo em X (o braço caído vai para frente/para cima). "Abrir" o braço: em Z, pelo lado.
        void Braco(Pose p, string lado, float frente, float abrir = 0f, float cotovelo = 0f)
        {
            var s = lado == "l" ? ladoL : -ladoL;
            p.G("@braco_" + lado, -frente, 0f, s * abrir);
            if (cotovelo != 0f) p.G("@cotovelo_" + lado, -cotovelo);
        }
        void Perna(Pose p, string lado, float frente, float joelho = 0f)
        {
            p.G("@perna_" + lado, -frente);
            if (joelho != 0f) p.G("@joelho_" + lado, joelho);
        }
        void Balanco(Pose p, float t, float forca)
        {
            var cauda = Cauda();
            for (var i = 0; i < cauda.Length; i++) p.G(cauda[i], 0f, Mathf.Sin(t * Mathf.PI * 2f - i * 0.6f) * forca);
            foreach (var h in Cabelo()) p.G(h, Mathf.Sin(t * Mathf.PI * 2f + 1f) * forca * 0.25f);
        }
        float Onda(float t, float vezes = 1f) => Mathf.Sin(t * Mathf.PI * 2f * vezes);
        float Curva(float t, float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t)); // 0 → 1 entre a e b

        var definicoes = new List<(string nome, float duracao, bool loop, Func<float, Pose> pose)>
        {
            ("idle", 2f, true, t =>
            {
                var p = new Pose();
                p.Centro = new Vector3(0f, -0.012f * (1f - Mathf.Cos(t * Mathf.PI * 2f)) * 0.5f, 0f);
                p.G("@peito", 3f * Onda(t)); p.G("@cabeca", -2f * Onda(t));
                Braco(p, "l", 6f + 3f * Onda(t), 6f); Braco(p, "r", 6f + 3f * Onda(t), 6f);
                Balanco(p, t, 10f);
                return p;
            }),
            ("move", 0.8f, true, t =>
            {
                var p = new Pose();
                var passo = Onda(t);
                p.Centro = new Vector3(0f, 0.03f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f)), 0f);
                p.G("@centro", 6f); p.G("@peito", 4f);
                Perna(p, "l", 28f * passo, 20f * Mathf.Max(0f, -passo)); Perna(p, "r", -28f * passo, 20f * Mathf.Max(0f, passo));
                Braco(p, "l", -22f * passo, 8f, 15f); Braco(p, "r", 22f * passo, 8f, 15f);
                Balanco(p, t * 2f, 14f);
                return p;
            }),
            ("attack01", 0.9f, false, t =>
            {
                var p = new Pose();
                var prepara = Curva(t, 0f, 0.3f) * (1f - Curva(t, 0.3f, 0.45f));
                var soco = Curva(t, 0.3f, 0.45f) * (1f - Curva(t, 0.65f, 1f));
                p.Centro = new Vector3(0f, 0f, 0.12f * soco - 0.04f * prepara);
                p.G("@peito", -10f * prepara + 18f * soco, -15f * prepara + 20f * soco);
                Braco(p, "r", -30f * prepara + 85f * soco, 10f, 60f * prepara);
                Braco(p, "l", 20f * soco, 10f, 30f);
                Perna(p, "l", 15f * soco, 10f * soco); Perna(p, "r", -15f * soco);
                Balanco(p, t, 12f);
                return p;
            }),
            ("attack02", 1.3f, false, t =>
            {
                var p = new Pose();
                var agacha = Curva(t, 0f, 0.35f) * (1f - Curva(t, 0.35f, 0.5f));
                var solta = Curva(t, 0.35f, 0.5f) * (1f - Curva(t, 0.8f, 1f));
                p.Centro = new Vector3(0f, -0.06f * agacha + 0.05f * solta, 0f);
                p.G("@peito", 15f * agacha - 12f * solta); p.G("@cabeca", 10f * agacha - 15f * solta);
                Braco(p, "l", 140f * solta, 25f * solta); Braco(p, "r", 140f * solta, 25f * solta);
                Perna(p, "l", 20f * agacha, 35f * agacha); Perna(p, "r", 20f * agacha, 35f * agacha);
                Balanco(p, t * 1.5f, 18f);
                return p;
            }),
            ("damage", 0.6f, false, t =>
            {
                var p = new Pose();
                var k = Curva(t, 0f, 0.15f) * (1f - Curva(t, 0.3f, 1f));
                p.Centro = new Vector3(0f, -0.02f * k, -0.06f * k);
                p.G("@peito", -18f * k); p.G("@cabeca", -12f * k);
                Braco(p, "l", 25f * k, 20f * k); Braco(p, "r", 25f * k, 20f * k);
                return p;
            }),
            ("guard", 0.8f, false, t =>
            {
                var p = new Pose();
                var k = Curva(t, 0f, 0.2f) * (1f - Curva(t, 0.75f, 1f));
                p.Centro = new Vector3(0f, -0.04f * k, 0f);
                p.G("@peito", 10f * k); p.G("@cabeca", 8f * k);
                Braco(p, "l", 70f * k, -15f * k, 80f * k); Braco(p, "r", 70f * k, -15f * k, 80f * k);
                Perna(p, "l", 12f * k, 20f * k); Perna(p, "r", 12f * k, 20f * k);
                return p;
            }),
            ("win", 2f, true, t =>
            {
                var p = new Pose();
                var pulo = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 4f));
                p.Centro = new Vector3(0f, 0.12f * pulo, 0f);
                Braco(p, "l", 150f, 20f); Braco(p, "r", 150f, 20f);
                p.G("@cabeca", -10f);
                Perna(p, "l", 10f * pulo, 15f * pulo); Perna(p, "r", 10f * pulo, 15f * pulo);
                Balanco(p, t * 2f, 20f);
                return p;
            }),
            ("down", 1f, false, t =>
            {
                var p = new Pose();
                var k = Curva(t, 0f, 0.7f);
                p.Centro = new Vector3(0f, -0.35f * k, -0.25f * k);
                p.G("@centro", -75f * k);
                Braco(p, "l", 30f * k, 40f * k); Braco(p, "r", 30f * k, 40f * k);
                Perna(p, "l", 40f * k, 30f * k); Perna(p, "r", 25f * k, 20f * k);
                p.G("@cabeca", -15f * k);
                return p;
            }),
            ("eat", 1.5f, false, t =>
            {
                var p = new Pose();
                var mastiga = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 4f)) * (1f - Curva(t, 0.8f, 1f));
                p.G("@peito", 8f); p.G("@cabeca", 18f * mastiga);
                Braco(p, "l", 50f, -10f, 70f); Braco(p, "r", 50f, -10f, 70f);
                Balanco(p, t, 8f);
                return p;
            }),
        };

        Directory.CreateDirectory($"{pasta}/Anim");
        var lista = new List<AnimationClip>();
        foreach (var (nome, duracao, loop, poseDe) in definicoes)
        {
            var clipe = new AnimationClip { name = nome, frameRate = Quadros };
            var curvasRot = new Dictionary<string, AnimationCurve[]>();
            var curvaPos = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
            var n = Mathf.Max(2, Mathf.RoundToInt(duracao * Quadros));
            for (var i = 0; i <= n; i++)
            {
                var tempo = duracao * i / n;
                var pose = poseDe(i / (float)n);
                foreach (var kv in pose.Giro)
                {
                    var nomeReal = Real(kv.Key);
                    if (nomeReal == null || !ossos.TryGetValue(nomeReal, out var o)) continue;
                    // Giro nos eixos do modelo, em torno do próprio osso: conjugado pela rotação de descanso no modelo.
                    var delta = Quaternion.Euler(kv.Value) * (giroBase.TryGetValue(nomeReal, out var gb) ? gb : Quaternion.identity);
                    var local = o.RestLocal * (Quaternion.Inverse(o.RestModelo) * delta * o.RestModelo);
                    if (!curvasRot.TryGetValue(o.Caminho, out var c)) curvasRot[o.Caminho] = c = new[] { new AnimationCurve(), new AnimationCurve(), new AnimationCurve(), new AnimationCurve() };
                    c[0].AddKey(tempo, local.x); c[1].AddKey(tempo, local.y); c[2].AddKey(tempo, local.z); c[3].AddKey(tempo, local.w);
                }
                if (centro != null)
                {
                    var desloc = centro.T.parent.InverseTransformVector(corpo.TransformVector(pose.Centro * altura));
                    var pos = restCentro + desloc;
                    curvaPos[0].AddKey(tempo, pos.x); curvaPos[1].AddKey(tempo, pos.y); curvaPos[2].AddKey(tempo, pos.z);
                }
            }
            foreach (var kv in curvasRot)
            {
                clipe.SetCurve(kv.Key, typeof(Transform), "m_LocalRotation.x", kv.Value[0]);
                clipe.SetCurve(kv.Key, typeof(Transform), "m_LocalRotation.y", kv.Value[1]);
                clipe.SetCurve(kv.Key, typeof(Transform), "m_LocalRotation.z", kv.Value[2]);
                clipe.SetCurve(kv.Key, typeof(Transform), "m_LocalRotation.w", kv.Value[3]);
            }
            if (centro != null)
            {
                clipe.SetCurve(centro.Caminho, typeof(Transform), "m_LocalPosition.x", curvaPos[0]);
                clipe.SetCurve(centro.Caminho, typeof(Transform), "m_LocalPosition.y", curvaPos[1]);
                clipe.SetCurve(centro.Caminho, typeof(Transform), "m_LocalPosition.z", curvaPos[2]);
            }
            clipe.EnsureQuaternionContinuity();
            var cfg = AnimationUtility.GetAnimationClipSettings(clipe);
            cfg.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clipe, cfg);

            var caminho = $"{pasta}/Anim/{nome}.anim";
            var existente = AssetDatabase.LoadAssetAtPath<AnimationClip>(caminho);
            if (existente != null)
            {
                EditorUtility.CopySerialized(clipe, existente);
                existente.name = nome;
                EditorUtility.SetDirty(existente);
                lista.Add(existente);
            }
            else
            {
                AssetDatabase.CreateAsset(clipe, caminho);
                lista.Add(clipe);
            }
        }
        return lista;
    }
}
