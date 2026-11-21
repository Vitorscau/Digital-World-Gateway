using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Digivolução de DNA (fusão / Jogress): com o item DNA Charger, dois Digimon do Storage que formam um par
/// (Resources/Digivolucao/dna.txt) se fundem num só. Ex.: ExVeemon + Stingmon = Paildramon (se o ExVeemon for mais
/// forte) ou Dinobeemon (se o Stingmon for mais forte). O mais forte vira o resultado (fica com o melhor de cada
/// status dos dois, a maior amizade e as técnicas dos dois) e o outro some. Os resultados só saem por DNA.
/// </summary>
public static class Dna
{
    public const string Item = "dna_charger";

    public class Receita
    {
        public string A, B;
        public string SeAMaisForte, SeBMaisForte; // iguais quando o resultado não depende de quem é mais forte
    }

    /// <summary>Uma fusão possível agora, com os dois Digimon do Storage que vão se fundir.</summary>
    public class Fusao
    {
        public DigimonSalvo Forte, Fraco;
        public DigimonBase Resultado;
    }

    private static List<Receita> _receitas;
    private static HashSet<string> _resultados;

    public static List<Receita> Receitas
    {
        get
        {
            if (_receitas != null) return _receitas;
            _receitas = new List<Receita>();
            _resultados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var texto = Resources.Load<TextAsset>("Digivolucao/dna");
            if (texto == null) return _receitas;
            foreach (var bruta in texto.text.Split('\n'))
            {
                var linha = bruta.Trim();
                if (linha.Length == 0 || linha.StartsWith("#")) continue;
                var igual = linha.IndexOf('=');
                if (igual <= 0) continue;
                var par = linha.Substring(0, igual).Split('+');
                if (par.Length != 2) continue;
                var res = linha.Substring(igual + 1).Split('/');
                var r = new Receita
                {
                    A = par[0].Trim(), B = par[1].Trim(),
                    SeAMaisForte = res[0].Trim(),
                    SeBMaisForte = (res.Length > 1 ? res[1] : res[0]).Trim(),
                };
                _receitas.Add(r);
                _resultados.Add(CatalogoDigimon.Normalizar(r.SeAMaisForte));
                _resultados.Add(CatalogoDigimon.Normalizar(r.SeBMaisForte));
            }
            return _receitas;
        }
    }

    /// <summary>Esta espécie só sai por DNA (não aparece na digivolução normal)?</summary>
    public static bool SoPorDna(string especie)
    {
        if (_resultados == null) { var _ = Receitas; }
        return !string.IsNullOrEmpty(especie) && _resultados.Contains(CatalogoDigimon.Normalizar(especie));
    }

    /// <summary>Força para comparar quem é o mais forte: a soma dos status na luta.</summary>
    public static int Forca(DigimonSalvo d) => TecnicasDigimon.TotalStatus(d);

    private static bool Eh(DigimonSalvo d, string especie) =>
        d?.Ficha != null && CatalogoDigimon.Normalizar(d.Ficha.name) == CatalogoDigimon.Normalizar(especie);

    /// <summary>
    /// As fusões que dá para fazer agora com o Storage: para cada receita, o mais forte de cada uma das duas espécies.
    /// </summary>
    public static List<Fusao> Possiveis(PerfilJogador p)
    {
        var lista = new List<Fusao>();
        if (p?.colecao == null) return lista;
        foreach (var r in Receitas)
        {
            DigimonSalvo a = null, b = null;
            foreach (var d in p.colecao)
            {
                if (Eh(d, r.A) && (a == null || Forca(d) > Forca(a))) a = d;
                else if (Eh(d, r.B) && (b == null || Forca(d) > Forca(b))) b = d;
            }
            if (a == null || b == null || a == b) continue;
            var aForte = Forca(a) >= Forca(b);
            var resultado = CatalogoDigimon.Buscar(aForte ? r.SeAMaisForte : r.SeBMaisForte);
            if (!CatalogoDigimon.Disponivel(resultado)) continue;
            lista.Add(new Fusao { Forte = aForte ? a : b, Fraco = aForte ? b : a, Resultado = resultado });
        }
        return lista;
    }

    /// <summary>
    /// Faz a fusão: o mais forte fica com o melhor dos dois, o mais fraco some e a animação de digivolução mostra o
    /// resultado (ela aplica a digivolução). Gasta um DNA Charger.
    /// </summary>
    public static bool Fundir(PerfilJogador p, Fusao f)
    {
        if (p == null || f?.Forte == null || f.Fraco == null || f.Resultado == null) return false;
        if (!p.colecao.Contains(f.Forte) || !p.colecao.Contains(f.Fraco)) return false;
        if (!p.GastarItem(Item)) return false;

        // O melhor de cada status, a maior amizade, os menores erros e as técnicas dos dois.
        var forte = f.Forte;
        var fraco = f.Fraco;
        var sf = CrescimentoDigimon.Status(forte);
        var sw = CrescimentoDigimon.Status(fraco);
        for (var s = 0; s < sf.Length && s < sw.Length; s++) sf[s] = Mathf.Max(sf[s], sw[s]);
        forte.amizade = Mathf.Max(forte.amizade, fraco.amizade);
        forte.errosCuidado = Mathf.Min(forte.errosCuidado, fraco.errosCuidado);
        forte.vitorias += fraco.vitorias;
        TecnicasDigimon.Garantir(forte);
        TecnicasDigimon.Garantir(fraco);
        foreach (var t in fraco.tecnicas) if (!forte.tecnicas.Contains(t)) forte.tecnicas.Add(t);

        // O mais fraco some; se ele era o parceiro, o resultado vira o parceiro.
        if (p.parceiroId == fraco.id)
        {
            CuidadoDigimon.Atualizar(forte); // fecha o tempo parado no Storage antes de virar parceiro
            p.parceiroId = forte.id;
        }
        p.colecao.Remove(fraco);
        p.fusoesDna++; // conquista "Jogress"
        p.Salvar();
        TelaDigivolucao.Abrir(forte, f.Resultado); // anima e aplica a digivolução (Digivolucao.Aplicar)
        return true;
    }
}
