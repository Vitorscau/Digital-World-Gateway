using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ajuste dos drops: para cada item, a raridade (peso), o nível mínimo do Tamer, os elementos cujos Digimon soltam e as
/// espécies que soltam como item típico (o dobro de chance); a chance de drop por estágio; e um simulador que mostra a
/// chance de cada item cair de um Digimon escolhido. Salva em Assets/Resources/Digimons/drops.txt (vale no build).
/// </summary>
public class EditorDropsItens : EditorWindow
{
    private const string Caminho = "Assets/Resources/" + Itens.ArquivoDrops + ".txt";

    private static readonly Dictionary<CategoriaItem, Color> CorCategoria = new Dictionary<CategoriaItem, Color>
    {
        { CategoriaItem.Cura, new Color(0.45f, 0.85f, 0.5f) },
        { CategoriaItem.Comida, new Color(1f, 0.7f, 0.35f) },
        { CategoriaItem.Batalha, new Color(0.95f, 0.45f, 0.45f) },
        { CategoriaItem.Chip, new Color(0.45f, 0.7f, 1f) },
        { CategoriaItem.Cuidado, new Color(0.8f, 0.6f, 1f) },
        { CategoriaItem.Skill, new Color(1f, 0.85f, 0.3f) },
        { CategoriaItem.Especial, new Color(0.6f, 0.6f, 0.7f) },
    };

    private List<DigimonBase> _fichas = new List<DigimonBase>();
    private string[] _nomesFichas = new string[0];
    private string _busca = "", _buscaEspecie = "", _buscaSimulador = "";
    private Vector2 _rolagemLista, _rolagemItem, _rolagemEspecies, _rolagemSimulador;
    private string _sel;
    private bool _naoSalvo;
    private int _aba;
    private DigimonBase _simulado;
    private int _nivelTamer = 10;

    [MenuItem("Tools/Digimon Nexus/Drops dos itens")]
    private static void Abrir() => GetWindow<EditorDropsItens>("Drops dos itens").minSize = new Vector2(820, 560);

    private void OnEnable()
    {
        Itens.CarregarDrops();
        _fichas = AssetDatabase.FindAssets("t:DigimonBase")
            .Select(g => AssetDatabase.LoadAssetAtPath<DigimonBase>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(f => f != null)
            .GroupBy(f => f.name, System.StringComparer.OrdinalIgnoreCase).Select(g => g.First())
            .OrderBy(f => f.name, System.StringComparer.OrdinalIgnoreCase).ToList();
        _nomesFichas = _fichas.Select(f => f.name).ToArray();
        if (_sel == null && Itens.Todos.Count > 0) _sel = Itens.Todos[0].Id;
    }

    private void OnDisable()
    {
        if (!_naoSalvo) return;
        if (EditorUtility.DisplayDialog("Drops dos itens", "Salvar as mudanças nos drops antes de fechar?", "Salvar", "Descartar")) Salvar();
        else Itens.CarregarDrops();
    }

    // ------------------------------------------------------------ Tela

    private void OnGUI()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            _aba = GUILayout.Toolbar(_aba, new[] { "Itens", "Chance por estágio", "Simular um Digimon" }, EditorStyles.toolbarButton, GUILayout.Width(420));
            GUILayout.FlexibleSpace();
            if (_naoSalvo) GUILayout.Label("● não salvo", EditorStyles.miniBoldLabel);
            if (GUILayout.Button("Padrão do código", EditorStyles.toolbarButton) &&
                EditorUtility.DisplayDialog("Drops dos itens", "Voltar todos os drops para o padrão do código?", "Voltar", "Cancelar"))
            { Itens.UsarDropsPadrao(); _naoSalvo = true; }
            using (new EditorGUI.DisabledScope(!_naoSalvo))
            {
                if (GUILayout.Button("Descartar", EditorStyles.toolbarButton)) { Itens.CarregarDrops(); _naoSalvo = false; }
                if (GUILayout.Button("Salvar", EditorStyles.toolbarButton, GUILayout.Width(70))) Salvar();
            }
        }

        switch (_aba)
        {
            case 0: AbaItens(); break;
            case 1: AbaEstagios(); break;
            default: AbaSimulador(); break;
        }
    }

    private void AbaItens()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            // Lista de itens
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(260)))
            {
                _busca = EditorGUILayout.TextField(_busca, EditorStyles.toolbarSearchField);
                _rolagemLista = EditorGUILayout.BeginScrollView(_rolagemLista);
                CategoriaItem? ultima = null;
                foreach (var i in Itens.Todos.OrderBy(x => x.Categoria))
                {
                    if (_busca.Length > 0 && i.Nome.IndexOf(_busca, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (ultima != i.Categoria) { ultima = i.Categoria; GUILayout.Label(i.Categoria.ToString(), EditorStyles.boldLabel); }
                    var r = GUILayoutUtility.GetRect(240, 24);
                    if (i.Id == _sel) EditorGUI.DrawRect(r, new Color(0.24f, 0.48f, 0.9f, 0.45f));
                    DesenharIcone(new Rect(r.x + 2, r.y + 2, 20, 20), i);
                    var semDrop = Elementos(i.Id).Count == 0 && Especies(i.Id).Count == 0;
                    GUI.Label(new Rect(r.x + 28, r.y + 4, r.width - 28, 18),
                        i.Nome + (semDrop ? "  (ninguém solta)" : $"  ({Elementos(i.Id).Count} el. · {Especies(i.Id).Count} esp.)"),
                        semDrop ? EditorStyles.miniLabel : EditorStyles.label);
                    if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
                    { _sel = i.Id; _buscaEspecie = ""; GUI.FocusControl(null); Event.current.Use(); }
                }
                EditorGUILayout.EndScrollView();
            }

            var item = Itens.Buscar(_sel);
            using (new EditorGUILayout.VerticalScope())
            {
                if (item == null) { GUILayout.Label("Escolha um item."); return; }
                _rolagemItem = EditorGUILayout.BeginScrollView(_rolagemItem);
                PainelItem(item);
                EditorGUILayout.EndScrollView();
            }
        }
    }

    private void PainelItem(DefinicaoItem item)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            var r = GUILayoutUtility.GetRect(64, 64, GUILayout.Width(64));
            DesenharIcone(r, item);
            using (new EditorGUILayout.VerticalScope())
            {
                GUILayout.Label(item.Nome, EditorStyles.largeLabel);
                GUILayout.Label($"{item.Categoria} · {item.Id}", EditorStyles.miniLabel);
                GUILayout.Label(item.Descricao, EditorStyles.wordWrappedMiniLabel);
            }
        }
        EditorGUILayout.Space(6);

        EditorGUI.BeginChangeCheck();
        var peso = EditorGUILayout.FloatField(new GUIContent("Peso (raridade)",
            "Quanto maior, mais comum. Vale para o drop e também para os prêmios (vitória, Encrypted Data). 0 = nunca aparece."), item.Peso);
        var nivel = EditorGUILayout.IntField(new GUIContent("Nível mínimo do Tamer",
            "Antes deste nível o item não cai nem aparece nos prêmios. 0 = desde o começo."), item.NivelMin);
        if (EditorGUI.EndChangeCheck()) { item.Peso = Mathf.Max(0f, peso); item.NivelMin = Mathf.Max(0, nivel); _naoSalvo = true; }

        EditorGUILayout.Space(8);
        GUILayout.Label("Elementos que soltam", EditorStyles.boldLabel);
        GUILayout.Label("Todo Digimon selvagem destes elementos pode soltar o item.", EditorStyles.miniLabel);
        var els = Elementos(item.Id);
        var todos = (DigimonAttribute[])System.Enum.GetValues(typeof(DigimonAttribute));
        for (var linha = 0; linha < todos.Length; linha += 5)
            using (new EditorGUILayout.HorizontalScope())
                foreach (var e in todos.Skip(linha).Take(5))
                {
                    var tem = els.Contains(e);
                    var cor = GUI.backgroundColor;
                    if (tem) GUI.backgroundColor = new Color(0.5f, 0.9f, 0.55f);
                    if (GUILayout.Toggle(tem, e.ToString(), "Button", GUILayout.Width(95)) != tem)
                    { if (tem) els.Remove(e); else els.Add(e); _naoSalvo = true; }
                    GUI.backgroundColor = cor;
                }

        EditorGUILayout.Space(8);
        var esp = Especies(item.Id);
        GUILayout.Label($"Espécies que soltam ({esp.Count})", EditorStyles.boldLabel);
        GUILayout.Label("Item típico da espécie: cai mesmo se o elemento não estiver marcado, com o dobro de chance.", EditorStyles.miniLabel);
        foreach (var nome in esp.ToList())
            using (new EditorGUILayout.HorizontalScope())
            {
                var existe = _nomesFichas.Any(n => string.Equals(n, nome, System.StringComparison.OrdinalIgnoreCase));
                GUILayout.Label(existe ? nome : nome + "  (não existe no jogo)", GUILayout.Width(260));
                if (GUILayout.Button("Tirar", GUILayout.Width(60))) { esp.Remove(nome); _naoSalvo = true; }
            }

        EditorGUILayout.Space(4);
        _buscaEspecie = EditorGUILayout.TextField("Adicionar espécie", _buscaEspecie, EditorStyles.toolbarSearchField);
        if (_buscaEspecie.Length > 0)
        {
            _rolagemEspecies = EditorGUILayout.BeginScrollView(_rolagemEspecies, GUILayout.Height(140));
            foreach (var f in _fichas.Where(f => f.name.IndexOf(_buscaEspecie, System.StringComparison.OrdinalIgnoreCase) >= 0).Take(40))
            {
                if (esp.Any(n => string.Equals(n, f.name, System.StringComparison.OrdinalIgnoreCase))) continue;
                if (GUILayout.Button($"+ {f.name}   ({f.Stage}, {f.Atribute})", EditorStyles.miniButtonLeft))
                { esp.Add(f.name); _naoSalvo = true; }
            }
            EditorGUILayout.EndScrollView();
        }

        // Resumo: quantos Digimon do jogo podem soltar.
        EditorGUILayout.Space(8);
        var quem = _fichas.Where(f => els.Contains(f.Atribute) || esp.Any(n => string.Equals(n, f.name, System.StringComparison.OrdinalIgnoreCase))).ToList();
        GUILayout.Label($"{quem.Count} Digimon do jogo podem soltar este item.", EditorStyles.helpBox);
    }

    private void AbaEstagios()
    {
        EditorGUILayout.Space(6);
        GUILayout.Label("Chance de um Digimon derrotado soltar algum item (depois é sorteado qual).", EditorStyles.wordWrappedLabel);
        EditorGUILayout.Space(4);
        foreach (DigimonStage e in System.Enum.GetValues(typeof(DigimonStage)))
        {
            EditorGUI.BeginChangeCheck();
            var pct = EditorGUILayout.Slider(e.ToString(), Itens.ChanceDeDrop(e) * 100f, 0f, 100f);
            if (EditorGUI.EndChangeCheck()) { Itens.ChancePorEstagio[e] = Mathf.Round(pct) / 100f; _naoSalvo = true; }
        }
        GUILayout.Label("Valores em %.", EditorStyles.miniLabel);
    }

    private void AbaSimulador()
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(260)))
            {
                _buscaSimulador = EditorGUILayout.TextField(_buscaSimulador, EditorStyles.toolbarSearchField);
                _rolagemLista = EditorGUILayout.BeginScrollView(_rolagemLista);
                foreach (var f in _fichas)
                {
                    if (_buscaSimulador.Length > 0 && f.name.IndexOf(_buscaSimulador, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var estilo = f == _simulado ? EditorStyles.boldLabel : EditorStyles.label;
                    if (GUILayout.Button($"{f.name}  ({f.Stage}, {f.Atribute})", estilo)) _simulado = f;
                }
                EditorGUILayout.EndScrollView();
            }

            using (new EditorGUILayout.VerticalScope())
            {
                _nivelTamer = EditorGUILayout.IntSlider("Nível do Tamer", _nivelTamer, 1, 60);
                if (_simulado == null) { GUILayout.Label("Escolha um Digimon na lista.", EditorStyles.helpBox); return; }
                var chance = Itens.ChanceDeDrop(_simulado);
                var candidatos = Itens.CandidatosDeDrop(_simulado, _nivelTamer);
                var total = candidatos.Sum(c => c.peso);
                GUILayout.Label($"{_simulado.name} ({_simulado.Stage}, {_simulado.Atribute}): solta algum item em {chance * 100f:0}% das vitórias.", EditorStyles.boldLabel);
                if (candidatos.Count == 0 || total <= 0f) { GUILayout.Label("Nenhum item disponível neste nível.", EditorStyles.helpBox); return; }

                _rolagemSimulador = EditorGUILayout.BeginScrollView(_rolagemSimulador);
                foreach (var (item, peso) in candidatos.OrderByDescending(c => c.peso))
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        var r = GUILayoutUtility.GetRect(22, 22, GUILayout.Width(22));
                        DesenharIcone(r, item);
                        var daEspecie = Especies(item.Id).Any(n => string.Equals(n, _simulado.name, System.StringComparison.OrdinalIgnoreCase));
                        GUILayout.Label(item.Nome + (daEspecie ? "  ★ típico" : ""), GUILayout.Width(200));
                        var dentro = peso / total;
                        var barra = GUILayoutUtility.GetRect(160, 18, GUILayout.Width(160));
                        EditorGUI.ProgressBar(barra, dentro, $"{dentro * 100f:0.#}% dos drops");
                        GUILayout.Label($"= {dentro * chance * 100f:0.##}% por vitória", GUILayout.Width(140));
                        if (GUILayout.Button("Editar", GUILayout.Width(50))) { _sel = item.Id; _aba = 0; }
                    }
                EditorGUILayout.EndScrollView();
                GUILayout.Label("★ = item da espécie (dobro de chance). Itens com nível mínimo acima do Tamer não aparecem.", EditorStyles.miniLabel);
            }
        }
    }

    // ------------------------------------------------------------ Apoio

    private static List<DigimonAttribute> Elementos(string id)
    {
        if (!Itens.ElementosDoItem.TryGetValue(id, out var l)) Itens.ElementosDoItem[id] = l = new List<DigimonAttribute>();
        return l;
    }

    private static List<string> Especies(string id)
    {
        if (!Itens.EspeciesDoItem.TryGetValue(id, out var l)) Itens.EspeciesDoItem[id] = l = new List<string>();
        return l;
    }

    private static void DesenharIcone(Rect r, DefinicaoItem i)
    {
        EditorGUI.DrawRect(r, CorCategoria.TryGetValue(i.Categoria, out var c) ? c * 0.8f : Color.gray);
        var s = Itens.Icone(i.Id);
        if (s == null) return;
        var t = s.texture;
        var tr = s.textureRect;
        var uv = new Rect(tr.x / t.width, tr.y / t.height, tr.width / t.width, tr.height / t.height);
        var m = r.width * 0.12f;
        GUI.DrawTextureWithTexCoords(new Rect(r.x + m, r.y + m, r.width - 2 * m, r.height - 2 * m), t, uv);
    }

    private void Salvar()
    {
        File.WriteAllText(Caminho, Itens.TextoDrops(), new System.Text.UTF8Encoding(false));
        AssetDatabase.ImportAsset(Caminho);
        Itens.CarregarDrops();
        _naoSalvo = false;
        Debug.Log($"[Drops] Salvo em {Caminho}.");
    }
}
