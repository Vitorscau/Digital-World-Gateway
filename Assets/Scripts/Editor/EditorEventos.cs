using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools/Digimon Nexus/Eventos: monta os eventos ao vivo (bônus de EXP/bits/crescimento, spawn de espécies ou
/// elementos, chefes de raid e missões com recompensas) e gera o JSON de cada um para colar no Firestore.
/// Os eventos ficam salvos em Assets/Eventos/eventos.json (só no projeto, não vai no jogo).
/// Publicar: Firebase Console → Firestore → coleção "eventos" → documento com o id do evento → campo "json" (string)
/// com o JSON copiado. Os jogadores recebem em até 10 minutos, sem build nova.
/// "Testar no editor": o Play do editor usa este arquivo em vez do Firestore.
/// </summary>
public class EditorEventos : EditorWindow
{
    private ListaEventos _lista = new ListaEventos();
    private int _sel = -1;
    private Vector2 _rolLista, _rolFicha;
    private string _buscaChefe = "", _buscaSpawn = "";

    private static readonly string[] Elementos = Enum.GetNames(typeof(DigimonAttribute));
    private static readonly string[] Tipos = Enum.GetNames(typeof(TipoMissao));

    [MenuItem("Tools/Digimon Nexus/Eventos")]
    private static void Abrir() => GetWindow<EditorEventos>("Eventos").minSize = new Vector2(900, 560);

    private void OnEnable() => Ler();

    private void Ler()
    {
        _lista = File.Exists(EventosJogo.CaminhoTeste)
            ? new ListaEventos { eventos = EventosJogo.Ler(File.ReadAllText(EventosJogo.CaminhoTeste)).ToArray() }
            : new ListaEventos();
        if (_sel >= _lista.eventos.Length) _sel = _lista.eventos.Length - 1;
    }

    private void Salvar()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(EventosJogo.CaminhoTeste));
        File.WriteAllText(EventosJogo.CaminhoTeste, JsonUtility.ToJson(_lista, true));
        AssetDatabase.ImportAsset(EventosJogo.CaminhoTeste);
    }

    private void OnGUI()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label("Eventos ao vivo (Firestore: coleção \"eventos\", campo \"json\")", EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();
        var teste = EditorPrefs.GetBool(EventosJogo.PrefTeste, false);
        var nt = GUILayout.Toggle(teste, new GUIContent("Testar no editor", "No Play do editor, usa este arquivo em vez do Firestore."), EditorStyles.toolbarButton, GUILayout.Width(110));
        if (nt != teste) EditorPrefs.SetBool(EventosJogo.PrefTeste, nt);
        if (GUILayout.Button("Reler", EditorStyles.toolbarButton, GUILayout.Width(50))) Ler();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        Lista();
        Ficha();
        EditorGUILayout.EndHorizontal();
    }

    // ------------------------------------------------------------ Lista

    private void Lista()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(260));
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+ Novo evento"))
        {
            var hoje = DateTime.Now.Date;
            var novo = new EventoConfig
            {
                id = "evento_" + hoje.ToString("yyyyMMdd"),
                titulo = "New Event",
                inicio = hoje.ToString("yyyy-MM-dd HH:mm"),
                fim = hoje.AddDays(7).ToString("yyyy-MM-dd HH:mm"),
            };
            _lista.eventos = _lista.eventos.Append(novo).ToArray();
            _sel = _lista.eventos.Length - 1;
            Salvar();
        }
        GUI.enabled = _sel >= 0;
        if (GUILayout.Button("Duplicar", GUILayout.Width(70)))
        {
            var copia = JsonUtility.FromJson<EventoConfig>(JsonUtility.ToJson(_lista.eventos[_sel]));
            copia.id += "_copia";
            _lista.eventos = _lista.eventos.Append(copia).ToArray();
            _sel = _lista.eventos.Length - 1;
            Salvar();
        }
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();

        _rolLista = EditorGUILayout.BeginScrollView(_rolLista, "box");
        var agora = DateTime.Now;
        for (var i = 0; i < _lista.eventos.Length; i++)
        {
            var e = _lista.eventos[i];
            var ini = EventoConfig.DataDe(e.inicio);
            var fim = EventoConfig.DataDe(e.fim);
            var estado = ini == null || fim == null ? "⚠ datas" : e.Ativo(agora) ? "● no ar" : agora < ini ? "○ futuro" : "✕ acabou";
            var estilo = new GUIStyle(i == _sel ? EditorStyles.boldLabel : EditorStyles.label) { wordWrap = true };
            if (GUILayout.Button($"{e.titulo}\n<size=9>{estado} · {e.id}</size>", new GUIStyle(estilo) { richText = true }))
            {
                _sel = i;
                GUI.FocusControl(null);
            }
        }
        if (_lista.eventos.Length == 0) EditorGUILayout.LabelField("Nenhum evento. Clique em \"+ Novo evento\".", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();
    }

    // ------------------------------------------------------------ Ficha do evento

    private void Ficha()
    {
        EditorGUILayout.BeginVertical();
        if (_sel < 0 || _sel >= _lista.eventos.Length)
        {
            EditorGUILayout.HelpBox("Escolha ou crie um evento.", MessageType.Info);
            EditorGUILayout.EndVertical();
            return;
        }
        var e = _lista.eventos[_sel];
        EditorGUI.BeginChangeCheck();
        _rolFicha = EditorGUILayout.BeginScrollView(_rolFicha);

        // ---- Básico
        EditorGUILayout.LabelField("Evento", EditorStyles.boldLabel);
        e.id = EditorGUILayout.TextField(new GUIContent("Id", "Também o nome do documento no Firestore (eventos/<id>). Sem espaços."), e.id).Trim().Replace(" ", "_");
        e.titulo = EditorGUILayout.TextField("Título (no jogo)", e.titulo);
        e.descricao = EditorGUILayout.TextField("Descrição (no jogo)", e.descricao);
        EditorGUILayout.BeginHorizontal();
        e.inicio = EditorGUILayout.TextField(new GUIContent("Início", "yyyy-MM-dd HH:mm, no horário do celular"), e.inicio);
        if (GUILayout.Button("agora", GUILayout.Width(50))) e.inicio = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        e.fim = EditorGUILayout.TextField(new GUIContent("Fim", "yyyy-MM-dd HH:mm (este momento já não conta)"), e.fim);
        if (GUILayout.Button("+1 dia", GUILayout.Width(50)) && EventoConfig.DataDe(e.fim) is DateTime f1) e.fim = f1.AddDays(1).ToString("yyyy-MM-dd HH:mm");
        if (GUILayout.Button("+7", GUILayout.Width(30)) && EventoConfig.DataDe(e.fim) is DateTime f7) e.fim = f7.AddDays(7).ToString("yyyy-MM-dd HH:mm");
        EditorGUILayout.EndHorizontal();
        if (EventoConfig.DataDe(e.inicio) == null || EventoConfig.DataDe(e.fim) == null)
            EditorGUILayout.HelpBox("Data inválida: use yyyy-MM-dd HH:mm (ex.: 2026-12-24 18:00).", MessageType.Error);
        else if (EventoConfig.DataDe(e.fim) <= EventoConfig.DataDe(e.inicio))
            EditorGUILayout.HelpBox("O fim tem que ser depois do início.", MessageType.Error);

        // ---- Bônus
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Bônus (1 = normal)", EditorStyles.boldLabel);
        e.xp = EditorGUILayout.Slider("EXP do Tamer", e.xp, 1f, 5f);
        e.bits = EditorGUILayout.Slider("Bits", e.bits, 1f, 5f);
        e.crescimento = EditorGUILayout.Slider(new GUIContent("Crescimento", "Status que o parceiro (e o Storage) ganham nas vitórias"), e.crescimento, 1f, 5f);

        // ---- Spawn
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Spawn em destaque (espécie ou elemento)", EditorStyles.boldLabel);
        var spawn = (e.spawn ?? new SpawnEvento[0]).ToList();
        for (var i = 0; i < spawn.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            var s = spawn[i];
            var ehElemento = Elementos.Contains(s.alvo);
            var f = ehElemento ? null : CatalogoDigimon.Buscar(s.alvo);
            var cor = GUI.color;
            if (!ehElemento && f == null) GUI.color = new Color(1f, 0.55f, 0.55f);
            s.alvo = EditorGUILayout.TextField(s.alvo, GUILayout.Width(180));
            GUI.color = cor;
            GUILayout.Label(ehElemento ? "elemento" : f != null ? f.Stage.ToString() : "não existe", EditorStyles.miniLabel, GUILayout.Width(70));
            s.mult = EditorGUILayout.Slider(s.mult, 1f, 20f);
            GUILayout.Label("x", GUILayout.Width(12));
            if (GUILayout.Button("x", GUILayout.Width(22))) { spawn.RemoveAt(i); i--; }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.BeginHorizontal();
        var elem = EditorGUILayout.Popup("+ elemento", 0, new[] { "(escolher)" }.Concat(Elementos).ToArray());
        if (elem > 0) spawn.Add(new SpawnEvento { alvo = Elementos[elem - 1], mult = 3f });
        EditorGUILayout.EndHorizontal();
        var especieSpawn = Buscador("+ espécie", ref _buscaSpawn);
        if (especieSpawn != null) spawn.Add(new SpawnEvento { alvo = especieSpawn.name, mult = 5f });
        e.spawn = spawn.ToArray();
        EditorGUILayout.LabelField("Só aumenta quem já aparece no mapa (Controle de Spawn). 5x = cinco vezes mais chance que o normal.", EditorStyles.wordWrappedMiniLabel);

        // ---- Raids
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Raids", EditorStyles.boldLabel);
        e.chanceRaid = EditorGUILayout.Slider(new GUIContent("Mais ninhos com raid", "Multiplica a chance de um ponto ter raid (normal ~25% dos pontos)"), e.chanceRaid, 1f, 3.5f);
        var chefes = (e.chefesRaid ?? new string[0]).ToList();
        for (var i = 0; i < chefes.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            var f = CatalogoDigimon.Buscar(chefes[i]);
            var cor = GUI.color;
            if (f == null) GUI.color = new Color(1f, 0.55f, 0.55f);
            GUILayout.Label(chefes[i] + (f != null ? $"  ({f.Stage})" : "  (não existe)"));
            GUI.color = cor;
            if (GUILayout.Button("x", GUILayout.Width(22))) { chefes.RemoveAt(i); i--; }
            EditorGUILayout.EndHorizontal();
        }
        var chefe = Buscador("+ chefe", ref _buscaChefe);
        if (chefe != null && !chefes.Contains(chefe.name)) chefes.Add(chefe.name);
        e.chefesRaid = chefes.ToArray();
        if (chefes.Count > 0)
            e.fracaoChefes = EditorGUILayout.Slider(new GUIContent("Raids com chefe do evento", "Quanto dos ninhos com raid usa um chefe do evento (o resto segue o sorteio normal)"), e.fracaoChefes, 0.1f, 1f);

        // ---- Missões
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Missões do evento (aba Special)", EditorStyles.boldLabel);
        var missoes = (e.missoes ?? new MissaoEvento[0]).ToList();
        for (var i = 0; i < missoes.Count; i++)
        {
            var m = missoes[i];
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.BeginHorizontal();
            m.titulo = EditorGUILayout.TextField(m.titulo);
            if (GUILayout.Button("x", GUILayout.Width(22))) { missoes.RemoveAt(i); i--; EditorGUILayout.EndHorizontal(); EditorGUILayout.EndVertical(); continue; }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.BeginHorizontal();
            m.id = EditorGUILayout.TextField(new GUIContent("id", "Não mude depois de publicar (o progresso dos jogadores é salvo por ele)."), m.id, GUILayout.Width(200));
            var ti = Mathf.Max(0, Array.IndexOf(Tipos, m.tipo));
            m.tipo = Tipos[EditorGUILayout.Popup(ti, Tipos, GUILayout.Width(170))];
            m.meta = EditorGUILayout.IntField(new GUIContent("meta", m.tipo == "AndarMetros" ? "metros" : "quantidade"), m.meta, GUILayout.Width(120));
            EditorGUILayout.EndHorizontal();
            switch (m.tipo)
            {
                case "CapturarEspecie":
                case "VencerEspecie":
                    m.especie = EditorGUILayout.TextField("Espécie", m.especie);
                    if (CatalogoDigimon.Buscar(m.especie) == null) EditorGUILayout.HelpBox("Espécie não encontrada.", MessageType.Warning);
                    break;
                case "VencerAtributo":
                    m.atributo = Elementos[EditorGUILayout.Popup("Elemento", Mathf.Max(0, Array.IndexOf(Elementos, m.atributo)), Elementos)];
                    break;
                case "VencerTipo":
                {
                    var tipos = Enum.GetNames(typeof(DigimonType));
                    m.tipoDigimon = tipos[EditorGUILayout.Popup("Atributo", Mathf.Max(0, Array.IndexOf(tipos, m.tipoDigimon)), tipos)];
                    break;
                }
                case "EncontrarNoHabitat":
                {
                    var habs = new[] { "Urbano", "Parque", "Agua" };
                    m.habitat = habs[EditorGUILayout.Popup("Habitat", Mathf.Max(0, Array.IndexOf(habs, m.habitat)), habs)];
                    break;
                }
                case "ObterItem":
                    m.item = EditorGUILayout.TextField("Item (id)", m.item);
                    break;
            }
            EditorGUILayout.BeginHorizontal();
            m.xp = EditorGUILayout.IntField("EXP", m.xp);
            m.bits = EditorGUILayout.IntField("Bits", m.bits);
            EditorGUILayout.EndHorizontal();
            var itens = (m.itens ?? new ItemEvento[0]).ToList();
            for (var k = 0; k < itens.Count; k++)
            {
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label("Item", GUILayout.Width(40));
                itens[k].id = EditorGUILayout.TextField(itens[k].id);
                itens[k].qtd = EditorGUILayout.IntField(itens[k].qtd, GUILayout.Width(40));
                if (GUILayout.Button("x", GUILayout.Width(22))) { itens.RemoveAt(k); k--; }
                EditorGUILayout.EndHorizontal();
            }
            if (GUILayout.Button("+ item de recompensa", GUILayout.Width(160))) itens.Add(new ItemEvento { id = "meat", qtd = 1 });
            m.itens = itens.ToArray();
            EditorGUILayout.EndVertical();
        }
        if (GUILayout.Button("+ missão", GUILayout.Width(100)))
            missoes.Add(new MissaoEvento { id = "m" + (missoes.Count + 1), titulo = "Delete 10 Digimon", tipo = "VencerBatalhas", meta = 10, xp = 300, bits = 100 });
        e.missoes = missoes.ToArray();

        EditorGUILayout.EndScrollView();
        if (EditorGUI.EndChangeCheck()) Salvar();

        // ---- Publicar
        EditorGUILayout.Space(4);
        EditorGUILayout.BeginVertical("box");
        EditorGUILayout.LabelField("Resumo: " + (string.IsNullOrEmpty(EventosJogo.ResumoBonus(e)) ? "(sem bônus)" : EventosJogo.ResumoBonus(e)), EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Copiar JSON deste evento", GUILayout.Height(26)))
        {
            EditorGUIUtility.systemCopyBuffer = JsonUtility.ToJson(e);
            ShowNotification(new GUIContent("JSON copiado!"));
        }
        if (GUILayout.Button("Excluir evento", GUILayout.Width(110), GUILayout.Height(26)) &&
            EditorUtility.DisplayDialog("Eventos", $"Excluir \"{e.titulo}\" daqui? (No Firestore, apague o documento eventos/{e.id} à mão.)", "Excluir", "Cancelar"))
        {
            _lista.eventos = _lista.eventos.Where((_, i) => i != _sel).ToArray();
            _sel = -1;
            Salvar();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.LabelField($"Para publicar: Firebase Console → Firestore → coleção \"eventos\" → documento \"{e.id}\" → campo \"json\" (tipo string) → cole o JSON. Chega nos jogadores em até 10 min. Para tirar do ar: apague o documento ou mude o fim.", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndVertical();
    }

    /// <summary>Campo de busca de espécie com até 6 sugestões; retorna a escolhida (uma vez) ou null.</summary>
    private static DigimonBase Buscador(string rotulo, ref string busca)
    {
        busca = EditorGUILayout.TextField(rotulo, busca);
        if (string.IsNullOrWhiteSpace(busca) || busca.Length < 2) return null;
        var b = busca;
        var achados = CatalogoDigimon.Todos.Where(f => f != null && f.name.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0)
            .Distinct().OrderBy(f => f.name.Length).Take(6).ToList();
        DigimonBase escolhido = null;
        EditorGUILayout.BeginHorizontal();
        foreach (var f in achados)
            if (GUILayout.Button(f.name, EditorStyles.miniButton)) escolhido = f;
        EditorGUILayout.EndHorizontal();
        if (escolhido != null) { busca = ""; GUI.FocusControl(null); }
        return escolhido;
    }
}
