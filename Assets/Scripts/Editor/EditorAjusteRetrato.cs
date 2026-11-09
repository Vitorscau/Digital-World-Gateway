using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ajuste do retrato de cada Digimon: zoom, posição e giro da foto, com prévia.
/// "Corpo" = foto das telas (Storage, Profile, Scan, batalha); "Rosto" = foto ao vivo da HUD.
/// Salva em Assets/Resources/Digimons/ajuste_retrato.txt (vale no jogo e no build).
/// </summary>
public class EditorAjusteRetrato : EditorWindow
{
    private const string Caminho = "Assets/Resources/" + AjusteRetrato.Arquivo + ".txt";

    private List<DigimonBase> _fichas = new List<DigimonBase>();
    private string _busca = "";
    private Vector2 _rolagemLista;
    private DigimonBase _sel;
    private RenderTexture _previaCorpo, _previaRosto;
    private bool _mudou, _naoSalvo;
    private double _proximaPrevia;

    [MenuItem("Tools/Digimon Nexus/Ajuste de Retrato")]
    private static void Abrir() => GetWindow<EditorAjusteRetrato>("Ajuste de Retrato").minSize = new Vector2(760, 520);

    private void OnEnable()
    {
        AjusteRetrato.Carregar();
        _fichas = AssetDatabase.FindAssets("t:DigimonBase")
            .Select(g => AssetDatabase.LoadAssetAtPath<DigimonBase>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(f => f != null && f.Prefab != null)
            .GroupBy(f => AjusteRetrato.Chave(f)).Select(g => g.First())
            .OrderBy(f => f.name, System.StringComparer.OrdinalIgnoreCase).ToList();
        EditorApplication.update += Atualizar;
    }

    private void OnDisable()
    {
        EditorApplication.update -= Atualizar;
        if (_naoSalvo && EditorUtility.DisplayDialog("Ajuste de Retrato", "Salvar os ajustes antes de fechar?", "Salvar", "Descartar"))
            Salvar();
        else if (_naoSalvo) AjusteRetrato.Carregar();
        Liberar();
    }

    private void Liberar()
    {
        if (_previaCorpo != null) { _previaCorpo.Release(); DestroyImmediate(_previaCorpo); }
        if (_previaRosto != null) { _previaRosto.Release(); DestroyImmediate(_previaRosto); }
        _previaCorpo = _previaRosto = null;
    }

    // Refaz a prévia um pouco depois de mexer (arrastar o slider não tira foto a cada pixel).
    private void Atualizar()
    {
        if (!_mudou || EditorApplication.timeSinceStartup < _proximaPrevia) return;
        _mudou = false;
        TirarPrevia();
        Repaint();
    }

    private void TirarPrevia()
    {
        Liberar();
        if (_sel == null) return;
        RetratoDigimon.LimparCache(_sel, destruir: false); // as telas pegam a foto nova ao reabrir (as abertas ficam com a antiga)
        _previaCorpo = (RenderTexture)RetratoDigimon.Obter(_sel, 512);
        RetratoDigimon.LimparCache(_sel, destruir: false); // a prévia é nossa: tira do cache sem destruir (é destruída aqui)
        _previaRosto = RetratoVivo.Foto(_sel, 256);
    }

    private readonly HashSet<DigimonStage> _fechados = new HashSet<DigimonStage>();

    private static bool Ajustado(DigimonBase f) => !AjusteRetrato.Corpo(f).EhPadrao || !AjusteRetrato.Rosto(f).EhPadrao;

    private static int OrdemEstagio(DigimonStage e)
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
            default: return 7 + (int)e;
        }
    }

    private static string NomeEstagio(DigimonStage e) => e == DigimonStage.InTraining ? "In-Training" : e.ToString();

    private void OnGUI()
    {
        EditorGUILayout.BeginHorizontal();

        // ---- Lista de espécies
        EditorGUILayout.BeginVertical(GUILayout.Width(220));
        _busca = EditorGUILayout.TextField(_busca, EditorStyles.toolbarSearchField);
        _rolagemLista = EditorGUILayout.BeginScrollView(_rolagemLista);
        // Separada por estágio (Fresh → Mega), cada um recolhível.
        foreach (var grupo in _fichas.GroupBy(f => f.Stage).OrderBy(g => OrdemEstagio(g.Key)))
        {
            var itens = grupo.Where(f => _busca.Length == 0 || f.name.IndexOf(_busca, System.StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            if (itens.Count == 0) continue;
            var aberto = !_fechados.Contains(grupo.Key) || _busca.Length > 0;
            var ajustados = itens.Count(Ajustado);
            var novo = EditorGUILayout.Foldout(aberto, $"{NomeEstagio(grupo.Key)}  ({itens.Count}{(ajustados > 0 ? $", {ajustados} ●" : "")})", true, EditorStyles.foldoutHeader);
            if (_busca.Length == 0 && novo != aberto) { if (novo) _fechados.Remove(grupo.Key); else _fechados.Add(grupo.Key); }
            if (!novo) continue;
            foreach (var f in itens)
            {
                var estilo = new GUIStyle(f == _sel ? EditorStyles.boldLabel : EditorStyles.label) { padding = new RectOffset(14, 0, 1, 1) };
                if (GUILayout.Button((Ajustado(f) ? "● " : "   ") + f.name, estilo))
                {
                    _sel = f;
                    _mudou = true;
                    _proximaPrevia = 0;
                }
            }
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.LabelField("● = já ajustado", EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();

        // ---- Ajustes e prévias
        EditorGUILayout.BeginVertical();
        if (_sel == null)
        {
            EditorGUILayout.HelpBox("Escolha um Digimon na lista.", MessageType.Info);
        }
        else
        {
            EditorGUILayout.LabelField(_sel.name, EditorStyles.largeLabel);
            EditorGUILayout.BeginHorizontal();
            Secao("Corpo (Storage, Profile, Scan, batalha)", false, _previaCorpo, 260);
            Secao("Rosto (HUD do mapa)", true, _previaRosto, 200);
            EditorGUILayout.EndHorizontal();
        }

        GUILayout.FlexibleSpace();
        EditorGUILayout.BeginHorizontal();
        GUI.enabled = _naoSalvo;
        if (GUILayout.Button(_naoSalvo ? "Salvar ajustes *" : "Salvo", GUILayout.Height(28))) Salvar();
        if (GUILayout.Button("Descartar mudanças", GUILayout.Height(28), GUILayout.Width(160)))
        {
            AjusteRetrato.Carregar();
            _naoSalvo = false;
            _mudou = true;
        }
        GUI.enabled = true;
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.LabelField("Salva em " + Caminho, EditorStyles.miniLabel);
        EditorGUILayout.EndVertical();

        EditorGUILayout.EndHorizontal();
    }

    /// <summary>
    /// Slider + número sem limite: o slider cobre a faixa comum e cresce até o valor atual; no número dá para
    /// digitar qualquer valor (ou arrastar o nome do campo).
    /// </summary>
    private static float Campo(string nome, float valor, float min, float max)
    {
        EditorGUILayout.BeginHorizontal();
        var largura = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 70f;
        valor = EditorGUILayout.FloatField(nome, valor, GUILayout.Width(130f));
        EditorGUIUtility.labelWidth = largura;
        valor = GUILayout.HorizontalSlider(valor, Mathf.Min(min, valor), Mathf.Max(max, valor), GUILayout.MinWidth(60f));
        EditorGUILayout.EndHorizontal();
        return valor;
    }

    private void Secao(string titulo, bool rosto, Texture previa, float tamanho)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox, GUILayout.Width(tamanho + 10));
        EditorGUILayout.LabelField(titulo, EditorStyles.boldLabel);

        // Prévia num fundo azul como o das telas do jogo.
        var r = GUILayoutUtility.GetRect(tamanho, tamanho, GUILayout.Width(tamanho), GUILayout.Height(tamanho));
        EditorGUI.DrawRect(r, new Color(0f, 0.69f, 1f));
        if (previa != null) GUI.DrawTexture(r, previa, ScaleMode.ScaleToFit, true);
        // Guias do centro.
        EditorGUI.DrawRect(new Rect(r.center.x, r.y, 1, r.height), new Color(1, 1, 1, 0.25f));
        EditorGUI.DrawRect(new Rect(r.x, r.center.y, r.width, 1), new Color(1, 1, 1, 0.25f));

        var v = rosto ? AjusteRetrato.Rosto(_sel) : AjusteRetrato.Corpo(_sel);
        EditorGUI.BeginChangeCheck();
        v.Zoom = Mathf.Max(0.01f, Campo("Zoom", v.Zoom, 0.3f, 3f));
        v.X = Campo("Horizontal", v.X, -0.5f, 0.5f);
        v.Y = Campo("Vertical", v.Y, -0.5f, 0.5f);
        v.Giro = Campo("Giro", v.Giro, -180f, 180f);
        var mudou = EditorGUI.EndChangeCheck();
        if (GUILayout.Button("Voltar ao padrão")) { v = AjusteRetrato.Valores.Padrao; mudou = true; }
        if (mudou)
        {
            AjusteRetrato.Definir(_sel, rosto, v);
            _naoSalvo = true;
            _mudou = true;
            _proximaPrevia = EditorApplication.timeSinceStartup + 0.15;
        }
        EditorGUILayout.EndVertical();
    }

    private void Salvar()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Caminho));
        File.WriteAllText(Caminho, AjusteRetrato.Texto());
        AssetDatabase.ImportAsset(Caminho);
        _naoSalvo = false;
    }
}
