using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Árvore de digivolução: liga/desliga Digimon no jogo, mostra de quem cada um vem e para quem vai (com o requisito
/// de cada caminho, calculado pelas mesmas regras do jogo) e edita os requisitos.
/// Mexe direto nos arquivos que o jogo lê (salva na hora):
///   Resources/Digimons/indisponiveis.txt     quem está desligado
///   Resources/Digivolucao/arvore.txt         para quem cada um digivolve (o primeiro é a linha principal)
///   Resources/Digivolucao/requisitos_ts.txt  Tamer Rank + status para chegar num Digimon
///   Resources/Digivolucao/foco.txt           o status de treino que leva a um Digimon
///   Resources/Digivolucao/armadura.txt       Digi-Egg e bases das armaduras
///   Resources/Digivolucao/descuido.txt       qual destino da linha é a forma de mau cuidado
///   Resources/Digivolucao/regras.txt         tempo, treino, amizade e erros por estágio
/// </summary>
public class EditorArvoreDigivolucao : EditorWindow
{
    private const string Pasta = "Assets/Resources/Digivolucao/";
    private const string CaminhoIndisponiveis = "Assets/Resources/" + CatalogoDigimon.ArquivoIndisponiveis + ".txt";
    private static readonly string[] Siglas = { "HP", "SP", "ATK", "DEF", "INT", "SPD", "SPI" };

    // ------------------------------------------------------------ Arquivo de linhas "Chave <sep> valor"

    /// <summary>Um arquivo de texto editado linha a linha: mantém comentários e ordem, troca só a linha da chave.</summary>
    private class Arquivo
    {
        private readonly string _caminho, _sep;
        public List<string> Linhas = new List<string>();

        public Arquivo(string caminho, string sep)
        {
            _caminho = caminho;
            _sep = sep;
            Ler();
        }

        public void Ler()
        {
            Linhas = File.Exists(_caminho)
                ? File.ReadAllText(_caminho).Replace("\r\n", "\n").Split('\n').ToList()
                : new List<string>();
            while (Linhas.Count > 0 && Linhas[Linhas.Count - 1].Trim().Length == 0) Linhas.RemoveAt(Linhas.Count - 1);
        }

        public string ChaveDe(string linha)
        {
            var t = linha.Trim();
            if (t.Length == 0 || t.StartsWith("#")) return null;
            var i = t.IndexOf(_sep, StringComparison.Ordinal);
            return i <= 0 ? null : CatalogoDigimon.Normalizar(t.Substring(0, i));
        }

        public string NomeDe(string linha)
        {
            var t = linha.Trim();
            var i = t.IndexOf(_sep, StringComparison.Ordinal);
            return i <= 0 ? null : t.Substring(0, i).Trim();
        }

        public int Indice(string nome)
        {
            var n = CatalogoDigimon.Normalizar(nome);
            for (var i = 0; i < Linhas.Count; i++) if (ChaveDe(Linhas[i]) == n) return i;
            return -1;
        }

        /// <summary>O que vem depois do separador, ou null se o nome não tem linha.</summary>
        public string Valor(string nome)
        {
            var i = Indice(nome);
            if (i < 0) return null;
            var t = Linhas[i].Trim();
            return t.Substring(t.IndexOf(_sep, StringComparison.Ordinal) + _sep.Length).Trim();
        }

        /// <summary>Troca (ou cria no fim) a linha deste nome; null apaga.</summary>
        public void Definir(string nome, string valor)
        {
            var i = Indice(nome);
            if (valor == null) { if (i >= 0) Linhas.RemoveAt(i); }
            else
            {
                var linha = $"{nome} {_sep} {valor}".TrimEnd();
                if (i >= 0) Linhas[i] = linha; else Linhas.Add(linha);
            }
            Salvar();
        }

        public IEnumerable<(string nome, string valor)> Entradas()
        {
            foreach (var l in Linhas)
            {
                if (ChaveDe(l) == null) continue;
                var t = l.Trim();
                yield return (NomeDe(l), t.Substring(t.IndexOf(_sep, StringComparison.Ordinal) + _sep.Length).Trim());
            }
        }

        public void Salvar() => Gravar(_caminho, Linhas);
    }

    private static void Gravar(string caminho, List<string> linhas)
    {
        File.WriteAllText(caminho, string.Join("\n", linhas) + "\n", new UTF8Encoding(false));
        AssetDatabase.ImportAsset(caminho, ImportAssetOptions.ForceSynchronousImport);
        Recarregar();
    }

    /// <summary>O jogo esquece o que leu dos arquivos (vale também com o jogo rodando).</summary>
    private static void Recarregar()
    {
        Digivolucao.Recarregar();
        CatalogoDigimon.RecarregarDisponiveis();
        Digitamas.Recarregar();
        Digidex.Recarregar();
    }

    // ------------------------------------------------------------ Estado

    private Arquivo _arvore, _ts, _foco, _armadura, _descuido;
    private List<string> _dna = new List<string>();
    private HashSet<string> _indisponiveis = new HashSet<string>();
    private List<DigimonBase> _fichas = new List<DigimonBase>();
    private DigimonBase _sel;

    private int _aba;
    private string _busca = "";
    private int _filtroEstagio; // 0 = todos
    private int _filtroDisp;    // 0 = todos, 1 = disponíveis, 2 = indisponíveis
    private readonly Dictionary<string, string> _buscaNovo = new Dictionary<string, string>();
    private Vector2 _rolLista, _rolFicha, _rolRegras;
    private readonly List<DigimonBase> _historico = new List<DigimonBase>();

    private static readonly string[] NomesEstagio = { "Todos", "Fresh", "In-Training", "Rookie", "Champion", "Armor", "Ultimate", "Mega", "Outros" };

    [MenuItem("Tools/Digimon Nexus/Árvore de Digivolução")]
    private static void Abrir() => GetWindow<EditorArvoreDigivolucao>("Árvore de Digivolução").minSize = new Vector2(980, 560);

    private void OnEnable() => Ler();

    private void Ler()
    {
        _arvore = new Arquivo(Pasta + "arvore.txt", "->");
        _ts = new Arquivo(Pasta + "requisitos_ts.txt", "=");
        _foco = new Arquivo(Pasta + "foco.txt", "=");
        _armadura = new Arquivo(Pasta + "armadura.txt", "=");
        _descuido = new Arquivo(Pasta + "descuido.txt", "=");
        _dna = File.Exists(Pasta + "dna.txt")
            ? File.ReadAllLines(Pasta + "dna.txt").Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToList()
            : new List<string>();
        _indisponiveis = new HashSet<string>();
        if (File.Exists(CaminhoIndisponiveis))
            foreach (var l in File.ReadAllLines(CaminhoIndisponiveis))
                if (l.Trim().Length > 0 && !l.Trim().StartsWith("#")) _indisponiveis.Add(CatalogoDigimon.Normalizar(l));
        Recarregar();
        _fichas = CatalogoDigimon.Todos.Where(f => f != null && f.Prefab != null).Distinct()
            .OrderBy(f => Ordem(f.Stage)).ThenBy(f => f.name, StringComparer.OrdinalIgnoreCase).ToList();
        if (_sel != null && !_fichas.Contains(_sel)) _sel = null;
    }

    private static int Ordem(DigimonStage e)
    {
        switch (e)
        {
            case DigimonStage.Fresh: return 0;
            case DigimonStage.InTraining: return 1;
            case DigimonStage.Rookie: return 2;
            case DigimonStage.Champion: return 3;
            case DigimonStage.Armor: return 4;
            case DigimonStage.Ultimate: return 5;
            case DigimonStage.Mega: return 6;
            default: return 7;
        }
    }

    private static string NomeEstagio(DigimonStage e) => NomesEstagio[Ordem(e) + 1];

    private bool Disponivel(DigimonBase f) => f != null && !_indisponiveis.Contains(CatalogoDigimon.Normalizar(f.name));

    private void DefinirDisponivel(IEnumerable<DigimonBase> fichas, bool ligado)
    {
        foreach (var f in fichas)
        {
            if (ligado) _indisponiveis.Remove(CatalogoDigimon.Normalizar(f.name));
            else _indisponiveis.Add(CatalogoDigimon.Normalizar(f.name));
        }
        var nomes = _fichas.Where(f => !Disponivel(f)).Select(f => f.name).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        // Mantém também nomes que estavam no arquivo mas não têm ficha com modelo agora.
        foreach (var n in _indisponiveis)
            if (!_fichas.Any(f => CatalogoDigimon.Normalizar(f.name) == n)) nomes.Add(n);
        var linhas = new List<string>
        {
            "# Digimon desligados: não aparecem no mapa, raids, ovos, Digidex nem como destino de digivolução/DNA.",
            "# Quem o jogador já tem continua funcionando. Uma espécie por linha.",
            "# Editado em Tools/Digimon Nexus/Árvore de Digivolução.",
        };
        linhas.AddRange(nomes);
        Directory.CreateDirectory(Path.GetDirectoryName(CaminhoIndisponiveis));
        Gravar(CaminhoIndisponiveis, linhas);
    }

    // ------------------------------------------------------------ Tela

    private void OnGUI()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        _aba = GUILayout.Toolbar(_aba, new[] { "Digimons", "Regras por estágio" }, EditorStyles.toolbarButton, GUILayout.Width(260));
        GUILayout.FlexibleSpace();
        GUILayout.Label("As mudanças são salvas na hora nos arquivos de Resources.", EditorStyles.miniLabel);
        if (GUILayout.Button("Reler arquivos", EditorStyles.toolbarButton, GUILayout.Width(100))) Ler();
        EditorGUILayout.EndHorizontal();

        if (_aba == 1) { Regras(); return; }
        EditorGUILayout.BeginHorizontal();
        Lista();
        Ficha();
        EditorGUILayout.EndHorizontal();
    }

    // ------------------------------------------------------------ Lista (esquerda)

    private IEnumerable<DigimonBase> Filtrados()
    {
        foreach (var f in _fichas)
        {
            if (_busca.Length > 0 && f.name.IndexOf(_busca, StringComparison.OrdinalIgnoreCase) < 0 &&
                (f.Name ?? "").IndexOf(_busca, StringComparison.OrdinalIgnoreCase) < 0) continue;
            if (_filtroEstagio > 0 && Ordem(f.Stage) != _filtroEstagio - 1) continue;
            if (_filtroDisp == 1 && !Disponivel(f)) continue;
            if (_filtroDisp == 2 && Disponivel(f)) continue;
            yield return f;
        }
    }

    private void Lista()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(300));
        _busca = EditorGUILayout.TextField("Buscar", _busca);
        _filtroEstagio = EditorGUILayout.Popup("Estágio", _filtroEstagio, NomesEstagio);
        _filtroDisp = EditorGUILayout.Popup("Mostrar", _filtroDisp, new[] { "Todos", "Só disponíveis", "Só indisponíveis" });

        var lista = Filtrados().ToList();
        var desligados = _fichas.Count(f => !Disponivel(f));
        EditorGUILayout.LabelField($"{lista.Count} na lista · {_fichas.Count - desligados} disponíveis · {desligados} indisponíveis", EditorStyles.miniLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Ligar os da lista") && Confirmar($"Deixar disponíveis os {lista.Count} Digimon da lista?")) DefinirDisponivel(lista, true);
        if (GUILayout.Button("Desligar os da lista") && Confirmar($"Deixar indisponíveis os {lista.Count} Digimon da lista?")) DefinirDisponivel(lista, false);
        EditorGUILayout.EndHorizontal();

        _rolLista = EditorGUILayout.BeginScrollView(_rolLista, "box");
        var estiloSel = new GUIStyle(EditorStyles.label) { fontStyle = FontStyle.Bold };
        foreach (var f in lista)
        {
            EditorGUILayout.BeginHorizontal();
            var disp = Disponivel(f);
            var novo = EditorGUILayout.Toggle(disp, GUILayout.Width(16));
            if (novo != disp) DefinirDisponivel(new[] { f }, novo);
            var cor = GUI.color;
            if (!disp) GUI.color = new Color(1f, 1f, 1f, 0.45f);
            DesenharSprite(f, 22f);
            if (GUILayout.Button($"{f.name}  ({NomeEstagio(f.Stage)})", f == _sel ? estiloSel : EditorStyles.label, GUILayout.Height(22))) Selecionar(f);
            GUI.color = cor;
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private static bool Confirmar(string msg) => EditorUtility.DisplayDialog("Árvore de Digivolução", msg, "Sim", "Cancelar");

    private void Selecionar(DigimonBase f)
    {
        if (f == null || f == _sel) return;
        if (_sel != null) { _historico.Add(_sel); if (_historico.Count > 30) _historico.RemoveAt(0); }
        _sel = f;
        _buscaNovo.Clear();
        GUI.FocusControl(null);
    }

    // ------------------------------------------------------------ Ficha (direita)

    private void Ficha()
    {
        EditorGUILayout.BeginVertical();
        if (_sel == null)
        {
            EditorGUILayout.HelpBox("Escolha um Digimon na lista.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }
        _rolFicha = EditorGUILayout.BeginScrollView(_rolFicha);
        Cabecalho();
        EditorGUILayout.Space(6);
        VemDe();
        EditorGUILayout.Space(6);
        RequisitoParaChegar();
        EditorGUILayout.Space(6);
        DigivolvePara();
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    private void Cabecalho()
    {
        EditorGUILayout.BeginHorizontal("box");
        var prev = AssetPreview.GetAssetPreview(_sel.Prefab);
        if (prev == null && AssetPreview.IsLoadingAssetPreview(_sel.Prefab.GetInstanceID())) Repaint();
        GUILayout.Label(prev != null ? prev : AssetPreview.GetMiniThumbnail(_sel.Prefab), GUILayout.Width(90), GUILayout.Height(90));
        DesenharSprite(_sel, 90f); // a sprite pixel ao lado do modelo 3D
        EditorGUILayout.BeginVertical();
        EditorGUILayout.BeginHorizontal();
        GUI.enabled = _historico.Count > 0;
        if (GUILayout.Button("◀ Voltar", GUILayout.Width(70)))
        {
            var ant = _historico[_historico.Count - 1];
            _historico.RemoveAt(_historico.Count - 1);
            _sel = ant;
        }
        GUI.enabled = true;
        GUILayout.Label(_sel.name, new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 });
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("Ficha", GUILayout.Width(50))) { Selection.activeObject = _sel; EditorGUIUtility.PingObject(_sel); }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.LabelField($"{NomeEstagio(_sel.Stage)} · {_sel.Atribute} · {Digivolucao.TextoTempoDoEstagio(_sel)}");
        var disp = Disponivel(_sel);
        var novo = EditorGUILayout.ToggleLeft(new GUIContent("Disponível no jogo",
            "Desligado: não aparece no mapa, nas raids, nos ovos, na Digidex nem como destino de digivolução/DNA. Quem o jogador já tem continua."), disp, EditorStyles.boldLabel);
        if (novo != disp) DefinirDisponivel(new[] { _sel }, novo);
        if (!disp) EditorGUILayout.HelpBox("Indisponível: ninguém digivolve para ele e ele não aparece no jogo.", MessageType.Warning);
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndHorizontal();
    }

    /// <summary>
    /// Desenha a sprite pixel da espécie (o primeiro quadro, do V-Pet ou do Digimon World) num quadrado de
    /// <paramref name="tam"/> px, ou um espaço vazio se ela não tiver sprite.
    /// </summary>
    private static void DesenharSprite(DigimonBase f, float tam)
    {
        var r = GUILayoutUtility.GetRect(tam, tam, GUILayout.Width(tam), GUILayout.Height(tam));
        if (Event.current.type != EventType.Repaint) return;
        var q = f != null ? SpritesDigimon.Quadros(f) : null;
        if (q == null || q.Length == 0 || q[0] == null) return;
        var s = q[0];
        var tex = s.texture;
        var tr = s.textureRect;
        GUI.DrawTextureWithTexCoords(r, tex, new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height), true);
    }

    /// <summary>Botão com a sprite e o nome de um Digimon (vai para ele) e o estado (indisponível / sem ficha).</summary>
    private void BotaoDigimon(string nome, float largura = 170f)
    {
        var f = CatalogoDigimon.Buscar(nome);
        DesenharSprite(f, 22f);
        var cor = GUI.color;
        if (f == null || f.Prefab == null) GUI.color = new Color(1f, 0.55f, 0.55f);
        else if (!Disponivel(f)) GUI.color = new Color(1f, 1f, 1f, 0.5f);
        if (GUILayout.Button(new GUIContent(nome, f == null ? "Não existe ficha com esse nome" : f.Prefab == null ? "Sem modelo" : !Disponivel(f) ? "Indisponível" : NomeEstagio(f.Stage)),
                EditorStyles.miniButton, GUILayout.Width(largura)) && f != null && _fichas.Contains(f))
            Selecionar(f);
        GUI.color = cor;
    }

    // ---------- Vem de

    private void VemDe()
    {
        EditorGUILayout.LabelField("Vem de", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical("box");
        var n = CatalogoDigimon.Normalizar(_sel.name);
        var mostrados = new HashSet<string>();

        var daArvore = _arvore.Entradas().Where(e => Destinos(e.valor).Any(d => CatalogoDigimon.Normalizar(d) == n)).ToList();
        foreach (var (origem, valor) in daArvore)
        {
            var pos = Destinos(valor).FindIndex(d => CatalogoDigimon.Normalizar(d) == n);
            EditorGUILayout.BeginHorizontal();
            BotaoDigimon(origem);
            GUILayout.Label(pos == 0 ? "linha principal" : $"alternativa {pos + 1}", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
            mostrados.Add(CatalogoDigimon.Normalizar(origem));
        }

        var arm = _armadura.Valor(_sel.name);
        if (arm != null)
        {
            var partes = arm.Split(new[] { "<-" }, 2, StringSplitOptions.None);
            var bases = partes.Length > 1 ? partes[1].Split(',').Select(s => s.Trim()).Where(s => s.Length > 0) : Enumerable.Empty<string>();
            foreach (var b in bases)
            {
                if (!mostrados.Add(CatalogoDigimon.Normalizar(b))) continue;
                EditorGUILayout.BeginHorizontal();
                BotaoDigimon(b);
                GUILayout.Label($"Armor Digivolution (Digi-Egg of {partes[0].Trim()})", EditorStyles.miniLabel);
                EditorGUILayout.EndHorizontal();
            }
        }

        foreach (var l in _dna)
        {
            var eq = l.IndexOf('=');
            if (eq <= 0) continue;
            var resultados = l.Substring(eq + 1).Split('/').Select(s => CatalogoDigimon.Normalizar(s));
            if (!resultados.Contains(n)) continue;
            EditorGUILayout.LabelField("DNA: " + l, EditorStyles.miniLabel);
        }

        // Quem chega nele pelo caminho automático (sem linha na árvore: mesmo elemento).
        foreach (var o in Digivolucao.OrigensDe(_sel))
        {
            if (!mostrados.Add(CatalogoDigimon.Normalizar(o.name))) continue;
            EditorGUILayout.BeginHorizontal();
            BotaoDigimon(o.name);
            GUILayout.Label("automático (sem linha na árvore, mesmo elemento)", EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }
        if (mostrados.Count == 0 && !_dna.Any(l => l.Contains(_sel.name)))
            EditorGUILayout.LabelField(_sel.Stage == DigimonStage.Fresh ? "Nasce do ovo." : "Ninguém digivolve para ele.", EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();
    }

    private static List<string> Destinos(string valor) =>
        (valor ?? "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();

    // ---------- Requisito para chegar nele

    private void RequisitoParaChegar()
    {
        EditorGUILayout.LabelField("Requisitos para digivolver PARA " + _sel.name, EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical("box");

        if (_sel.Stage == DigimonStage.Fresh || _sel.Stage == DigimonStage.InTraining)
            EditorGUILayout.HelpBox(_sel.Stage == DigimonStage.Fresh ? "Fresh nasce do ovo." : "Fresh → In-Training segue sempre a linha principal (15 min, sem treino).", MessageType.None);

        // Foco (foco.txt)
        var focoArq = _foco.Valor(_sel.name);
        var calc = Digivolucao.FocoCalculado(_sel);
        var opcoes = new List<string> { $"Automático ({(calc.HasValue ? CuidadoDigimon.Sigla(calc.Value) : "-")})" };
        var stats = (StatusTreino[])Enum.GetValues(typeof(StatusTreino));
        opcoes.AddRange(stats.Select(CuidadoDigimon.Sigla));
        var atual = focoArq == null ? 0 : Array.FindIndex(stats, s => CuidadoDigimon.Sigla(s) == focoArq.ToUpperInvariant()) + 1;
        var novo = EditorGUILayout.Popup(new GUIContent("Status de treino (foco)",
            "O status que o Tamer treina para ir para este Digimon nos caminhos sem requisito do Time Stranger."), atual, opcoes.ToArray());
        if (novo != atual) _foco.Definir(_sel.name, novo == 0 ? null : opcoes[novo]);

        // Time Stranger (requisitos_ts.txt)
        EditorGUILayout.Space(4);
        var ts = _ts.Valor(_sel.name);
        if (ts == null)
        {
            EditorGUILayout.LabelField("Sem requisito do Time Stranger: usa a regra do estágio (o status do foco + amizade ou poucos erros).", EditorStyles.wordWrappedMiniLabel);
            if (GUILayout.Button("Criar requisito (Tamer Rank + status)", GUILayout.Width(260)))
                _ts.Definir(_sel.name, $"Rank {RankSugerido(_sel.Stage)}");
        }
        else
        {
            var (rank, lista) = LerTS(ts);
            var mudou = false;
            EditorGUILayout.BeginHorizontal();
            var r = EditorGUILayout.DelayedIntField(new GUIContent("Agent Rank", "Rank do Time Stranger (vira nível do Tamer)."), rank, GUILayout.Width(220));
            GUILayout.Label($"= Tamer Lv {Digivolucao.NivelDoRank(r)}+", EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Remover requisito", GUILayout.Width(130))) { _ts.Definir(_sel.name, null); EditorGUILayout.EndHorizontal(); EditorGUILayout.EndVertical(); return; }
            EditorGUILayout.EndHorizontal();
            if (r != rank) { rank = Mathf.Clamp(r, 0, 10); mudou = true; }

            for (var i = 0; i < lista.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                var si = Array.IndexOf(Siglas, lista[i].sigla);
                var ns = EditorGUILayout.Popup(Mathf.Max(0, si), Siglas, GUILayout.Width(60));
                var nv = EditorGUILayout.DelayedIntField(lista[i].valor, GUILayout.Width(80));
                GUILayout.Label("(escala do Time Stranger)", EditorStyles.miniLabel);
                var remover = GUILayout.Button("x", GUILayout.Width(22));
                EditorGUILayout.EndHorizontal();
                if (remover) { lista.RemoveAt(i); mudou = true; break; }
                if (ns != si || nv != lista[i].valor) { lista[i] = (Siglas[ns], Mathf.Max(0, nv)); mudou = true; }
            }
            if (GUILayout.Button("+ status", GUILayout.Width(80)))
            {
                var livre = Siglas.FirstOrDefault(s => lista.All(x => x.sigla != s)) ?? "HP";
                lista.Add((livre, 500));
                mudou = true;
            }
            if (mudou) _ts.Definir(_sel.name, EscreverTS(rank, lista));
        }

        // Armadura (armadura.txt)
        if (_sel.Stage == DigimonStage.Armor) Armadura();
        EditorGUILayout.EndVertical();
    }

    private static int RankSugerido(DigimonStage e)
    {
        switch (e)
        {
            case DigimonStage.Rookie: return 1;
            case DigimonStage.Champion: case DigimonStage.Armor: return 3;
            case DigimonStage.Ultimate: return 5;
            default: return 7;
        }
    }

    private static (int rank, List<(string sigla, int valor)> lista) LerTS(string valor)
    {
        var rank = 0;
        var lista = new List<(string, int)>();
        foreach (var item in valor.Split(';'))
        {
            var kv = item.Trim().Split(' ');
            if (kv.Length != 2 || !int.TryParse(kv[1], out var v)) continue;
            if (kv[0] == "Rank") rank = v; else lista.Add((kv[0].ToUpperInvariant(), v));
        }
        return (rank, lista);
    }

    private static string EscreverTS(int rank, List<(string sigla, int valor)> lista) =>
        string.Join("; ", new[] { $"Rank {rank}" }.Concat(lista.Select(x => $"{x.sigla} {x.valor}")));

    private void Armadura()
    {
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Armor Digivolution", EditorStyles.miniBoldLabel);
        var valor = _armadura.Valor(_sel.name);
        var partes = (valor ?? "").Split(new[] { "<-" }, 2, StringSplitOptions.None);
        var ovo = valor == null ? "" : partes[0].Trim();
        var bases = partes.Length > 1 ? Destinos(partes[1]) : new List<string>();

        var ovos = new List<string> { "(nenhum: só vem pela árvore)" };
        ovos.AddRange(Itens.Brasoes);
        var io = Mathf.Max(0, ovos.IndexOf(ovo));
        var ni = EditorGUILayout.Popup("Digi-Egg", io, ovos.ToArray());
        var mudou = ni != io;
        if (ni > 0) ovo = ovos[ni];

        if (valor != null || ni > 0)
        {
            EditorGUILayout.LabelField("Bases (quem usa o Digi-Egg para virar ele):", EditorStyles.miniLabel);
            for (var i = 0; i < bases.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                BotaoDigimon(bases[i]);
                if (GUILayout.Button("x", GUILayout.Width(22))) { bases.RemoveAt(i); mudou = true; EditorGUILayout.EndHorizontal(); break; }
                EditorGUILayout.EndHorizontal();
            }
            var add = EscolherDigimon("+ base", f => f.Stage == DigimonStage.Rookie && !bases.Any(b => CatalogoDigimon.Normalizar(b) == CatalogoDigimon.Normalizar(f.name)));
            if (add != null) { bases.Add(add.name); mudou = true; }
        }
        if (!mudou) return;
        _armadura.Definir(_sel.name, ni == 0 ? null : bases.Count > 0 ? $"{ovo} <- {string.Join(", ", bases)}" : ovo);
    }

    // ---------- Digivolve para

    private void DigivolvePara()
    {
        EditorGUILayout.LabelField("Digivolve para", EditorStyles.boldLabel);
        EditorGUILayout.BeginVertical("box");
        var valor = _arvore.Valor(_sel.name);
        var lista = Destinos(valor);
        var infos = Digivolucao.CaminhosDe(_sel);

        var proximo = ProximoEstagio(_sel);
        if (proximo == null)
        {
            EditorGUILayout.LabelField("Último estágio: não digivolve.", EditorStyles.miniLabel);
            EditorGUILayout.EndVertical();
            return;
        }

        var armaduraSemLinha = valor == null && (_sel.Stage == DigimonStage.Armor || _sel.Stage == DigimonStage.Mega);
        var ehFinal = valor != null ? lista.Count == 0 : Digivolucao.Final(_sel);
        var nf = EditorGUILayout.ToggleLeft(new GUIContent("Forma final (não digivolve)", "Escreve \"" + _sel.name + " ->\" na árvore."), ehFinal);
        if (nf != ehFinal)
        {
            _arvore.Definir(_sel.name, nf ? "" : null);
            EditorGUILayout.EndVertical();
            return;
        }
        if (armaduraSemLinha)
            EditorGUILayout.HelpBox("Armaduras e Megas são forma final enquanto não tiverem destino. Adicione um destino abaixo (Mega: um modo Mega+, como o Blast Mode) para ele digivolver.", MessageType.Info);
        else if (nf) { EditorGUILayout.EndVertical(); return; }
        else if (valor == null)
            EditorGUILayout.HelpBox("Sem linha na árvore: o jogo escolhe automático (até 3 do próximo estágio com o mesmo elemento). Adicione um destino para definir à mão.", MessageType.Info);

        var mudou = false;
        var principal = lista.FindIndex(n => CatalogoDigimon.Disponivel(n)); // a linha principal que vale (o primeiro disponível)
        // Forma de mau cuidado (do Champion em diante): um dos destinos da própria linha.
        var mauCuidadoVale = !proximo.Contains(DigimonStage.InTraining) && !proximo.Contains(DigimonStage.Rookie) && !proximo.Contains(DigimonStage.Fresh);
        var descuidoAtual = mauCuidadoVale ? Digivolucao.DescuidoDe(_sel) : null;
        var descuidoEscolhido = _descuido.Valor(_sel.name); // null = automático; "-" = nenhuma
        for (var i = 0; i < lista.Count; i++)
        {
            var f = CatalogoDigimon.Buscar(lista[i]);
            var info = infos.FirstOrDefault(x => f != null && x.Destino == f);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(i == principal ? "★" : (i + 1).ToString(), GUILayout.Width(18));
            if (mauCuidadoVale)
            {
                var ehDescuido = descuidoAtual != null && CatalogoDigimon.Normalizar(descuidoAtual) == CatalogoDigimon.Normalizar(lista[i]);
                var cor = GUI.backgroundColor;
                if (ehDescuido) GUI.backgroundColor = new Color(0.85f, 0.35f, 0.9f);
                var dica = ehDescuido
                    ? (descuidoEscolhido == null ? "Mau cuidado (escolhido automático). Clique para fixar este." : "Mau cuidado (escolhido por você). Clique para voltar ao automático.")
                    : "Clique para fazer este o destino de mau cuidado (muitos erros de cuidado ou nenhum caminho cumprido a tempo).";
                if (GUILayout.Button(new GUIContent(ehDescuido ? "☠" : "·", dica), GUILayout.Width(24)))
                {
                    if (ehDescuido && descuidoEscolhido != null) _descuido.Definir(_sel.name, null); // volta ao automático
                    else _descuido.Definir(_sel.name, lista[i]);
                    GUI.backgroundColor = cor;
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.EndVertical();
                    return;
                }
                GUI.backgroundColor = cor;
            }
            BotaoDigimon(lista[i]);
            GUILayout.Label(info.Destino != null ? info.Requisito : "✖ " + PorQueNao(f), info.Destino != null ? EditorStyles.wordWrappedMiniLabel : ErroMini(), GUILayout.MinWidth(200));
            GUI.enabled = i > 0;
            if (GUILayout.Button("▲", GUILayout.Width(22))) { (lista[i - 1], lista[i]) = (lista[i], lista[i - 1]); mudou = true; }
            GUI.enabled = i < lista.Count - 1;
            if (GUILayout.Button("▼", GUILayout.Width(22))) { (lista[i + 1], lista[i]) = (lista[i], lista[i + 1]); mudou = true; }
            GUI.enabled = true;
            if (GUILayout.Button("x", GUILayout.Width(22))) { lista.RemoveAt(i); mudou = true; }
            EditorGUILayout.EndHorizontal();
            if (mudou) break;
        }
        if (lista.Count > 0) EditorGUILayout.LabelField("★ = linha principal (o primeiro disponível da lista). As outras pedem especialização. Use ▲▼ para mudar a ordem.", EditorStyles.miniLabel);
        if (mauCuidadoVale && lista.Count > 0)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(descuidoAtual != null
                    ? $"☠ = mau cuidado: {descuidoAtual}{(descuidoEscolhido == null ? " (automático)" : "")}. Sai com {5}+ erros de cuidado ou sem caminho cumprido a tempo."
                    : "Sem forma de mau cuidado: o Digimon maltratado segue a linha principal.", EditorStyles.wordWrappedMiniLabel);
            var nenhuma = descuidoEscolhido == "-";
            var nn = GUILayout.Toggle(nenhuma, new GUIContent("Nenhuma", "Este Digimon não tem forma de mau cuidado (maltratado segue a linha principal)."), GUILayout.Width(80));
            if (nn != nenhuma) _descuido.Definir(_sel.name, nn ? "-" : null);
            EditorGUILayout.EndHorizontal();
        }

        var novo = EscolherDigimon("+ destino", f =>
            proximo.Contains(f.Stage) && !lista.Any(d => CatalogoDigimon.Normalizar(d) == CatalogoDigimon.Normalizar(f.name)) && f != _sel);
        if (novo != null)
        {
            // Sem linha: pode começar com os destinos automáticos de hoje, para não perder os caminhos ao adicionar um.
            var automaticos = infos.Where(x => !x.Ruim && x.Destino.Stage != DigimonStage.Armor && x.Destino != novo).Select(x => x.Destino.name).ToList();
            if (valor == null && !armaduraSemLinha && automaticos.Count > 0 &&
                Confirmar($"Esse Digimon ainda usa o caminho automático ({string.Join(", ", automaticos)}). Manter esses destinos na lista?"))
                lista.AddRange(automaticos);
            lista.Add(novo.name);
            mudou = true;
        }
        if (mudou) _arvore.Definir(_sel.name, string.Join(", ", lista));

        // Caminhos que o jogo dá e não estão na lista (armaduras, automáticos).
        var extras = infos.Where(x => !lista.Any(d => CatalogoDigimon.Normalizar(d) == CatalogoDigimon.Normalizar(x.Destino.name))).ToList();
        if (extras.Count > 0)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField(valor == null ? "Caminhos automáticos de hoje:" : "Outros caminhos (armadura / descuido):", EditorStyles.miniBoldLabel);
            foreach (var x in extras)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label("", GUILayout.Width(18));
                BotaoDigimon(x.Destino.name);
                GUILayout.Label(x.Requisito, EditorStyles.wordWrappedMiniLabel, GUILayout.MinWidth(200));
                EditorGUILayout.EndHorizontal();
            }
        }

        var dnas = _dna.Where(l => l.Split('=')[0].Split('+').Any(p => CatalogoDigimon.Normalizar(p) == CatalogoDigimon.Normalizar(_sel.name))).ToList();
        foreach (var l in dnas) EditorGUILayout.LabelField("DNA: " + l, EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();
    }

    private static GUIStyle _erroMini;
    private static GUIStyle ErroMini() => _erroMini ??= new GUIStyle(EditorStyles.wordWrappedMiniLabel) { normal = { textColor = new Color(0.9f, 0.35f, 0.3f) } };

    /// <summary>Por que um destino da árvore não vale no jogo.</summary>
    private string PorQueNao(DigimonBase f)
    {
        if (f == null) return "não existe ficha com esse nome (ignorado até ser importado)";
        if (f.Prefab == null) return "sem modelo";
        if (!Disponivel(f)) return "indisponível";
        if (Dna.SoPorDna(f.name)) return "só sai por DNA";
        var p = ProximoEstagio(_sel);
        if (p != null && !p.Contains(f.Stage)) return $"estágio errado ({NomeEstagio(f.Stage)}; o próximo é {string.Join("/", p.Select(NomeEstagio))})";
        if (f.Stage == DigimonStage.Armor && _sel.Stage != DigimonStage.Armor && Digivolucao.OvoDaArmadura(f.name) == "?") return "armadura sem Digi-Egg definido";
        return "não entra (veja as regras)";
    }

    private static DigimonStage[] ProximoEstagio(DigimonBase f)
    {
        switch (f.Stage)
        {
            case DigimonStage.Fresh: return new[] { DigimonStage.InTraining };
            case DigimonStage.InTraining: return new[] { DigimonStage.Rookie };
            case DigimonStage.Rookie: return new[] { DigimonStage.Champion, DigimonStage.Armor };
            case DigimonStage.Champion: return new[] { DigimonStage.Ultimate };
            case DigimonStage.Armor: return new[] { DigimonStage.Ultimate, DigimonStage.Champion, DigimonStage.Armor };
            case DigimonStage.Ultimate: return new[] { DigimonStage.Mega };
            case DigimonStage.Mega: return new[] { DigimonStage.Mega }; // Mega+ (modos do Time Stranger)
            default: return null;
        }
    }

    /// <summary>Campo de busca + lista de sugestões; devolve o escolhido no clique.</summary>
    private DigimonBase EscolherDigimon(string rotulo, Func<DigimonBase, bool> filtro)
    {
        DigimonBase escolhido = null;
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label(rotulo, GUILayout.Width(70));
        _buscaNovo.TryGetValue(rotulo, out var busca);
        busca = EditorGUILayout.TextField(busca ?? "", GUILayout.Width(180));
        _buscaNovo[rotulo] = busca;
        GUILayout.Label("digite para buscar", EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();
        if (busca.Trim().Length == 0) return null;
        var achados = _fichas.Where(f => filtro(f) && f.name.IndexOf(busca.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).Take(12).ToList();
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(74);
        EditorGUILayout.BeginVertical();
        if (achados.Count == 0) EditorGUILayout.LabelField("Nenhum Digimon do estágio certo com esse nome.", EditorStyles.miniLabel);
        foreach (var f in achados)
            if (GUILayout.Button($"{f.name}  ({NomeEstagio(f.Stage)}{(Disponivel(f) ? "" : ", indisponível")})", EditorStyles.miniButton, GUILayout.Width(260)))
            {
                escolhido = f;
                _buscaNovo[rotulo] = "";
                GUI.FocusControl(null);
            }
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndHorizontal();
        return escolhido;
    }

    // ------------------------------------------------------------ Regras por estágio

    private void Regras()
    {
        _rolRegras = EditorGUILayout.BeginScrollView(_rolRegras);
        EditorGUILayout.HelpBox(
            "Tempo no estágio: quanto o Digimon fica NESTE estágio antes de digivolver.\n" +
            "Treino / Amizade / Erros: o que pede para digivolver PARA este estágio nos caminhos sem requisito do Time Stranger " +
            "(Treino = % do caminho do status do foco; a linha principal pede o treino + amizade OU poucos erros; as alternativas pedem mais treino, amizade E poucos erros).\n" +
            "Com requisito do Time Stranger, vale o Rank + status dele, e Erros+2 é o máximo de erros de cuidado.",
            MessageType.Info);

        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Estágio", EditorStyles.boldLabel, GUILayout.Width(100));
        GUILayout.Label("Tempo (horas)", EditorStyles.boldLabel, GUILayout.Width(110));
        GUILayout.Label("Treino %", EditorStyles.boldLabel, GUILayout.Width(80));
        GUILayout.Label("Amizade", EditorStyles.boldLabel, GUILayout.Width(80));
        GUILayout.Label("Erros máx.", EditorStyles.boldLabel, GUILayout.Width(80));
        EditorGUILayout.EndHorizontal();

        var regras = Digivolucao.EstagiosDasRegras.Select(Digivolucao.RegraDe).ToArray();
        var mudou = false;
        for (var i = 0; i < regras.Length; i++)
        {
            var e = Digivolucao.EstagiosDasRegras[i];
            var r = regras[i];
            var padrao = Digivolucao.RegraPadrao(e);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(NomeEstagio(e), GUILayout.Width(100));
            var h = EditorGUILayout.DelayedFloatField(r.Horas, GUILayout.Width(60));
            GUILayout.Label(Duracao(h), EditorStyles.miniLabel, GUILayout.Width(46));
            var t = EditorGUILayout.DelayedIntField(r.Treino, GUILayout.Width(76));
            var a = EditorGUILayout.DelayedIntField(r.Amizade, GUILayout.Width(76));
            var er = EditorGUILayout.DelayedIntField(r.Erros, GUILayout.Width(76));
            GUI.enabled = r.Horas != padrao.Horas || r.Treino != padrao.Treino || r.Amizade != padrao.Amizade || r.Erros != padrao.Erros;
            var volta = GUILayout.Button("Padrão", GUILayout.Width(60));
            GUI.enabled = true;
            EditorGUILayout.EndHorizontal();
            var nova = volta ? padrao : new Digivolucao.Regra
            {
                Horas = Mathf.Max(0f, h), Treino = Mathf.Clamp(t, 0, 100), Amizade = Mathf.Clamp(a, 0, 100), Erros = Mathf.Max(0, er)
            };
            if (nova.Horas != r.Horas || nova.Treino != r.Treino || nova.Amizade != r.Amizade || nova.Erros != r.Erros) { regras[i] = nova; mudou = true; }
        }
        if (mudou) GravarRegras(regras);
        EditorGUILayout.EndScrollView();
    }

    private static string Duracao(float h) => h <= 0f ? "final" : h >= 24f ? $"{h / 24f:0.#} d" : h >= 1f ? $"{h:0.#} h" : $"{h * 60f:0} min";

    private static void GravarRegras(Digivolucao.Regra[] regras)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var linhas = new List<string>
        {
            "# Regras de digivolução por estágio. Editado em Tools/Digimon Nexus/Árvore de Digivolução (pode editar à mão).",
            "# Estagio = Horas h; Treino t; Amizade a; Erros e",
            "#   Horas: tempo que fica NESTE estágio antes de digivolver (0 = não digivolve).",
            "#   Treino (% do caminho do status), Amizade e Erros (máximo de erros de cuidado): o que pede para digivolver PARA este estágio.",
        };
        for (var i = 0; i < regras.Length; i++)
        {
            var r = regras[i];
            linhas.Add($"{Digivolucao.EstagiosDasRegras[i]} = Horas {r.Horas.ToString("0.###", inv)}; Treino {r.Treino}; Amizade {r.Amizade}; Erros {r.Erros}");
        }
        Gravar(Pasta + "regras.txt", linhas);
    }
}
