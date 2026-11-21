using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Digidex: quais espécies o Tamer conhece.
/// - Desconhecido: aparece como silhueta "???".
/// - Visto: já lutou contra ele ou tem dados de Scan.
/// - Obtido: já teve um (chocou, converteu ou o parceiro digivolveu nele).
/// </summary>
public static class Digidex
{
    public enum Estado { Desconhecido, Visto, Obtido }

    /// <summary>Marca a espécie como vista (ou obtida). Não salva o perfil.</summary>
    public static void Registrar(PerfilJogador p, string especie, bool obtido)
    {
        if (p == null || string.IsNullOrEmpty(especie)) return;
        var nome = CatalogoDigimon.Normalizar(especie);
        if (!p.digidexVistos.Contains(nome)) p.digidexVistos.Add(nome);
        if (obtido && !p.digidexObtidos.Contains(nome)) p.digidexObtidos.Add(nome);
    }

    public static Estado EstadoDe(DigimonBase ficha)
    {
        var p = PerfilJogador.Atual;
        if (ficha == null || p == null) return Estado.Desconhecido;
        var nome = CatalogoDigimon.Normalizar(ficha.name);
        if (p.digidexObtidos.Contains(nome)) return Estado.Obtido;
        if (p.digidexVistos.Contains(nome) || p.Scan(ficha.name) > 0) return Estado.Visto;
        return Estado.Desconhecido;
    }

    public static bool Conhecido(DigimonBase ficha) => EstadoDe(ficha) != Estado.Desconhecido;

    private static List<DigimonBase> _todos;

    /// <summary>Todas as espécies jogáveis, por estágio e nome (a ordem dos números da Digidex).</summary>
    public static List<DigimonBase> Todos
    {
        get
        {
            if (_todos != null && _todos.Count > 0) return _todos;
            _todos = CatalogoDigimon.Todos.Distinct()
                .Where(f => CatalogoDigimon.Disponivel(f))
                .OrderBy(f => OrdemEstagio(f.Stage)).ThenBy(f => f.Name.Trim(), System.StringComparer.OrdinalIgnoreCase)
                .ToList();
            return _todos;
        }
    }

    /// <summary>Monta a lista de novo (depois de mudar quem está disponível).</summary>
    public static void Recarregar() => _todos = null;

    public static int Numero(DigimonBase ficha) => Todos.IndexOf(ficha) + 1;

    public static int Vistos => Todos.Count(Conhecido);
    public static int Obtidos => Todos.Count(f => EstadoDe(f) == Estado.Obtido);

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
            default: return 6;
        }
    }

    public static string NomeEstagio(DigimonStage e)
    {
        switch (e)
        {
            case DigimonStage.Fresh: return "Fresh";
            case DigimonStage.InTraining: return "In-Training";
            case DigimonStage.Rookie: return "Rookie";
            case DigimonStage.Champion: return "Champion";
            case DigimonStage.Armor: return "Armor";
            case DigimonStage.Ultimate: return "Ultimate";
            default: return "Mega";
        }
    }
}
