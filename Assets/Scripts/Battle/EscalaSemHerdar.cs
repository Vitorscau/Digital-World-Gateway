using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Desfaz a herança de escala numa corrente de ossos depois da animação (como o "segment scale compensate" do
/// programa onde os modelos foram animados). Sem isso, quando a animação estica cada osso de um cipó (ex.: os
/// J_Lstuta/J_Rstuta da Palmon na special01, 1,74x cada), o Unity multiplica a escala pela corrente toda e o
/// cipó sai gigante e torto. Roda no LateUpdate, depois do Animator.
/// </summary>
public class EscalaSemHerdar : MonoBehaviour
{
    private readonly List<Transform[]> _correntes = new List<Transform[]>();
    private Vector3[] _escalas = new Vector3[0];

    /// <summary>Adiciona uma corrente (do primeiro osso ao último, cada um filho do anterior).</summary>
    public void Adicionar(Transform[] corrente)
    {
        if (corrente != null && corrente.Length > 1) _correntes.Add(corrente);
    }

    private static readonly Dictionary<Mesh, Mesh> _malhasConsertadas = new Dictionary<Mesh, Mesh>();

    /// <summary>
    /// Os ossos dos cipós vieram com a pose de ligação (bindpose) quebrada na importação: estavam com escala 0
    /// (escondidos) quando o modelo foi ligado ao esqueleto, então a matriz saiu zero/identidade e os vértices
    /// iam parar no infinito (linhas saindo da tela). Recalcula a bindpose desses ossos na pose de repouso,
    /// com escala 1. Chamar antes do Animator mexer nos ossos (no Awake). Uma cópia da malha por malha original.
    /// </summary>
    private static void ConsertarBindposes(GameObject raiz, string[] prefixos)
    {
        foreach (var smr in raiz.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var malha = smr.sharedMesh;
            var ossos = smr.bones;
            if (malha == null || ossos == null) continue;
            var usa = false;
            for (var i = 0; i < ossos.Length && !usa; i++)
                if (ossos[i] != null) foreach (var p in prefixos) if (ossos[i].name.StartsWith(p)) { usa = true; break; }
            if (!usa) continue;
            if (_malhasConsertadas.TryGetValue(malha, out var pronta) && pronta != null) { smr.sharedMesh = pronta; continue; }
            if (_malhasConsertadas.ContainsValue(malha)) continue; // já é a consertada
            // Escala 1 nos ossos dos cipós (na pose de repouso estão em 0) para medir a pose de ligação.
            var guardadas = new Vector3[ossos.Length];
            for (var i = 0; i < ossos.Length; i++)
            {
                if (ossos[i] == null) continue;
                guardadas[i] = ossos[i].localScale;
                foreach (var p in prefixos) if (ossos[i].name.StartsWith(p)) { ossos[i].localScale = Vector3.one; break; }
            }
            var poses = malha.bindposes;
            for (var i = 0; i < ossos.Length && i < poses.Length; i++)
            {
                if (ossos[i] == null) continue;
                foreach (var p in prefixos)
                    if (ossos[i].name.StartsWith(p)) { poses[i] = Matrix4x4.Scale(Vector3.zero); break; } // a malha do cipó encolhe num ponto (some); o cipó é desenhado no código
            }
            for (var i = 0; i < ossos.Length; i++) if (ossos[i] != null) ossos[i].localScale = guardadas[i];
            var copia = Object.Instantiate(malha);
            copia.name = malha.name + " (cipós escondidos)";
            copia.bindposes = poses;
            _malhasConsertadas[malha] = copia;
            smr.sharedMesh = copia;
        }
    }

    /// <summary>Monta as correntes que começam nos ossos "{prefixo}01" e seguem "{prefixo}02", "03"...</summary>
    public static EscalaSemHerdar Preparar(GameObject raiz, params string[] prefixos)
    {
        ConsertarBindposes(raiz, prefixos);
        var todos = raiz.GetComponentsInChildren<Transform>(true);
        EscalaSemHerdar comp = null;
        foreach (var prefixo in prefixos)
        {
            var corrente = new List<Transform>();
            for (var i = 1; i < 20; i++)
            {
                Transform achado = null;
                foreach (var t in todos) if (t.name == prefixo + i.ToString("00")) { achado = t; break; }
                if (achado == null) break;
                corrente.Add(achado);
            }
            if (corrente.Count < 2) continue;
            if (comp == null) { comp = raiz.GetComponent<EscalaSemHerdar>(); if (comp == null) comp = raiz.AddComponent<EscalaSemHerdar>(); }
            if (!comp._correntes.Exists(c => c[0] == corrente[0])) comp.Adicionar(corrente.ToArray());
        }
        return comp;
    }

    private void LateUpdate()
    {
        foreach (var corrente in _correntes)
        {
            if (_escalas.Length < corrente.Length) _escalas = new Vector3[corrente.Length];
            // Lê tudo antes de mexer (a escala de cada osso vem da animação deste quadro).
            for (var i = 0; i < corrente.Length; i++) _escalas[i] = corrente[i] != null ? corrente[i].localScale : Vector3.one;
            for (var i = 1; i < corrente.Length; i++)
            {
                var pai = _escalas[i - 1];
                if (corrente[i] == null || pai.x < 1e-4f || pai.y < 1e-4f || pai.z < 1e-4f) continue; // pai escondido (escala 0): fica como está
                var s = _escalas[i];
                corrente[i].localScale = new Vector3(s.x / pai.x, s.y / pai.y, s.z / pai.z);
            }
        }
    }
}
