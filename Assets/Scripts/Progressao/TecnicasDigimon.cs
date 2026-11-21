using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Técnicas que cada Digimon da coleção já aprendeu e as que ele leva para a luta: os ataques especiais da espécie
/// (sempre, assim que liberados) e até <see cref="MaxEquipadas"/> técnicas normais, escolhidas nos 4 drop-downs da tela Moves.
/// - As da espécie vêm aos poucos: a primeira na hora, as outras conforme ele treina (experiência no estágio).
/// - Vencer batalhas às vezes ensina uma técnica geral (status, cura, fortalecer) do elemento dele.
/// - Ao digivolver ele leva as técnicas normais (gerais, Skill Disks); as especiais (ataques da espécie) ficam com a forma antiga.
/// </summary>
public static class TecnicasDigimon
{
    public const int MaxEquipadas = 4;
    /// <summary>Chance de aprender uma técnica geral a cada vitória.</summary>
    private const float ChanceGeralPorVitoria = 0.15f;

    /// <summary>Técnicas da espécie, na ordem em que são aprendidas, com a experiência (0 a 1) que cada uma pede.</summary>
    public static List<(Tecnica t, float exp)> DaEspecie(DigimonBase f)
    {
        var lista = new List<Tecnica>();
        if (f == null) return new List<(Tecnica, float)>();
        var nomes = new HashSet<string>();
        void Add(Tecnica t)
        {
            if (t == null || string.IsNullOrEmpty(t.Nome) || (t.Tipo != TipoTecnica.Suporte && t.Poder <= 0)) return;
            if (nomes.Add(t.Nome)) lista.Add(t);
        }
        var proprias = Tecnica.DaEspecie(f);
        if (proprias.Count > 0) foreach (var t in proprias) Add(t.Copia());
        else foreach (var t in Tecnica.DoElemento(f.Atribute, f.Stage)) Add(t);
        if (f.LearnableMoves != null)
            foreach (var g in f.LearnableMoves.Where(g => g != null && g.movebase != null).OrderBy(g => g.level))
                Add(Tecnica.DeGolpe(g.movebase));
        // A primeira na hora; as outras espalhadas até 75% do caminho do estágio.
        var n = lista.Count;
        return lista.Select((t, i) => (t, i == 0 ? 0f : 0.75f * i / Mathf.Max(1, n - 1))).ToList();
    }

    /// <summary>Quanto ele já treinou neste estágio (média dos status, 0 a 1).</summary>
    public static float Experiencia(DigimonSalvo d)
    {
        if (d?.Ficha == null) return 0f;
        var soma = 0f;
        for (var s = 0; s < CrescimentoDigimon.N; s++) soma += CrescimentoDigimon.Progresso(d, s);
        return soma / CrescimentoDigimon.N;
    }

    /// <summary>Cria as listas de um save antigo e já aprende o que a espécie atual permite.</summary>
    /// <summary>Técnicas que mudaram de nome (nome antigo → novo): o save antigo passa a usar o nome novo.</summary>
    private static readonly Dictionary<string, string> Renomeadas = new Dictionary<string, string>
    {
        { "Gargo Laser", "Gargo Pellets" },
    };

    /// <summary>Técnicas que saíram do jogo: somem dos saves antigos.</summary>
    private static readonly HashSet<string> Removidas = new HashSet<string>
    {
        // ("Fire Rocket" voltou: chute voador pegando fogo do Flamedramon)
    };

    private static void TrocarNomesAntigos(List<string> lista)
    {
        for (var i = 0; i < lista.Count; i++)
            if (lista[i] != null && Renomeadas.TryGetValue(lista[i], out var novo))
            {
                if (lista.Contains(novo)) { lista.RemoveAt(i); i--; }
                else lista[i] = novo;
            }
    }

    public static void Garantir(DigimonSalvo d)
    {
        if (d == null) return;
        d.tecnicas ??= new List<string>();
        d.equipadas ??= new List<string>();
        TrocarNomesAntigos(d.tecnicas);
        TrocarNomesAntigos(d.equipadas);
        d.tecnicas.RemoveAll(Removidas.Contains);
        d.equipadas.RemoveAll(Removidas.Contains);
        EsquecerEspeciaisDeOutras(d);
        if (d.tecnicas.Count == 0 || d.equipadas.Count == 0) Verificar(d);
        if (d.equipadas.Count == 0)
            foreach (var n in d.tecnicas) PorNoEspacoLivre(d, n);
        ArrumarSlots(d);
    }

    /// <summary>Equipa: especial sempre (todas as da espécie já liberadas); normal se houver uma das 4 vagas. false se não coube.</summary>
    private static bool PorNoEspacoLivre(DigimonSalvo d, string nome)
    {
        if (Tecnica.Especial(nome))
        {
            if (d.equipadas.Contains(nome)) return false;
            d.equipadas.Insert(d.equipadas.Count(Tecnica.Especial), nome);
            return true;
        }
        if (d.equipadas.Count(n => !Tecnica.Especial(n)) >= MaxEquipadas) return false;
        d.equipadas.Add(nome);
        return true;
    }

    /// <summary>
    /// Técnicas especiais (ataques característicos de uma espécie) não passam para a digivolução seguinte: esquece as
    /// especiais que não são da espécie atual. As normais (gerais, Skill Disks, golpes das fichas) continuam.
    /// </summary>
    public static void EsquecerEspeciaisDeOutras(DigimonSalvo d)
    {
        if (d?.Ficha == null || d.tecnicas == null) return;
        var daEspecie = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var t in Tecnica.DaEspecie(d.Ficha)) if (t != null && !string.IsNullOrEmpty(t.Nome)) daEspecie.Add(t.Nome);
        bool Esquecer(string n) => Tecnica.Especial(n) && !daEspecie.Contains(n);
        d.tecnicas.RemoveAll(Esquecer);
        d.equipadas?.RemoveAll(Esquecer);
    }

    /// <summary>Aprende as técnicas da espécie que a experiência já liberou. Retorna os nomes novos.</summary>
    public static List<string> Verificar(DigimonSalvo d)
    {
        var novas = new List<string>();
        if (d?.Ficha == null) return novas;
        d.tecnicas ??= new List<string>();
        d.equipadas ??= new List<string>();
        var exp = Experiencia(d);
        var total = TotalStatus(d);
        foreach (var (t, precisa) in DaEspecie(d.Ficha))
            if ((precisa <= exp + 0.0001f || total >= TotalPara(d.Ficha, precisa)) && Aprender(d, t.Nome)) novas.Add(t.Nome);
        return novas;
    }

    /// <summary>Soma dos status dele (os valores da luta).</summary>
    public static int TotalStatus(DigimonSalvo d)
    {
        if (d?.Ficha == null) return 0;
        var soma = 0;
        for (var s = 0; s < CrescimentoDigimon.N; s++) soma += CrescimentoDigimon.NaLuta(d, s);
        return soma;
    }

    /// <summary>Soma dos status em que a técnica é liberada (fração do caminho do estágio).</summary>
    public static int TotalPara(DigimonBase f, float fracao)
    {
        if (f == null) return 0;
        var soma = 0;
        for (var s = 0; s < CrescimentoDigimon.N; s++) soma += CrescimentoDigimon.ValorNoProgresso(f, s, fracao);
        return soma;
    }

    /// <summary>Guarda a técnica (e equipa se ainda houver espaço). false se ele já sabia.</summary>
    public static bool Aprender(DigimonSalvo d, string nome)
    {
        if (d == null || string.IsNullOrEmpty(nome)) return false;
        d.tecnicas ??= new List<string>();
        d.equipadas ??= new List<string>();
        if (d.tecnicas.Contains(nome)) return false;
        d.tecnicas.Add(nome);
        PorNoEspacoLivre(d, nome);
        return true;
    }

    /// <summary>Depois de uma vitória: o que a experiência liberou e, às vezes, uma técnica geral. Retorna os nomes novos.</summary>
    public static List<string> DepoisDaVitoria(DigimonSalvo d)
    {
        var novas = Verificar(d);
        if (d?.Ficha != null && Random.value < ChanceGeralPorVitoria)
        {
            var g = SortearGeral(d);
            if (g != null && Aprender(d, g.Nome)) novas.Add(g.Nome);
        }
        return novas;
    }

    /// <summary>Uma técnica geral que ele ainda não sabe, do elemento dele (ou neutra) e do estágio dele, ou null.</summary>
    public static Tecnica SortearGeral(DigimonSalvo d)
    {
        var f = d?.Ficha;
        if (f == null) return null;
        var opcoes = Tecnica.Gerais().Where(t => t.EstagioMin <= f.Stage && !d.tecnicas.Contains(t.Nome) &&
                                                 t.ElementoServe(f)).ToList();
        return opcoes.Count > 0 ? opcoes[Random.Range(0, opcoes.Count)] : null;
    }

    /// <summary>Todas as técnicas que ele sabe (as que existem nas tabelas).</summary>
    public static List<Tecnica> Aprendidas(DigimonSalvo d)
    {
        Garantir(d);
        var lista = new List<Tecnica>();
        if (d == null) return lista;
        foreach (var nome in d.tecnicas)
        {
            var t = Tecnica.PorNome(nome);
            if (t != null) lista.Add(t);
        }
        return lista;
    }

    /// <summary>As equipadas, prontas para a luta (sem o golpe básico).</summary>
    public static List<Tecnica> EquipadasNaLuta(DigimonSalvo d)
    {
        Garantir(d);
        var lista = new List<Tecnica>();
        if (d == null) return lista;
        foreach (var nome in d.equipadas)
        {
            var t = Tecnica.PorNome(nome);
            if (t != null) lista.Add(t);
        }
        return lista;
    }

    public static bool Equipada(DigimonSalvo d, string nome) => d?.equipadas != null && d.equipadas.Contains(nome);

    // ------------------------------------------------------------ Especiais (sempre) + 4 espaços de skills

    /// <summary>
    /// Os ataques especiais da espécie vão sempre para a luta, assim que liberados (não ocupam espaço). As técnicas
    /// normais (gerais, Skill Disks, golpes da ficha) ocupam os 4 espaços da tela Moves (1 a 4).
    /// No save fica uma lista só: os especiais primeiro, depois as normais na ordem dos espaços.
    /// </summary>
    public static List<string> Especiais(DigimonSalvo d) =>
        d?.tecnicas == null ? new List<string>() : d.tecnicas.Where(n => Tecnica.Especial(n) && Tecnica.PorNome(n) != null).ToList();

    public static List<string> NormaisEquipadas(DigimonSalvo d) =>
        d?.equipadas == null ? new List<string>() : d.equipadas.Where(n => !Tecnica.Especial(n)).Take(MaxEquipadas).ToList();

    /// <summary>A técnica no espaço (1 a 4), ou null se vazio.</summary>
    public static string NoSlot(DigimonSalvo d, int slot)
    {
        var normais = NormaisEquipadas(d);
        return slot >= 1 && slot - 1 < normais.Count ? normais[slot - 1] : null;
    }

    /// <summary>O que pode ir num espaço: as técnicas normais aprendidas.</summary>
    public static List<string> OpcoesNormais(DigimonSalvo d)
    {
        Garantir(d);
        return d == null ? new List<string>() : d.tecnicas.Where(n => Tecnica.PorNome(n) != null && !Tecnica.Especial(n)).ToList();
    }

    /// <summary>
    /// Põe <paramref name="nome"/> no espaço 1 a 4 (null/"" = esvazia). Uma que já estava em outro espaço troca de
    /// lugar com a que estava aqui. Retorna uma mensagem quando não deu.
    /// </summary>
    public static string Equipar(DigimonSalvo d, int slot, string nome)
    {
        Garantir(d);
        if (d == null || slot < 1 || slot > MaxEquipadas) return null;
        if (string.IsNullOrEmpty(nome)) nome = null;
        if (nome != null && (!d.tecnicas.Contains(nome) || Tecnica.Especial(nome)))
            return "Special moves are always equipped.";
        var especiais = Especiais(d);
        var normais = NormaisEquipadas(d);
        var i = slot - 1;
        var atual = i < normais.Count ? normais[i] : null;
        var j = nome != null ? normais.IndexOf(nome) : -1;
        if (j >= 0 && j != i) normais[j] = atual; // trocou de lugar com a que estava aqui
        if (i < normais.Count) normais[i] = nome;
        else if (nome != null) normais.Add(nome);
        normais.RemoveAll(string.IsNullOrEmpty);
        if (especiais.Count == 0 && normais.Count == 0) return "Keep at least one move.";
        d.equipadas.Clear();
        d.equipadas.AddRange(especiais);
        d.equipadas.AddRange(normais);
        return null;
    }

    /// <summary>Arruma o save: todos os especiais liberados equipados e no máximo 4 normais.</summary>
    private static void ArrumarSlots(DigimonSalvo d)
    {
        if (d?.equipadas == null) return;
        var lista = new List<string>(Especiais(d));
        lista.AddRange(NormaisEquipadas(d));
        if (lista.SequenceEqual(d.equipadas)) return;
        d.equipadas.Clear();
        d.equipadas.AddRange(lista);
    }
}
