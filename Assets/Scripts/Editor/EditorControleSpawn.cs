using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Controle do spawn de Digimons selvagens: densidade, tempo, peso de cada estágio e de cada espécie
/// (ligar/desligar, mais comum/mais raro, habitat e período), com prévia de quanto cada um aparece.
/// Edita Resources/Spawn/ConfigSpawn.asset. Com o jogo rodando, as mudanças valem na hora.
/// </summary>
public class EditorControleSpawn : EditorWindow
{
    private const string Caminho = "Assets/Resources/Spawn/ConfigSpawn.asset";
    private const float TamanhoCelula = 80f; // igual ao da Map_Scene (_DigimonGOP)

    private ConfigSpawn _cfg;
    private List<DigimonBase> _fichas = new List<DigimonBase>();
    private readonly Dictionary<DigimonBase, float> _chance = new Dictionary<DigimonBase, float>();
    private readonly Dictionary<DigimonStage, float> _porEstagio = new Dictionary<DigimonStage, float>();
    private readonly HashSet<DigimonStage> _fechados = new HashSet<DigimonStage>();

    private HabitatDigimon _habitat = HabitatDigimon.Urbano;
    private bool _dia = true;
    private int _nivelTamer = 1;
    private string _busca = "";
    private bool _soAjustados;
    private Vector2 _rolEsq, _rolDir;
    private bool _sujo;

    [MenuItem("Tools/Digimon Nexus/Controle de Spawn")]
    private static void Abrir() => GetWindow<EditorControleSpawn>("Controle de Spawn").minSize = new Vector2(900, 560);

    private void OnEnable()
    {
        _cfg = AssetDatabase.LoadAssetAtPath<ConfigSpawn>(Caminho);
        _fichas = CatalogoDigimon.Todos.Where(f => f != null && f.Prefab != null).Distinct()
            .OrderBy(f => f.name, System.StringComparer.OrdinalIgnoreCase).ToList();
        try { _nivelTamer = Mathf.Max(1, PerfilJogador.Atual.nivel); } catch { _nivelTamer = 1; }
        Recalcular();
    }

    private void OnDisable() => Salvar();
    private void OnLostFocus() => Salvar();

    private void Salvar()
    {
        if (_cfg == null || !_sujo) return;
        AssetDatabase.SaveAssetIfDirty(_cfg);
        _sujo = false;
    }

    // ------------------------------------------------------------ Tela

    private void OnGUI()
    {
        if (_cfg == null)
        {
            EditorGUILayout.HelpBox("Ainda não existe a configuração de spawn.", MessageType.Info);
            if (GUILayout.Button("Criar (com a tabela atual da Map_Scene)", GUILayout.Height(30))) Criar();
            return;
        }

        Undo.RecordObject(_cfg, "Controle de Spawn"); // Ctrl+Z desfaz o que for mexido nesta tela
        EditorGUI.BeginChangeCheck();
        EditorGUILayout.BeginHorizontal();
        Esquerda();
        Direita();
        EditorGUILayout.EndHorizontal();
        if (EditorGUI.EndChangeCheck()) Mudou();
    }

    private void Esquerda()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(380));
        _rolEsq = EditorGUILayout.BeginScrollView(_rolEsq);

        EditorGUILayout.LabelField("Densidade e tempo", EditorStyles.boldLabel);
        _cfg.chanceDePonto = EditorGUILayout.Slider(new GUIContent("Chance de cada ponto", "Quanto maior, mais Digimon no mapa."), _cfg.chanceDePonto, 0f, 1f);
        _cfg.pontosPorCelula = EditorGUILayout.IntSlider(new GUIContent("Pontos por quadra", "Quadra de ~80 m."), _cfg.pontosPorCelula, 1, 6);
        _cfg.cicloMinutos = Mathf.Max(1, EditorGUILayout.IntField(new GUIContent("Ciclo (min)", "De quanto em quanto tempo cada ponto gera um Digimon."), _cfg.cicloMinutos));
        _cfg.duracaoMinutos = Mathf.Clamp(EditorGUILayout.IntField(new GUIContent("Fica no mapa (min)"), _cfg.duracaoMinutos), 1, _cfg.cicloMinutos);
        _cfg.raioVisivelMetros = Mathf.Max(20f, EditorGUILayout.FloatField(new GUIContent("Raio visível (m)"), _cfg.raioVisivelMetros));
        var area = Mathf.PI * _cfg.raioVisivelMetros * _cfg.raioVisivelMetros / (TamanhoCelula * TamanhoCelula);
        var media = area * _cfg.pontosPorCelula * _cfg.chanceDePonto * _cfg.duracaoMinutos / (float)_cfg.cicloMinutos;
        EditorGUILayout.HelpBox($"≈ {media:0.#} Digimon no mapa em volta do jogador, ao mesmo tempo.", MessageType.None);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Sorteio", EditorStyles.boldLabel);
        _cfg.bonusHabitat = Mathf.Max(1f, EditorGUILayout.FloatField(new GUIContent("Bônus no habitat", "Quem vive só em alguns lugares aparece tantas vezes mais lá."), _cfg.bonusHabitat));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Estágios (peso · nível · Tamer mínimo)", EditorStyles.boldLabel);
        foreach (var e in _cfg.estagios)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(Nome(e.estagio), GUILayout.Width(80));
            e.peso = Mathf.Max(0f, EditorGUILayout.FloatField(e.peso, GUILayout.Width(60)));
            e.nivel.x = Mathf.Max(1, EditorGUILayout.IntField(e.nivel.x, GUILayout.Width(36)));
            EditorGUILayout.LabelField("a", GUILayout.Width(12));
            e.nivel.y = Mathf.Max(e.nivel.x, EditorGUILayout.IntField(e.nivel.y, GUILayout.Width(36)));
            EditorGUILayout.LabelField("Tamer", GUILayout.Width(40));
            e.tamerMinimo = Mathf.Max(0, EditorGUILayout.IntField(e.tamerMinimo, GUILayout.Width(36)));
            EditorGUILayout.EndHorizontal();
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Prévia", EditorStyles.boldLabel);
        var lugar = EditorGUILayout.Popup("Lugar", _habitat == HabitatDigimon.Parque ? 1 : _habitat == HabitatDigimon.Agua ? 2 : 0,
            new[] { "Cidade", "Parque", "Água" });
        _habitat = lugar == 1 ? HabitatDigimon.Parque : lugar == 2 ? HabitatDigimon.Agua : HabitatDigimon.Urbano;
        _dia = EditorGUILayout.Popup("Hora", _dia ? 0 : 1, new[] { "Dia", "Noite" }) == 0;
        _nivelTamer = EditorGUILayout.IntSlider("Nível do Tamer", _nivelTamer, 1, 50);

        EditorGUILayout.LabelField("Por estágio", EditorStyles.miniBoldLabel);
        foreach (var kv in _porEstagio.OrderBy(k => Ordem(k.Key)))
            Barra(Nome(kv.Key), kv.Value, new Color(0.35f, 0.6f, 0.95f));
        EditorGUILayout.LabelField("Os 15 que mais aparecem", EditorStyles.miniBoldLabel);
        foreach (var kv in _chance.Where(k => k.Value > 0f).OrderByDescending(k => k.Value).Take(15))
            Barra(kv.Key.name, kv.Value, new Color(0.95f, 0.65f, 0.2f));
        var vivos = _chance.Count(k => k.Value > 0f);
        EditorGUILayout.LabelField($"{vivos} espécies podem aparecer aqui agora.", EditorStyles.miniLabel);

        EditorGUILayout.Space();
        if (GUILayout.Button("Reimportar destaques da tabela da Map_Scene")) ImportarTabelaDaCena();
        GUI.enabled = Application.isPlaying && _DigimonGOP.Instance != null;
        if (GUILayout.Button("Respawnar o mapa agora (jogo rodando)")) _DigimonGOP.Instance.RespawnarTudo();
        GUI.enabled = true;

        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void Direita()
    {
        EditorGUILayout.BeginVertical();
        EditorGUILayout.BeginHorizontal();
        _busca = EditorGUILayout.TextField(_busca, EditorStyles.toolbarSearchField);
        _soAjustados = GUILayout.Toggle(_soAjustados, "Só ajustados", EditorStyles.toolbarButton, GUILayout.Width(90));
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label("Aparece", GUILayout.Width(52));
        GUILayout.Label("Digimon", GUILayout.Width(170));
        GUILayout.Label("Mais comum (x)", GUILayout.Width(170));
        GUILayout.Label("Onde", GUILayout.Width(170));
        GUILayout.Label("Quando", GUILayout.Width(120));
        GUILayout.Label("Chance aqui");
        EditorGUILayout.EndHorizontal();

        _rolDir = EditorGUILayout.BeginScrollView(_rolDir);
        foreach (var grupo in _fichas.GroupBy(f => f.Stage).OrderBy(g => Ordem(g.Key)))
        {
            var itens = grupo.Where(f => (_busca.Length == 0 || f.name.IndexOf(_busca, System.StringComparison.OrdinalIgnoreCase) >= 0)
                                         && (!_soAjustados || Ajustada(_cfg.DaEspecie(f.name)))).ToList();
            if (itens.Count == 0) continue;
            var aberto = !_fechados.Contains(grupo.Key) || _busca.Length > 0;
            var novo = EditorGUILayout.Foldout(aberto, $"{Nome(grupo.Key)} ({itens.Count})", true, EditorStyles.foldoutHeader);
            if (_busca.Length == 0 && novo != aberto) { if (novo) _fechados.Remove(grupo.Key); else _fechados.Add(grupo.Key); }
            if (!novo) continue;
            foreach (var f in itens) Linha(f);
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void Linha(DigimonBase f)
    {
        var esp = _cfg.DaEspecie(f.name);
        var e = esp ?? new ConfigSpawn.Especie { nome = f.name };
        EditorGUILayout.BeginHorizontal();

        var ligado = EditorGUILayout.Toggle(!e.desligado, GUILayout.Width(52));
        EditorGUILayout.LabelField(f.name, Ajustada(esp) ? EditorStyles.boldLabel : EditorStyles.label, GUILayout.Width(170));
        var mult = EditorGUILayout.Slider(e.multiplicador, 0f, 5f, GUILayout.Width(170));

        var habitatAuto = ConfigSpawn.HabitatPadrao(f.Atribute);
        var habitat = (HabitatDigimon)EditorGUILayout.EnumFlagsField(e.habitatProprio ? e.habitats : habitatAuto, GUILayout.Width(170));
        var periodoAuto = ConfigSpawn.PeriodoPadrao(f.Atribute);
        var periodo = (PeriodoDoDia)EditorGUILayout.EnumPopup(e.periodoProprio ? e.periodo : periodoAuto, GUILayout.Width(120));

        _chance.TryGetValue(f, out var c);
        GUILayout.Label(c > 0f ? (c * 100f).ToString(c < 0.01f ? "0.00" : "0.0") + "%" : "-", GUILayout.Width(60));
        if (Ajustada(esp) && GUILayout.Button("x", GUILayout.Width(20)))
        {
            Undo.RecordObject(_cfg, "Spawn");
            _cfg.especies.Remove(esp);
            _cfg.especies = new List<ConfigSpawn.Especie>(_cfg.especies); // zera o índice por nome
            GUI.changed = true;
            EditorGUILayout.EndHorizontal();
            return;
        }
        EditorGUILayout.EndHorizontal();

        var mudou = ligado == e.desligado || !Mathf.Approximately(mult, e.multiplicador) ||
                    habitat != (e.habitatProprio ? e.habitats : habitatAuto) || periodo != (e.periodoProprio ? e.periodo : periodoAuto);
        if (!mudou) return;
        Undo.RecordObject(_cfg, "Spawn");
        var alvo = _cfg.DaEspecie(f.name, true);
        alvo.desligado = !ligado;
        alvo.multiplicador = mult;
        alvo.habitatProprio = habitat != habitatAuto;
        alvo.habitats = habitat;
        alvo.periodoProprio = periodo != periodoAuto;
        alvo.periodo = periodo;
    }

    private static bool Ajustada(ConfigSpawn.Especie e) =>
        e != null && (e.desligado || !Mathf.Approximately(e.multiplicador, 1f) || e.habitatProprio || e.periodoProprio);

    private static void Barra(string nome, float fracao, Color cor)
    {
        var r = GUILayoutUtility.GetRect(100, 16, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(r, new Color(0, 0, 0, 0.15f));
        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width * Mathf.Clamp01(fracao * 4f), r.height), cor); // 25% = barra cheia
        EditorGUI.LabelField(r, $" {nome}  {fracao * 100f:0.0}%", EditorStyles.miniLabel);
    }

    // ------------------------------------------------------------ Cálculo

    private void Mudou()
    {
        EditorUtility.SetDirty(_cfg);
        _sujo = true;
        Recalcular();
        if (Application.isPlaying && _DigimonGOP.Instance != null) _DigimonGOP.Instance.RecarregarTabela();
    }

    /// <summary>Chance de cada espécie aparecer num ponto do lugar/hora/nível escolhidos (a mesma conta do jogo).</summary>
    private void Recalcular()
    {
        _chance.Clear();
        _porEstagio.Clear();
        if (_cfg == null) return;
        var pesos = new Dictionary<DigimonBase, float>();
        var total = 0f;
        foreach (var f in _fichas)
        {
            var e = new GameObjectProbability { digimon = f, probability = 1f };
            _cfg.Aplicar(e, f);
            var p = ConfigSpawn.Peso(e, _habitat, _dia, _nivelTamer);
            pesos[f] = p;
            total += p;
        }
        foreach (var kv in pesos)
        {
            var c = total > 0f ? kv.Value / total : 0f;
            _chance[kv.Key] = c;
            _porEstagio.TryGetValue(kv.Key.Stage, out var s);
            _porEstagio[kv.Key.Stage] = s + c;
        }
    }

    // ------------------------------------------------------------ Criação / tabela da cena

    public void Criar()
    {
        System.IO.Directory.CreateDirectory("Assets/Resources/Spawn");
        _cfg = CreateInstance<ConfigSpawn>();
        AssetDatabase.CreateAsset(_cfg, Caminho);
        ImportarTabelaDaCena();
        AssetDatabase.SaveAssets();
        Recalcular();
    }

    /// <summary>
    /// Traz da tabela da Map_Scene o destaque (0,1 = normal; de x0,5 a x2), o habitat e o período de cada Digimon
    /// que está nela, como ajustes de espécie.
    /// </summary>
    private void ImportarTabelaDaCena()
    {
        const string cenaCaminho = "Assets/Scenes/Map_Scene.unity";
        var aberta = EditorSceneManager.GetSceneByPath(cenaCaminho);
        var abriu = !aberta.isLoaded;
        var cena = abriu ? EditorSceneManager.OpenScene(cenaCaminho, OpenSceneMode.Additive) : aberta;
        try
        {
            _DigimonGOP gop = null;
            foreach (var r in cena.GetRootGameObjects()) { gop = r.GetComponentInChildren<_DigimonGOP>(true); if (gop != null) break; }
            if (gop == null) return;
            var lista = new SerializedObject(gop).FindProperty("digimonLayers");
            Undo.RecordObject(_cfg, "Spawn");
            for (var i = 0; i < lista.arraySize; i++)
            {
                var item = lista.GetArrayElementAtIndex(i);
                var ficha = item.FindPropertyRelative("digimon").objectReferenceValue as DigimonBase;
                if (ficha == null)
                {
                    var camada = item.FindPropertyRelative("gameObjectPlacement").objectReferenceValue as Niantic.Lightship.Maps.MapLayers.Components.LayerGameObjectPlacement;
                    if (camada != null) ficha = CatalogoDigimon.Buscar(camada.Name);
                }
                if (ficha == null) continue;
                var esp = _cfg.DaEspecie(ficha.name, true);
                esp.multiplicador = Mathf.Clamp(item.FindPropertyRelative("probability").floatValue / 0.1f, 0.5f, 2f);
                var hab = (HabitatDigimon)item.FindPropertyRelative("habitats").intValue;
                esp.habitatProprio = hab != ConfigSpawn.HabitatPadrao(ficha.Atribute);
                esp.habitats = hab;
                var per = (PeriodoDoDia)item.FindPropertyRelative("periodo").enumValueIndex;
                esp.periodoProprio = per != ConfigSpawn.PeriodoPadrao(ficha.Atribute);
                esp.periodo = per;
            }
            EditorUtility.SetDirty(_cfg);
            _sujo = true;
        }
        finally
        {
            if (abriu) EditorSceneManager.CloseScene(cena, true);
        }
        Recalcular();
    }

    private static int Ordem(DigimonStage s)
    {
        switch (s)
        {
            case DigimonStage.Fresh: return 0;
            case DigimonStage.InTraining: return 1;
            case DigimonStage.Rookie: return 2;
            case DigimonStage.Champion: return 3;
            case DigimonStage.Armor: return 4;
            case DigimonStage.Ultimate: return 5;
            case DigimonStage.Mega: return 6;
            default: return 7 + (int)s;
        }
    }

    private static string Nome(DigimonStage s) => s == DigimonStage.InTraining ? "In-Training" : s.ToString();
}
