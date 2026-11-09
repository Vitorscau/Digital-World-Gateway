using System.Collections.Generic;
using System.IO;
using System.Linq;
using Niantic.Lightship.Maps;
using Niantic.Lightship.Maps.Vector;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Janela para ajustar o tema do mapa: cores (chão, parques, água, ruas, prédios, céu), larguras das ruas,
/// prédios e névoa, com paletas prontas. Com o jogo rodando na Map_Scene, tudo aparece na hora no mapa.
/// Menu: Tools/Digimon Nexus/Editor de Tema do Mapa.
/// </summary>
public class EditorTemaMapa : EditorWindow
{
    private const string PastaTemas = "Assets/MapaLivre/Resources/MapaLivre";
    private const string CenaMapa = "Assets/Scenes/Map_Scene.unity";

    private MapaLivreTheme _tema;
    private SerializedObject _so;
    private Vector2 _rolagem;
    private bool _abreAreas = true, _abreCircuito = true, _abreRuas = true, _abrePredios = true, _abreCeu = true, _abreOutros;
    private double _reconstruirEm = -1, _gerarCircuitoEm = -1;

    [MenuItem("Tools/Digimon Nexus/Editor de Tema do Mapa")]
    public static void Abrir()
    {
        var w = GetWindow<EditorTemaMapa>("Tema do Mapa");
        w.minSize = new Vector2(340, 420);
        if (w._tema == null) w.Selecionar(TemaDaCena() ?? Temas().FirstOrDefault());
    }

    // ------------------------------------------------------------ Paletas prontas
    // Ordem: chão, parque, mata, areia, água, especial, rua principal, rua, trilha, borda da rua, topo do prédio,
    // parede do prédio, céu alto, céu meio, horizonte.

    private static readonly (string nome, string[] cores)[] Paletas =
    {
        ("Dia claro", new[] { "E8F0DC", "A8DC8C", "7CC47A", "F2E2A8", "7CC8F0", "DCD0F0", "FFF4B8", "FFFFFF", "F4EAD0", "8FA0A8", "D8D4EC", "B8B2D4", "2A6BB8", "74B8EA", "CFE8F4" }),
        ("Pôr do sol", new[] { "F2D8C4", "C8C890", "9AA874", "F4D4A0", "6C8CC8", "E8C0C8", "FFD890", "FCE8D8", "EED0B0", "8C6070", "E0B0B8", "B88898", "3A2C6C", "D86C78", "FFC490" }),
        ("Noite digital", new[] { "1C2438", "1E4A44", "163A36", "3A3A48", "102A5C", "2C2450", "3CE0FF", "2A6C9C", "2A4058", "0A0F1C", "3A3C70", "24264C", "050818", "14205A", "2C3C80" }),
        ("Pastel", new[] { "FFF6FA", "CFF2D8", "B6E6C8", "FFF0C8", "C8E4FF", "EAD8FF", "FFD8E8", "FFFFFF", "FFE8D0", "C8B8D8", "E6DCFF", "CEC2EE", "9CC8F0", "C8E2FA", "F4F8FF" }),
        ("Mundo Digital", new[] { "0F2A2A", "125C4A", "0C4438", "2E4A3A", "0A3C6C", "2A1E4C", "7CFFB0", "2FB88A", "1E6E5A", "041612", "1E5C6C", "123C48", "02101A", "0C3A4A", "3A8C8C" }),
    };

    private static readonly string[] CamposPaleta =
    {
        "CorChao", "CorParque", "CorMata", "CorAreia", "CorAgua", "CorEspecial", "CorRuaPrincipal", "CorRua", "CorTrilha",
        "CorBordaRua", "CorPredioTopo", "CorPredioParede", "CeuAlto", "CeuMeio", "CeuHorizonte"
    };

    // ------------------------------------------------------------ Janela

    private void OnEnable() => EditorApplication.update += Atualizar;
    private void OnDisable() => EditorApplication.update -= Atualizar;

    private void Selecionar(MapaLivreTheme tema)
    {
        _tema = tema;
        if (tema != null && !tema.CircuitoLido) LerCircuito(tema);
        _so = tema != null ? new SerializedObject(tema) : null;
    }

    /// <summary>
    /// Primeira vez com este tema: se o chão já usa a imagem de circuito, liga o padrão com as cores com que ela foi
    /// feita (as do tema Original: verde #78F898 e trilhas 2% mais escuras).
    /// </summary>
    private static void LerCircuito(MapaLivreTheme tema)
    {
        var tex = TexturaDoChao(tema);
        tema.Circuito = tex != null && tex.name.StartsWith("Circuito");
        if (tema.Circuito)
        {
            tema.CircuitoFundo = Hex("78F898");
            tema.CircuitoLinha = Color.Lerp(Hex("78F898"), Color.black, 0.02f);
            tema.CircuitoEspessura = 2f;
        }
        tema.CircuitoLido = true;
        EditorUtility.SetDirty(tema);
    }

    private static Texture TexturaDoChao(MapaLivreTheme tema) =>
        tema.Ground != null && tema.Ground.HasProperty("_BaseMap") ? tema.Ground.GetTexture("_BaseMap") : null;

    private void OnGUI()
    {
        Cabecalho();
        if (_tema == null)
        {
            EditorGUILayout.HelpBox("Escolha um tema acima.", MessageType.Info);
            return;
        }
        if (_so == null || _so.targetObject != _tema) Selecionar(_tema);
        _so.Update();

        _rolagem = EditorGUILayout.BeginScrollView(_rolagem);
        PaletasProntas();

        var mudouGeometria = false;
        var mudouCeu = false;
        var mudouCores = false;

        _abreAreas = EditorGUILayout.BeginFoldoutHeaderGroup(_abreAreas, "Áreas");
        if (_abreAreas)
        {
            EditorGUI.BeginChangeCheck();
            Cor("CorChao", "Chão");
            Cor("CorParque", "Parque / grama");
            Cor("CorMata", "Mata");
            Cor("CorAreia", "Areia");
            Cor("CorAgua", "Água");
            Cor("CorEspecial", "Áreas especiais");
            mudouCores |= EditorGUI.EndChangeCheck();
        }
        EditorGUILayout.EndFoldoutHeaderGroup();

        _abreCircuito = EditorGUILayout.BeginFoldoutHeaderGroup(_abreCircuito, "Padrão de circuito (chão)");
        if (_abreCircuito)
        {
            EditorGUI.BeginChangeCheck();
            var ligado = _so.FindProperty("Circuito");
            EditorGUILayout.PropertyField(ligado, new GUIContent("Chão com circuito"));
            if (ligado.boolValue)
            {
                Cor("CircuitoFundo", "Cor do fundo");
                var linha = _so.FindProperty("CircuitoLinha");
                linha.colorValue = EditorGUILayout.ColorField(new GUIContent("Cor das trilhas", "A transparência (A) é a força das trilhas."), linha.colorValue, true, true, false);
                Faixa("CircuitoEspessura", "Espessura das trilhas", 0.5f, 4f);
            }
            if (EditorGUI.EndChangeCheck()) _gerarCircuitoEm = EditorApplication.timeSinceStartup + 0.4;
            if (ligado.boolValue)
            {
                EditorGUI.BeginChangeCheck();
                Faixa("TextureRepeatMeters", "Tamanho do padrão (m)", 10f, 400f);
                mudouGeometria |= EditorGUI.EndChangeCheck();
                EditorGUILayout.HelpBox("A cor \"Chão\" (em Áreas) tinge o circuito: deixe branca para ver as cores daqui.", MessageType.None);
            }
        }
        EditorGUILayout.EndFoldoutHeaderGroup();

        _abreRuas =EditorGUILayout.BeginFoldoutHeaderGroup(_abreRuas, "Ruas");
        if (_abreRuas)
        {
            EditorGUI.BeginChangeCheck();
            Cor("CorRuaPrincipal", "Rua principal");
            Cor("CorRua", "Rua");
            Cor("CorTrilha", "Trilha");
            Cor("CorBordaRua", "Borda das ruas");
            mudouCores |= EditorGUI.EndChangeCheck();
            EditorGUI.BeginChangeCheck();
            Faixa("MajorRoadWidth", "Largura rua principal", 2f, 30f);
            Faixa("MinorRoadWidth", "Largura rua", 1f, 20f);
            Faixa("PathWidth", "Largura trilha", 0.5f, 10f);
            Faixa("WaterwayWidth", "Largura rio/canal", 1f, 15f);
            Faixa("RoadOutlineWidth", "Espessura da borda", 0f, 5f);
            mudouGeometria |= EditorGUI.EndChangeCheck();
        }
        EditorGUILayout.EndFoldoutHeaderGroup();

        _abrePredios = EditorGUILayout.BeginFoldoutHeaderGroup(_abrePredios, "Prédios");
        if (_abrePredios)
        {
            EditorGUI.BeginChangeCheck();
            Cor("CorPredioTopo", "Topo");
            Cor("CorPredioParede", "Parede");
            mudouCores |= EditorGUI.EndChangeCheck();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_so.FindProperty("ShowBuildings"), new GUIContent("Mostrar prédios"));
            Faixa("BuildingHeightScale", "Altura (× real)", 0f, 1.5f);
            Faixa("BuildingMinHeight", "Altura mínima", 0f, 10f);
            Faixa("BuildingMaxHeight", "Altura máxima", 1f, 60f);
            mudouGeometria |= EditorGUI.EndChangeCheck();
        }
        EditorGUILayout.EndFoldoutHeaderGroup();

        _abreCeu = EditorGUILayout.BeginFoldoutHeaderGroup(_abreCeu, "Céu e névoa");
        if (_abreCeu)
        {
            EditorGUI.BeginChangeCheck();
            Cor("CeuAlto", "Céu no alto");
            Cor("CeuMeio", "Céu no meio");
            Cor("CeuHorizonte", "Horizonte (e névoa)");
            mudouCeu |= EditorGUI.EndChangeCheck();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(_so.FindProperty("UseFog"), new GUIContent("Névoa na borda do mapa"));
            Faixa("FogStart", "Névoa começa (m)", 50f, 1000f);
            Faixa("FogEnd", "Névoa termina (m)", 100f, 1500f);
            mudouGeometria |= EditorGUI.EndChangeCheck();
        }
        EditorGUILayout.EndFoldoutHeaderGroup();

        _abreOutros = EditorGUILayout.BeginFoldoutHeaderGroup(_abreOutros, "Outros");
        if (_abreOutros)
        {
            EditorGUI.BeginChangeCheck();
            Faixa("TextureRepeatMeters", "Textura repete a cada (m)", 1f, 400f);
            mudouGeometria |= EditorGUI.EndChangeCheck();
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Materiais usados", EditorStyles.miniBoldLabel);
            foreach (var n in new[] { "Ground", "Park", "Forest", "Sand", "Water", "Special", "MajorRoad", "MinorRoad", "Path", "RoadOutline", "BuildingTop", "BuildingWall" })
                EditorGUILayout.PropertyField(_so.FindProperty(n));
        }
        EditorGUILayout.EndFoldoutHeaderGroup();

        EditorGUILayout.EndScrollView();

        if (_so.ApplyModifiedProperties() || mudouCores || mudouCeu || mudouGeometria)
            DepoisDeMudar(mudouCeu, mudouGeometria);

        Rodape();
    }

    private void Cabecalho()
    {
        EditorGUILayout.Space(4);
        using (new EditorGUILayout.HorizontalScope())
        {
            var novo = (MapaLivreTheme)EditorGUILayout.ObjectField("Tema", _tema, typeof(MapaLivreTheme), false);
            if (novo != _tema) Selecionar(novo);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            foreach (var t in Temas())
            {
                var estilo = t == _tema ? EditorStyles.miniButtonMid : EditorStyles.miniButton;
                GUI.backgroundColor = t == _tema ? new Color(0.6f, 0.85f, 1f) : Color.white;
                if (GUILayout.Button(t.name.Replace("Tema", ""), estilo)) Selecionar(t);
            }
            GUI.backgroundColor = Color.white;
        }
        var daCena = TemaDaCena();
        EditorGUILayout.LabelField("Tema usado na Map_Scene: " + (daCena != null ? daCena.name : "(nenhum aberto/achado)"), EditorStyles.miniLabel);
        if (EditorApplication.isPlaying)
            EditorGUILayout.HelpBox("Jogo rodando: as mudanças aparecem no mapa na hora (e ficam salvas no tema).", MessageType.None);
        else
            EditorGUILayout.HelpBox("Dica: dê Play na Map_Scene para ver as mudanças no mapa na hora.", MessageType.None);
        EditorGUILayout.Space(2);
    }

    private void PaletasProntas()
    {
        EditorGUILayout.LabelField("Paletas prontas", EditorStyles.boldLabel);
        var porLinha = Mathf.Max(1, (int)((position.width - 20) / 110));
        for (var i = 0; i < Paletas.Length; i += porLinha)
        {
            using (new EditorGUILayout.HorizontalScope())
                for (var j = i; j < Mathf.Min(i + porLinha, Paletas.Length); j++)
                {
                    var p = Paletas[j];
                    var r = GUILayoutUtility.GetRect(100, 34, GUILayout.ExpandWidth(true));
                    if (GUI.Button(r, GUIContent.none)) AplicarPaleta(p.cores);
                    // Amostra: céu em cima, chão/parque/água/rua embaixo.
                    var faixa = new Rect(r.x + 4, r.y + 4, r.width - 8, 10);
                    DesenharAmostra(faixa, new[] { p.cores[12], p.cores[13], p.cores[14] });
                    DesenharAmostra(new Rect(faixa.x, faixa.yMax, faixa.width, 6), new[] { p.cores[0], p.cores[1], p.cores[4], p.cores[6], p.cores[10] });
                    GUI.Label(new Rect(r.x, r.y + 19, r.width, 14), p.nome, EditorStyles.centeredGreyMiniLabel);
                }
        }
        EditorGUILayout.Space(6);
    }

    private static void DesenharAmostra(Rect r, string[] hex)
    {
        var w = r.width / hex.Length;
        for (var i = 0; i < hex.Length; i++)
            EditorGUI.DrawRect(new Rect(r.x + i * w, r.y, w + 1, r.height), Hex(hex[i]));
    }

    private void Rodape()
    {
        EditorGUILayout.Space(4);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(new GUIContent("Duplicar tema", "Cria uma cópia do tema com materiais próprios (mexer nela não muda o original).")))
                Duplicar();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                if (GUILayout.Button(new GUIContent("Usar na Map_Scene", "Coloca este tema no mapa da Map_Scene e salva a cena.")))
                    UsarNaCena();
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(new GUIContent("Ler cores dos materiais", "Puxa de volta as cores que estão nos materiais (se alguém mexeu neles direto).")))
                LerDosMateriais();
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
                if (GUILayout.Button(new GUIContent("Ver no mapa agora", "Com o jogo rodando: mostra este tema no mapa (mesmo que a cena use outro).")))
                    MostrarNoJogo(true);
        }
        EditorGUILayout.Space(4);
    }

    // ------------------------------------------------------------ Campos

    private void Cor(string campo, string rotulo)
    {
        var p = _so.FindProperty(campo);
        p.colorValue = EditorGUILayout.ColorField(new GUIContent(rotulo), p.colorValue, true, false, false);
    }

    private void Faixa(string campo, string rotulo, float min, float max)
    {
        var p = _so.FindProperty(campo);
        // A faixa sempre cabe o valor atual (senão o slider cortaria um valor maior que já estava no tema).
        var v = EditorGUILayout.Slider(rotulo, p.floatValue, Mathf.Min(min, p.floatValue), Mathf.Max(max, p.floatValue));
        if (!Mathf.Approximately(v, p.floatValue)) p.floatValue = v;
    }

    // ------------------------------------------------------------ Ações

    private void AplicarPaleta(string[] cores)
    {
        Undo.RecordObject(_tema, "Paleta do tema");
        _so.Update();
        for (var i = 0; i < CamposPaleta.Length; i++) _so.FindProperty(CamposPaleta[i]).colorValue = Hex(cores[i]);
        if (_tema.Circuito)
        {
            // Com circuito: o fundo vira a cor do chão da paleta, as trilhas puxam para a cor da rua principal,
            // e o chão fica branco (não tinge a imagem).
            var chao = Hex(cores[0]);
            _so.FindProperty("CircuitoFundo").colorValue = chao;
            var linha = Color.Lerp(chao, Hex(cores[6]), 0.35f);
            linha.a = 1f;
            _so.FindProperty("CircuitoLinha").colorValue = linha;
            _so.FindProperty("CorChao").colorValue = Color.white;
            _gerarCircuitoEm = EditorApplication.timeSinceStartup + 0.05;
        }
        _so.ApplyModifiedProperties();
        DepoisDeMudar(true, false);
    }

    private void DepoisDeMudar(bool ceu, bool geometria)
    {
        _tema.SkyColor = _tema.CeuHorizonte; // fundo da câmera e névoa sem a cúpula do céu
        _tema.AplicarCores();
        EditorUtility.SetDirty(_tema);
        if (!EditorApplication.isPlaying) return;
        if (!EsteTemaNoJogo()) return;
        if (ceu)
        {
            var ambiente = Object.FindFirstObjectByType<AmbienteMapa>();
            if (ambiente != null) ambiente.AplicarTema(_tema);
        }
        // Refazer a geometria custa um pouco: espera o slider parar.
        if (geometria || ceu) _reconstruirEm = EditorApplication.timeSinceStartup + 0.35;
    }

    private void Atualizar()
    {
        if (!EditorApplication.isPlaying) _temaNoJogo = null;
        if (_gerarCircuitoEm >= 0 && EditorApplication.timeSinceStartup >= _gerarCircuitoEm)
        {
            _gerarCircuitoEm = -1;
            GerarCircuito();
        }
        if (_reconstruirEm < 0 || EditorApplication.timeSinceStartup < _reconstruirEm) return;
        _reconstruirEm = -1;
        if (EditorApplication.isPlaying) MostrarNoJogo(false);
    }

    /// <summary>O tema que está desenhando o mapa no jogo agora.</summary>
    private MapaLivreTheme _temaNoJogo;

    private bool EsteTemaNoJogo()
    {
        if (_temaNoJogo != null) return _temaNoJogo == _tema;
        var mgr = Object.FindFirstObjectByType<LightshipMapManager>();
        return mgr != null && mgr.Theme == _tema;
    }

    private void MostrarNoJogo(bool ceuTambem)
    {
        if (_tema == null) return;
        var r = Object.FindFirstObjectByType<VectorMapRenderer>();
        if (r == null) { ShowNotification(new GUIContent("Mapa não encontrado (abra a Map_Scene e dê Play).")); return; }
        _temaNoJogo = _tema;
        r.Reconstruir(_tema);
        if (ceuTambem)
        {
            var ambiente = Object.FindFirstObjectByType<AmbienteMapa>();
            if (ambiente != null) ambiente.AplicarTema(_tema);
        }
    }

    /// <summary>Desenha de novo a imagem do circuito com as cores e a espessura do tema e põe no material do chão.</summary>
    private void GerarCircuito()
    {
        if (_tema == null || _tema.Ground == null) return;
        var chao = _tema.Ground;
        var atual = TexturaDoChao(_tema);
        var temCircuito = atual != null && atual.name.StartsWith("Circuito");
        if (!_tema.Circuito)
        {
            if (temCircuito)
            {
                // Desligou: chão liso na cor do fundo do circuito.
                chao.SetTexture("_BaseMap", null);
                if (_tema.CorChao == Color.white) { _tema.CorChao = _tema.CircuitoFundo; _tema.AplicarCores(); }
                EditorUtility.SetDirty(chao);
                EditorUtility.SetDirty(_tema);
            }
            Repaint();
            return;
        }
        // Imagem do tema: a que o chão já usa (se for de circuito e de nenhum outro tema) ou uma nova ao lado do material.
        var caminho = temCircuito ? AssetDatabase.GetAssetPath(atual) : null;
        var compartilhada = temCircuito && Temas().Any(t => t != _tema && TexturaDoChao(t) == atual);
        if (string.IsNullOrEmpty(caminho) || compartilhada)
            caminho = Path.GetDirectoryName(AssetDatabase.GetAssetPath(chao)).Replace('\\', '/') + "/Circuito_" + _tema.name + ".png";
        var tex = CircuitTexture.Create(caminho, _tema.CircuitoFundo, _tema.CircuitoLinha, _tema.CircuitoEspessura);
        chao.SetTexture("_BaseMap", tex);
        chao.SetTextureScale("_BaseMap", Vector2.one);
        if (!temCircuito)
        {
            // Ligou agora: chão branco para mostrar as cores do circuito e um tamanho de padrão bom para ele.
            _tema.CorChao = Color.white;
            if (_tema.TextureRepeatMeters < 30f) _tema.TextureRepeatMeters = 90f;
            _tema.AplicarCores();
            EditorUtility.SetDirty(_tema);
            if (EditorApplication.isPlaying && EsteTemaNoJogo()) MostrarNoJogo(false);
        }
        EditorUtility.SetDirty(chao);
        Selecionar(_tema);
        Repaint();
    }

    private void LerDosMateriais()
    {
        Undo.RecordObject(_tema, "Ler cores dos materiais");
        var so = new SerializedObject(_tema);
        so.FindProperty("_coresLidas").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo(); // o OnValidate do tema lê as cores dos materiais
        Selecionar(_tema);
        EditorUtility.SetDirty(_tema);
    }

    private void Duplicar()
    {
        var caminho = AssetDatabase.GetAssetPath(_tema);
        var pasta = Path.GetDirectoryName(caminho).Replace('\\', '/');
        var novoCaminho = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + _tema.name + "_Copia.asset");
        if (!AssetDatabase.CopyAsset(caminho, novoCaminho)) return;
        var novo = AssetDatabase.LoadAssetAtPath<MapaLivreTheme>(novoCaminho);
        var sufixo = Path.GetFileNameWithoutExtension(novoCaminho);

        // Materiais próprios: senão mexer na cópia mudaria a cor do tema original.
        var copias = new Dictionary<Material, Material>();
        Material Copiar(Material m)
        {
            if (m == null) return null;
            if (copias.TryGetValue(m, out var c)) return c;
            var mp = AssetDatabase.GetAssetPath(m);
            var dir = string.IsNullOrEmpty(mp) ? pasta : Path.GetDirectoryName(mp).Replace('\\', '/');
            var np = AssetDatabase.GenerateUniqueAssetPath(dir + "/" + m.name + "_" + sufixo + ".mat");
            if (mp.EndsWith(".mat") && AssetDatabase.CopyAsset(mp, np)) c = AssetDatabase.LoadAssetAtPath<Material>(np);
            else { c = new Material(m); AssetDatabase.CreateAsset(c, np); }
            return copias[m] = c;
        }
        novo.Ground = Copiar(novo.Ground); novo.Park = Copiar(novo.Park); novo.Forest = Copiar(novo.Forest);
        novo.Sand = Copiar(novo.Sand); novo.Water = Copiar(novo.Water); novo.Special = Copiar(novo.Special);
        novo.MajorRoad = Copiar(novo.MajorRoad); novo.MinorRoad = Copiar(novo.MinorRoad); novo.Path = Copiar(novo.Path);
        novo.RoadOutline = Copiar(novo.RoadOutline); novo.BuildingTop = Copiar(novo.BuildingTop); novo.BuildingWall = Copiar(novo.BuildingWall);
        EditorUtility.SetDirty(novo);
        AssetDatabase.SaveAssets();
        Selecionar(novo);
        EditorGUIUtility.PingObject(novo);
    }

    private void UsarNaCena()
    {
        var cena = EditorSceneManager.GetActiveScene();
        var jaAberta = cena.path == CenaMapa;
        if (!jaAberta)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            cena = EditorSceneManager.OpenScene(CenaMapa, OpenSceneMode.Additive);
        }
        var mgr = cena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<LightshipMapManager>(true)).FirstOrDefault();
        if (mgr != null)
        {
            var so = new SerializedObject(mgr);
            so.FindProperty("_theme").objectReferenceValue = _tema;
            so.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            ShowNotification(new GUIContent("Map_Scene agora usa " + _tema.name));
        }
        else ShowNotification(new GUIContent("Mapa não encontrado na Map_Scene"));
        if (!jaAberta) EditorSceneManager.CloseScene(cena, true);
    }

    // ------------------------------------------------------------ Utilidades

    private static IEnumerable<MapaLivreTheme> Temas() =>
        AssetDatabase.FindAssets("t:MapaLivreTheme").Select(g => AssetDatabase.LoadAssetAtPath<MapaLivreTheme>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(t => t != null).OrderBy(t => t.name);

    private static MapaLivreTheme TemaDaCena()
    {
        var mgr = Object.FindFirstObjectByType<LightshipMapManager>();
        if (mgr == null) return null;
        var so = new SerializedObject(mgr);
        return so.FindProperty("_theme").objectReferenceValue as MapaLivreTheme ?? (EditorApplication.isPlaying ? mgr.Theme : null);
    }

    private static Color Hex(string h) => ColorUtility.TryParseHtmlString("#" + h, out var c) ? c : Color.magenta;
}
