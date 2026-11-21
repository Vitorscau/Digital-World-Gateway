using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Encontra a ficha (DigimonBase) de uma espécie pelo nome.
/// As fichas ficam em Resources/Digimons. Aceita variações: "Agumon_Black", "Agumon black", "agumonblack".
/// </summary>
public static class CatalogoDigimon
{
    private static Dictionary<string, DigimonBase> _porNome;

    public static IEnumerable<DigimonBase> Todos
    {
        get
        {
            Carregar();
            return _porNome.Values;
        }
    }

    public static DigimonBase Buscar(string especie)
    {
        if (string.IsNullOrEmpty(especie)) return null;
        Carregar();
        return _porNome.TryGetValue(Normalizar(especie), out var d) ? d : null;
    }

    /// <summary>As fichas já estão carregadas.</summary>
    public static bool Pronto => _porNome != null;

    private static void Carregar()
    {
        if (_porNome != null) return;
        var dic = new Dictionary<string, DigimonBase>();
        foreach (var d in Resources.LoadAll<DigimonBase>("Digimons")) Registrar(dic, d);
        _porNome = dic;
    }

    private static void Registrar(Dictionary<string, DigimonBase> dic, DigimonBase d)
    {
        if (d == null) return;
        dic[Normalizar(d.name)] = d;                 // nome do arquivo
        if (!string.IsNullOrEmpty(d.Name) && !dic.ContainsKey(Normalizar(d.Name)))
            dic[Normalizar(d.Name)] = d;             // nome dentro da ficha
    }

    /// <summary>
    /// Carrega as fichas aos poucos (algumas por quadro, em segundo plano) para a tela de carregamento não travar.
    /// <paramref name="progresso"/> recebe (carregadas, total). Sem o índice (Resources/Digimons/indice.txt),
    /// carrega tudo de uma vez.
    /// </summary>
    public static IEnumerator CarregarAosPoucos(Action<int, int> progresso)
    {
        if (_porNome != null) { progresso?.Invoke(1, 1); yield break; }
        var indice = Resources.Load<TextAsset>("Digimons/indice");
        var nomes = indice != null
            ? indice.text.Split('\n').Select(n => n.Trim()).Where(n => n.Length > 0).ToArray()
            : Array.Empty<string>();
        if (nomes.Length == 0) { Carregar(); progresso?.Invoke(1, 1); yield break; }

        const int porVez = 8;
        var dic = new Dictionary<string, DigimonBase>();
        var pedidos = new List<ResourceRequest>(porVez);
        for (var i = 0; i < nomes.Length; i++)
        {
            pedidos.Add(Resources.LoadAsync<DigimonBase>("Digimons/" + nomes[i]));
            if (pedidos.Count < porVez && i < nomes.Length - 1) continue;
            while (pedidos.Any(p => !p.isDone)) yield return null;
            foreach (var p in pedidos) Registrar(dic, p.asset as DigimonBase);
            pedidos.Clear();
            progresso?.Invoke(i + 1, nomes.Length);
            if (_porNome != null) yield break; // alguém precisou antes e carregou tudo de uma vez
        }
        _porNome = dic;
    }

    // ------------------------------------------------------------ Disponibilidade

    /// <summary>Arquivo com as espécies desligadas (uma por linha), editado em Tools/Digimon Nexus/Árvore de Digivolução.</summary>
    public const string ArquivoIndisponiveis = "Digimons/indisponiveis";

    private static HashSet<string> _indisponiveis;

    private static HashSet<string> Indisponiveis
    {
        get
        {
            if (_indisponiveis != null) return _indisponiveis;
            _indisponiveis = new HashSet<string>();
            var texto = Resources.Load<TextAsset>(ArquivoIndisponiveis);
            if (texto != null)
                foreach (var bruta in texto.text.Split('\n'))
                {
                    var linha = bruta.Trim();
                    if (linha.Length > 0 && !linha.StartsWith("#")) _indisponiveis.Add(Normalizar(linha));
                }
            return _indisponiveis;
        }
    }

    /// <summary>
    /// A espécie está no jogo para ser obtida (tem modelo e não foi desligada)? Indisponíveis não aparecem no mapa,
    /// nas raids, nos ovos, na Digidex nem como destino de digivolução/DNA. Quem o jogador já tem continua funcionando.
    /// </summary>
    public static bool Disponivel(DigimonBase f) =>
        f != null && f.Prefab != null && !Indisponiveis.Contains(Normalizar(f.name)) &&
        (string.IsNullOrEmpty(f.Name) || !Indisponiveis.Contains(Normalizar(f.Name)));

    public static bool Disponivel(string especie) => Disponivel(Buscar(especie));

    /// <summary>Relê a lista de indisponíveis (a ferramenta chama depois de salvar).</summary>
    public static void RecarregarDisponiveis() => _indisponiveis = null;

    public static string Normalizar(string s) =>
        s.Trim().ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
}
