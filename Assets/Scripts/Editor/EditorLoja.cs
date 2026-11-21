using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ferramenta da Loja: escolhe quais itens são vendidos, o preço em BIT e o nível do Tamer que libera cada um
/// (discos, chips, Skill Disks, curas fortes...). Salva em Assets/Resources/Digimons/loja.txt (vale no build).
/// Aba "Por nível": o que libera em cada nível do Tamer.
/// </summary>
public class EditorLoja : EditorWindow
{
    private const string Caminho = "Assets/Resources/" + Loja.Arquivo + ".txt";

    private static readonly string[] NomesCategoria = { "Todas", "Comida", "Cura", "Batalha (discos)", "Chip", "Cuidado", "Skill", "Missão" };
    private static readonly CategoriaItem?[] Categorias =
        { null, CategoriaItem.Comida, CategoriaItem.Cura, CategoriaItem.Batalha, CategoriaItem.Chip, CategoriaItem.Cuidado, CategoriaItem.Skill, CategoriaItem.Especial };

    /// <summary>Cópia de trabalho: id → item à venda (quem não está aqui não é vendido).</summary>
    private readonly Dictionary<string, ItemLoja> _venda = new Dictionary<string, ItemLoja>();
    private string _busca = "";
    private int _categoria;
    private bool _soAVenda;
    private int _nivelSimulado = 1;
    private int _nivelLote = 10;
    private int _aba;
    private bool _naoSalvo;
    private Vector2 _rolagem;

    [MenuItem("Tools/Digimon Nexus/Loja")]
    private static void Abrir() => GetWindow<EditorLoja>("Loja").minSize = new Vector2(760, 520);

    private void OnEnable() => Recarregar();

    private void OnDisable()
    {
        if (!_naoSalvo) return;
        if (EditorUtility.DisplayDialog("Loja", "Salvar as mudanças na loja antes de fechar?", "Salvar", "Descartar")) Salvar();
        else Loja.Carregar();
    }

    private void Recarregar()
    {
        Loja.Carregar();
        Copiar(Loja.Itens);
        _naoSalvo = false;
    }

    private void Copiar(IEnumerable<ItemLoja> itens)
    {
        _venda.Clear();
        foreach (var i in itens) _venda[i.Id] = new ItemLoja { Id = i.Id, Preco = i.Preco, Nivel = i.Nivel };
    }

    // ------------------------------------------------------------ Tela

    private void OnGUI()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            _aba = GUILayout.Toolbar(_aba, new[] { "Itens", "Por nível" }, EditorStyles.toolbarButton, GUILayout.Width(200));
            GUILayout.FlexibleSpace();
            GUILayout.Label($"{_venda.Count} à venda", EditorStyles.miniLabel);
            if (_naoSalvo) GUILayout.Label("● não salvo", EditorStyles.miniBoldLabel);
            if (GUILayout.Button("Padrão do código", EditorStyles.toolbarButton) &&
                EditorUtility.DisplayDialog("Loja", "Voltar a loja inteira para o padrão do código?", "Voltar", "Cancelar"))
            { Copiar(Loja.Padrao()); _naoSalvo = true; }
            using (new EditorGUI.DisabledScope(!_naoSalvo))
            {
                if (GUILayout.Button("Descartar", EditorStyles.toolbarButton)) Recarregar();
                if (GUILayout.Button("Salvar", EditorStyles.toolbarButton, GUILayout.Width(70))) Salvar();
            }
        }
        if (_aba == 0) AbaItens();
        else AbaNiveis();
    }

    private IEnumerable<DefinicaoItem> Visiveis()
    {
        var cat = Categorias[_categoria];
        var b = _busca.Trim().ToLowerInvariant();
        return Itens.Todos.Where(d =>
            (cat == null || d.Categoria == cat) &&
            (!_soAVenda || _venda.ContainsKey(d.Id)) &&
            (b.Length == 0 || d.Nome.ToLowerInvariant().Contains(b) || d.Id.Contains(b)));
    }

    private void AbaItens()
    {
        using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
        {
            _busca = EditorGUILayout.TextField(_busca, EditorStyles.toolbarSearchField, GUILayout.Width(200));
            _categoria = EditorGUILayout.Popup(_categoria, NomesCategoria, EditorStyles.toolbarPopup, GUILayout.Width(130));
            _soAVenda = GUILayout.Toggle(_soAVenda, "Só à venda", EditorStyles.toolbarButton, GUILayout.Width(80));
            GUILayout.FlexibleSpace();
            GUILayout.Label("Ver como Tamer Lv", EditorStyles.miniLabel);
            _nivelSimulado = EditorGUILayout.IntSlider(_nivelSimulado, 1, PerfilJogador.NivelMaximo, GUILayout.Width(170));
        }

        // Ações em lote nos itens visíveis (respeitam a busca e o filtro).
        using (new EditorGUILayout.HorizontalScope())
        {
            var visiveis = Visiveis().ToList();
            GUILayout.Label($"Nos {visiveis.Count} visíveis:", GUILayout.Width(110));
            if (GUILayout.Button("Pôr à venda", GUILayout.Width(90)))
            {
                foreach (var d in visiveis) if (!_venda.ContainsKey(d.Id)) _venda[d.Id] = Novo(d);
                _naoSalvo = true;
            }
            if (GUILayout.Button("Tirar da venda", GUILayout.Width(100)))
            {
                foreach (var d in visiveis) _venda.Remove(d.Id);
                _naoSalvo = true;
            }
            GUILayout.Space(12);
            GUILayout.Label("Nível", GUILayout.Width(34));
            _nivelLote = EditorGUILayout.IntField(_nivelLote, GUILayout.Width(40));
            if (GUILayout.Button("Aplicar nível", GUILayout.Width(95)))
            {
                foreach (var d in visiveis) if (_venda.TryGetValue(d.Id, out var i)) i.Nivel = Mathf.Clamp(_nivelLote, 1, PerfilJogador.NivelMaximo);
                _naoSalvo = true;
            }
            GUILayout.FlexibleSpace();
            var liberados = _venda.Values.Count(i => i.Nivel <= _nivelSimulado);
            GUILayout.Label($"Lv {_nivelSimulado}: {liberados} de {_venda.Count} liberados", EditorStyles.boldLabel);
        }

        // Cabeçalho.
        using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
        {
            GUILayout.Space(40);
            GUILayout.Label("Item", EditorStyles.miniBoldLabel, GUILayout.Width(220));
            GUILayout.Label("Categoria", EditorStyles.miniBoldLabel, GUILayout.Width(80));
            GUILayout.Label("À venda", EditorStyles.miniBoldLabel, GUILayout.Width(55));
            GUILayout.Label("Preço (BIT)", EditorStyles.miniBoldLabel, GUILayout.Width(80));
            GUILayout.Label("Libera no nível do Tamer", EditorStyles.miniBoldLabel);
        }

        _rolagem = EditorGUILayout.BeginScrollView(_rolagem);
        foreach (var d in Visiveis()) Linha(d);
        EditorGUILayout.EndScrollView();
    }

    private void Linha(DefinicaoItem d)
    {
        var aVenda = _venda.TryGetValue(d.Id, out var item);
        var liberado = aVenda && item.Nivel <= _nivelSimulado;
        var corAntes = GUI.backgroundColor;
        if (aVenda) GUI.backgroundColor = liberado ? new Color(0.75f, 1f, 0.75f) : new Color(1f, 0.9f, 0.65f);
        using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox, GUILayout.Height(36)))
        {
            GUI.backgroundColor = corAntes;
            Icone(d.Id, GUILayoutUtility.GetRect(32, 32, GUILayout.Width(32), GUILayout.Height(32)));
            GUILayout.Space(4);
            using (new EditorGUILayout.VerticalScope(GUILayout.Width(220)))
            {
                GUILayout.Label(d.Nome, EditorStyles.boldLabel);
                GUILayout.Label(d.Id, EditorStyles.miniLabel);
            }
            GUILayout.Label(d.Categoria.ToString(), GUILayout.Width(80));

            var novoAVenda = EditorGUILayout.Toggle(aVenda, GUILayout.Width(55));
            if (novoAVenda != aVenda)
            {
                if (novoAVenda) _venda[d.Id] = item = Novo(d);
                else _venda.Remove(d.Id);
                aVenda = novoAVenda;
                _naoSalvo = true;
            }
            using (new EditorGUI.DisabledScope(!aVenda))
            {
                EditorGUI.BeginChangeCheck();
                var preco = EditorGUILayout.IntField(aVenda ? item.Preco : 0, GUILayout.Width(80));
                var nivel = EditorGUILayout.IntSlider(aVenda ? item.Nivel : 1, 1, PerfilJogador.NivelMaximo);
                if (EditorGUI.EndChangeCheck() && aVenda)
                {
                    item.Preco = Mathf.Max(0, preco);
                    item.Nivel = nivel;
                    _naoSalvo = true;
                }
                GUILayout.Label(!aVenda ? "" : liberado ? "✔" : "🔒", GUILayout.Width(20));
            }
        }
    }

    /// <summary>Item novo na venda: preço e nível sugeridos (Skill Disk pelo estágio; os outros pela raridade).</summary>
    private static ItemLoja Novo(DefinicaoItem d)
    {
        var padrao = Loja.Padrao().Find(i => i.Id == d.Id);
        if (padrao != null) return padrao;
        // Mais raro nos prêmios = mais caro e liberado mais tarde.
        var raridade = Mathf.Clamp(d.Peso, 0.3f, 30f);
        var preco = Mathf.RoundToInt(Mathf.Clamp(600f / raridade, 20f, 2000f) / 5f) * 5;
        return new ItemLoja { Id = d.Id, Preco = preco, Nivel = Mathf.Max(1, d.NivelMin) };
    }

    private static void Icone(string id, Rect r)
    {
        var s = Itens.Icone(id);
        if (s == null || s.texture == null) { EditorGUI.DrawRect(r, new Color(0, 0, 0, 0.15f)); return; }
        var t = s.texture;
        var uv = new Rect(s.textureRect.x / t.width, s.textureRect.y / t.height, s.textureRect.width / t.width, s.textureRect.height / t.height);
        GUI.DrawTextureWithTexCoords(r, t, uv);
    }

    private Vector2 _rolagemNiveis;

    private void AbaNiveis()
    {
        EditorGUILayout.HelpBox("O que a loja libera em cada nível do Tamer.", MessageType.None);
        _rolagemNiveis = EditorGUILayout.BeginScrollView(_rolagemNiveis);
        foreach (var grupo in _venda.Values.GroupBy(i => i.Nivel).OrderBy(g => g.Key))
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label($"Tamer Lv {grupo.Key}  ·  {grupo.Count()} item(ns)", EditorStyles.boldLabel);
                foreach (var i in grupo.OrderBy(x => Itens.Buscar(x.Id)?.Categoria).ThenBy(x => x.Preco))
                {
                    var d = Itens.Buscar(i.Id);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        Icone(i.Id, GUILayoutUtility.GetRect(20, 20, GUILayout.Width(20), GUILayout.Height(20)));
                        GUILayout.Label(d != null ? d.Nome : i.Id, GUILayout.Width(220));
                        GUILayout.Label(d != null ? d.Categoria.ToString() : "", EditorStyles.miniLabel, GUILayout.Width(80));
                        GUILayout.Label($"{i.Preco} BIT", EditorStyles.miniLabel);
                    }
                }
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void Salvar()
    {
        // Na ordem do catálogo de itens (comida, cura, batalha, chips, cuidado, skills).
        var lista = Itens.Todos.Where(d => _venda.ContainsKey(d.Id)).Select(d => _venda[d.Id]).ToList();
        Directory.CreateDirectory(Path.GetDirectoryName(Caminho));
        File.WriteAllText(Caminho, Loja.Texto(lista), new System.Text.UTF8Encoding(false));
        AssetDatabase.ImportAsset(Caminho);
        Loja.Definir(lista.Select(i => new ItemLoja { Id = i.Id, Preco = i.Preco, Nivel = i.Nivel }).ToList());
        _naoSalvo = false;
        ShowNotification(new GUIContent($"Loja salva ({lista.Count} itens)"));
    }
}
