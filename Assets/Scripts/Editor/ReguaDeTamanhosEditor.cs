using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Régua de tamanhos: monta o prefab Assets/Prefabs/ReguaDeTamanhos.prefab com um grupo por estágio
/// (nível de digivolução); no grupo, todos ficam sobrepostos no mesmo ponto, com a lista dos nomes ao lado.
/// Selecione cada um pela Hierarchy (Estagio_Rookie > Agumon...).
/// Ajuste cada um no Inspector (campo Ajuste) ou com a ferramenta de escala e clique em "Salvar ajustes":
/// os valores vão para Resources/Digimons/ajuste_tamanho.txt, que o jogo usa no mapa, na batalha e na Care.
/// Menu: Tools > Digimon Nexus > Régua de tamanhos.
/// </summary>
public static class ReguaDeTamanhosMenu
{
    public const string CaminhoPrefab = "Assets/Prefabs/ReguaDeTamanhos.prefab";
    public const string CaminhoAjustes = "Assets/Resources/Digimons/ajuste_tamanho.txt";

    private static readonly DigimonStage[] Ordem =
    {
        DigimonStage.Fresh, DigimonStage.InTraining, DigimonStage.Rookie, DigimonStage.Champion,
        DigimonStage.Armor, DigimonStage.Ultimate, DigimonStage.Mega, DigimonStage.Hybrid,
        DigimonStage.BurstMode, DigimonStage.Fusion, DigimonStage.SuperUltimate
    };

    [MenuItem("Tools/Digimon Nexus/Régua de tamanhos")]
    public static void Montar()
    {
        // Sai do modo de edição de prefab (a régua pode estar aberta) antes de montar de novo.
        UnityEditor.SceneManagement.StageUtility.GoToMainStage();
        var ajustes = LerAjustes(out _);
        var fichas = Resources.LoadAll<DigimonBase>("Digimons").Where(f => f.Prefab != null)
            .OrderBy(f => System.Array.IndexOf(Ordem, f.Stage)).ThenBy(f => f.name).ToList();
        if (fichas.Count == 0)
        {
            EditorUtility.DisplayDialog("Régua de tamanhos", "Nenhuma ficha com prefab em Resources/Digimons.", "OK");
            return;
        }

        var raiz = new GameObject("ReguaDeTamanhos");
        raiz.AddComponent<ReguaDeTamanhos>();
        var fonte = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        try
        {
            // 1) Cria todos e mede (no tamanho do prefab, sem ajuste).
            var itens = new List<(DigimonBase ficha, GameObject caixa, GameObject modelo, Bounds b)>();
            for (var i = 0; i < fichas.Count; i++)
            {
                var f = fichas[i];
                EditorUtility.DisplayProgressBar("Régua de tamanhos", f.name, (float)i / fichas.Count);
                var caixa = new GameObject(f.name);
                caixa.transform.SetParent(raiz.transform, false);
                var modelo = (GameObject)PrefabUtility.InstantiatePrefab(f.Prefab, caixa.transform);
                modelo.transform.localPosition = Vector3.zero;
                modelo.transform.localRotation = Quaternion.identity;
                // O anel do mapa (Ripple) atrapalha a comparação.
                foreach (var ps in modelo.GetComponentsInChildren<ParticleSystem>(true))
                    if (ps.name.StartsWith("Ripple")) ps.gameObject.SetActive(false);
                PoseParado(f, modelo);
                itens.Add((f, caixa, modelo, Limites(modelo)));
            }

            // Modelos antigos importados sem escala (Agumon, Gabumon, Veemon...) ficam ~1000x menores que os outros:
            // a régua aumenta esses para o tamanho padrão do estágio, como o importador faz com os modelos novos.
            var referencia = AlturaReferencia(itens.Select(i => (i.ficha, i.b.size.y)));
            for (var k = 0; k < itens.Count; k++)
            {
                var it = itens[k];
                if (referencia <= 0f || it.b.size.y <= 0f || it.b.size.y >= referencia * 0.05f) continue;
                it.modelo.transform.localScale *= referencia * PadraoDoEstagio(it.ficha.Stage) / it.b.size.y;
                itens[k] = (it.ficha, it.caixa, it.modelo, Limites(it.modelo));
                Debug.Log($"[Régua de tamanhos] {it.ficha.name}: modelo sem escala, aumentado para o tamanho padrão de {it.ficha.Stage}.");
            }

            SalvarAlturas(itens.Select(i => (i.ficha, i.b.size.y)));

            // 2) Um grupo por estágio (nível de digivolução): todos do grupo sobrepostos no mesmo ponto, para ver
            //    quem sai do tamanho dos outros. Os grupos ficam lado a lado em X, cada um com o nome do estágio em
            //    cima e a lista dos nomes ao lado (os nomes mostram o ajuste, ex.: "Patamon x0.7").
            var x = 0f;
            foreach (var grupo in itens.GroupBy(i => i.ficha.Stage))
            {
                var lista = grupo.ToList();
                var alturaGrupo = Mathf.Max(0.01f, lista.Max(i => i.b.size.y));
                var larguraMax = Mathf.Max(0.01f, lista.Max(i => Mathf.Max(i.b.size.x, i.b.size.z)));
                var linha = alturaGrupo * 0.045f;
                var larguraLista = linha * 9f; // espaço para os nomes ao lado

                var pasta = new GameObject("Estagio_" + grupo.Key);
                pasta.transform.SetParent(raiz.transform, false);
                pasta.transform.localPosition = new Vector3(x + larguraMax / 2f, 0f, 0f);

                var titulo = Rotulo(pasta.transform, fonte, $"{grupo.Key} ({lista.Count})", alturaGrupo * 0.09f);
                titulo.transform.localPosition = new Vector3(0f, alturaGrupo * 1.08f, 0f);

                for (var n = 0; n < lista.Count; n++)
                {
                    var (ficha, caixa, modelo, b) = lista[n];
                    caixa.transform.SetParent(pasta.transform, false);
                    caixa.transform.localPosition = Vector3.zero;
                    // (os pés vão para o chão do grupo no Aplicar do ajuste, já com o tamanho ajustado)
                    var bm = Limites(modelo);
                    if (!DigimonVisual.Finito(bm) || bm.size.y <= 0f)
                        Debug.LogWarning($"[Régua de tamanhos] {ficha.name}: modelo sem limites válidos (malha com NaN?). Confira o prefab.");

                    var rotulo = Rotulo(caixa.transform, fonte, ficha.name, linha * 0.8f);
                    rotulo.anchor = TextAnchor.UpperLeft;
                    rotulo.alignment = TextAlignment.Left;
                    rotulo.transform.localPosition = new Vector3(larguraMax / 2f + linha, alturaGrupo - n * linha * 1.15f, 0f);

                    var ajuste = caixa.AddComponent<AjusteTamanhoDigimon>();
                    ajuste.especie = ficha.name;
                    ajuste.modelo = modelo.transform;
                    ajuste.escalaBase = modelo.transform.localScale;
                    ajuste.rotulo = rotulo;
                    ajuste.ajuste = ajustes.TryGetValue(ficha.name, out var a) ? a : 1f;
                    ajuste.Aplicar();
                }
                x += larguraMax + larguraLista + larguraMax * 0.6f;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(CaminhoPrefab));
            var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, CaminhoPrefab);
            AssetDatabase.OpenAsset(prefab); // abre no modo de edição de prefab
            Debug.Log($"[Régua de tamanhos] {itens.Count} Digimon em {CaminhoPrefab}. Ajuste e clique em \"Salvar ajustes\" na raiz.");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            Object.DestroyImmediate(raiz);
        }
    }

    private static TextMesh Rotulo(Transform pai, Font fonte, string texto, float altura)
    {
        var go = new GameObject("Nome");
        go.transform.SetParent(pai, false);
        var tm = go.AddComponent<TextMesh>();
        tm.font = fonte;
        go.GetComponent<MeshRenderer>().sharedMaterial = fonte.material;
        tm.text = texto;
        tm.fontSize = 64;
        tm.characterSize = 0.1f;
        tm.anchor = TextAnchor.LowerCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        // Ajusta a escala para a linha de texto ter a altura pedida.
        var h = go.GetComponent<MeshRenderer>().bounds.size.y;
        if (h > 0.0001f) go.transform.localScale = Vector3.one * (altura / h);
        return tm;
    }

    /// <summary>Limites da malha na pose atual (deformada pelos ossos), como o jogo mede.</summary>
    private static Bounds Limites(GameObject go)
    {
        var b = DigimonVisual.LimitesDaPose(go, out var ok);
        return ok ? b : new Bounds(go.transform.position, Vector3.zero);
    }

    /// <summary>
    /// Deixa o modelo no primeiro quadro do idle, a pose em que ele aparece no jogo
    /// (na pose de importação muitos ficam com os pés acima ou abaixo do chão).
    /// </summary>
    private static void PoseParado(DigimonBase ficha, GameObject modelo)
    {
        var animator = modelo.GetComponentInChildren<Animator>();
        if (animator == null) return;
        var ctrl = animator.runtimeAnimatorController;
        if (ctrl == null && ficha.Animator != null) ctrl = ficha.Animator.runtimeAnimatorController;
        if (ctrl == null) return;
        AnimationClip idle = null;
        foreach (var c in ctrl.animationClips)
        {
            if (c == null) continue;
            if (c.name.Equals("idle", System.StringComparison.OrdinalIgnoreCase)) { idle = c; break; }
            if (idle == null && c.name.ToLowerInvariant().Contains("idle")) idle = c;
        }
        if (idle == null) return;
        var pos = modelo.transform.localPosition;
        var giro = modelo.transform.localRotation;
        idle.SampleAnimation(animator.gameObject, 0f);
        // O idle pode mexer na raiz: o lugar e o giro continuam os da régua.
        modelo.transform.localPosition = pos;
        modelo.transform.localRotation = giro;
    }

    // ------------------------------------------------------------ Alturas da régua

    public const string CaminhoAlturas = "Assets/Resources/Digimons/altura_regua.txt";
    private const string Referencia = "Palmon"; // o modelo de referência do importador (tamanho 1)

    /// <summary>
    /// Grava a altura de cada modelo como aparece na régua (pose idle, escala do prefab, sem o Ajuste).
    /// O mapa e a batalha usam altura / referência x Ajuste: o tamanho da régua.
    /// </summary>
    /// <summary>Altura do tamanho 1: a do Palmon (ou, sem ele, a mediana dos Rookies).</summary>
    private static float AlturaReferencia(IEnumerable<(DigimonBase ficha, float altura)> medidas)
    {
        var validas = medidas.Where(m => m.altura > 0.0001f && !float.IsNaN(m.altura) && !float.IsInfinity(m.altura)).ToList();
        if (validas.Count == 0) return 0f;
        var refItem = validas.FirstOrDefault(m => m.ficha.name == Referencia);
        if (refItem.ficha != null) return refItem.altura;
        var rookies = validas.Where(m => m.ficha.Stage == DigimonStage.Rookie).Select(m => m.altura).OrderBy(a => a).ToList();
        if (rookies.Count == 0) rookies = validas.Select(m => m.altura).OrderBy(a => a).ToList();
        return rookies[rookies.Count / 2];
    }

    /// <summary>Tamanho padrão por estágio do importador de modelos (só para modelos antigos sem escala).</summary>
    private static float PadraoDoEstagio(DigimonStage e)
    {
        switch (e)
        {
            case DigimonStage.Fresh: return 0.55f;
            case DigimonStage.InTraining: return 0.7f;
            case DigimonStage.Rookie: return 1f;
            case DigimonStage.Champion: case DigimonStage.Armor: return 1.3f;
            case DigimonStage.Ultimate: return 1.6f;
            default: return 1.9f;
        }
    }

    private static void SalvarAlturas(IEnumerable<(DigimonBase ficha, float altura)> medidas)
    {
        var validas = medidas.Where(m => m.altura > 0.0001f && !float.IsNaN(m.altura) && !float.IsInfinity(m.altura)).ToList();
        if (validas.Count == 0) return;
        var referencia = AlturaReferencia(validas);
        var linhas = new List<string>
        {
            "# Altura de cada Digimon na régua de tamanhos (pose idle, escala do prefab, sem o Ajuste).",
            "# Gerado por Tools > Digimon Nexus > Régua de tamanhos. Não edite: ajuste o tamanho na régua (ajuste_tamanho.txt).",
            "# Tamanho no jogo = altura / _referencia x Ajuste.",
            "_referencia=" + referencia.ToString("0.#####", CultureInfo.InvariantCulture)
        };
        linhas.AddRange(validas.OrderBy(m => m.ficha.name, System.StringComparer.OrdinalIgnoreCase)
            .Select(m => $"{m.ficha.name}={m.altura.ToString("0.#####", CultureInfo.InvariantCulture)}"));
        File.WriteAllText(CaminhoAlturas, string.Join("\n", linhas) + "\n");
        AssetDatabase.ImportAsset(CaminhoAlturas);
    }

    // ------------------------------------------------------------ Arquivo de ajustes

    public static Dictionary<string, float> LerAjustes(out List<string> cabecalho)
    {
        var d = new Dictionary<string, float>();
        cabecalho = new List<string>();
        if (!File.Exists(CaminhoAjustes)) return d;
        foreach (var linha in File.ReadAllLines(CaminhoAjustes))
        {
            var l = linha.Trim();
            if (l.StartsWith("#")) { cabecalho.Add(linha); continue; }
            var i = l.IndexOf('=');
            if (i <= 0) continue;
            if (float.TryParse(l.Substring(i + 1).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var a))
                d[l.Substring(0, i).Trim()] = a;
        }
        return d;
    }

    public static void SalvarAjustes(IEnumerable<AjusteTamanhoDigimon> itens)
    {
        var d = LerAjustes(out var cabecalho);
        var mudou = 0;
        foreach (var it in itens)
        {
            if (string.IsNullOrEmpty(it.especie)) continue;
            var v = Mathf.Round(it.ajuste * 100f) / 100f;
            if (!d.TryGetValue(it.especie, out var antes) || !Mathf.Approximately(antes, v)) mudou++;
            d[it.especie] = v;
        }
        var linhas = new List<string>(cabecalho) { "" };
        linhas.AddRange(d.OrderBy(kv => kv.Key, System.StringComparer.OrdinalIgnoreCase)
            .Select(kv => $"{kv.Key}={kv.Value.ToString("0.##", CultureInfo.InvariantCulture)}"));
        File.WriteAllText(CaminhoAjustes, string.Join("\n", linhas) + "\n");
        AssetDatabase.ImportAsset(CaminhoAjustes);
        Debug.Log($"[Régua de tamanhos] Ajustes salvos em {CaminhoAjustes} ({mudou} mudaram).");
    }
}

[CustomEditor(typeof(ReguaDeTamanhos))]
public class ReguaDeTamanhosEditor : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox(
            "Ajuste o tamanho de cada Digimon: selecione-o e mude o campo \"Ajuste\" (ou use a ferramenta de escala no modelo).\n" +
            "1 = tamanho normal · 1.5 = 50% maior · 0.5 = metade.\n" +
            "Depois clique em Salvar ajustes: vale no mapa, na batalha e na Care.", MessageType.Info);

        var itens = ((ReguaDeTamanhos)target).GetComponentsInChildren<AjusteTamanhoDigimon>(true);
        EditorGUILayout.LabelField("Digimon na régua", itens.Length.ToString());
        EditorGUILayout.LabelField("Com ajuste diferente de 1", itens.Count(i => !Mathf.Approximately(i.ajuste, 1f)).ToString());

        EditorGUILayout.Space();
        if (GUILayout.Button("Salvar ajustes", GUILayout.Height(32))) ReguaDeTamanhosMenu.SalvarAjustes(itens);
        if (GUILayout.Button("Recarregar do arquivo"))
        {
            var d = ReguaDeTamanhosMenu.LerAjustes(out _);
            foreach (var it in itens)
            {
                Undo.RecordObject(it, "Recarregar ajustes");
                it.ajuste = d.TryGetValue(it.especie, out var a) ? a : 1f;
                it.Aplicar();
            }
        }
        if (GUILayout.Button("Voltar todos para 1") &&
            EditorUtility.DisplayDialog("Régua de tamanhos", "Voltar todos os ajustes para 1? (só salva no arquivo se você clicar em Salvar ajustes)", "Voltar", "Cancelar"))
        {
            foreach (var it in itens)
            {
                Undo.RecordObject(it, "Voltar ajustes para 1");
                it.ajuste = 1f;
                it.Aplicar();
            }
        }
        if (GUILayout.Button("Montar a régua de novo (todos os Digimon)")) ReguaDeTamanhosMenu.Montar();
    }
}
