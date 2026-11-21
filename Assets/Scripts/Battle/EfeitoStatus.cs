using UnityEngine;

/// <summary>Efeitos de status da arena, os do Digimon Story: Time Stranger. Vários podem estar ativos ao mesmo tempo.</summary>
public enum EfeitoStatus
{
    Nenhum,
    /// <summary>Perde vida aos poucos.</summary>
    Veneno,
    /// <summary>A barra de ação enche devagar, anda devagar e às vezes trava na hora de agir.</summary>
    Paralisia,
    /// <summary>Não age nem anda; acorda ao levar um golpe ou quando o tempo acaba.</summary>
    Sono,
    /// <summary>Às vezes se acerta em vez do inimigo e anda sem rumo.</summary>
    Confusao,
    /// <summary>Não usa técnicas (só o golpe básico), como no Time Stranger.</summary>
    Cristalizacao,
}

/// <summary>Nome, sigla, cor e duração de cada efeito de status.</summary>
public static class InfoStatus
{
    public static string Nome(EfeitoStatus e)
    {
        switch (e)
        {
            case EfeitoStatus.Veneno: return "Poison";
            case EfeitoStatus.Paralisia: return "Paralysis";
            case EfeitoStatus.Sono: return "Sleep";
            case EfeitoStatus.Confusao: return "Confusion";
            case EfeitoStatus.Cristalizacao: return "Crystallize";
            default: return "";
        }
    }

    /// <summary>Texto que aparece em cima do Digimon quando o efeito pega.</summary>
    public static string AoPegar(EfeitoStatus e)
    {
        switch (e)
        {
            case EfeitoStatus.Veneno: return "Poisoned!";
            case EfeitoStatus.Paralisia: return "Paralyzed!";
            case EfeitoStatus.Sono: return "Fell asleep!";
            case EfeitoStatus.Confusao: return "Confused!";
            case EfeitoStatus.Cristalizacao: return "Crystallized!";
            default: return "";
        }
    }

    /// <summary>Sigla curta para a HUD (como no Pokémon: PSN, PAR...).</summary>
    public static string Sigla(EfeitoStatus e)
    {
        switch (e)
        {
            case EfeitoStatus.Veneno: return "PSN";
            case EfeitoStatus.Paralisia: return "PAR";
            case EfeitoStatus.Sono: return "SLP";
            case EfeitoStatus.Confusao: return "CNF";
            case EfeitoStatus.Cristalizacao: return "CRY";
            default: return "";
        }
    }

    public static Color Cor(EfeitoStatus e)
    {
        switch (e)
        {
            case EfeitoStatus.Veneno: return new Color(0.7f, 0.35f, 1f);
            case EfeitoStatus.Paralisia: return new Color(1f, 0.85f, 0.15f);
            case EfeitoStatus.Sono: return new Color(0.55f, 0.65f, 1f);
            case EfeitoStatus.Confusao: return new Color(1f, 0.5f, 0.8f);
            case EfeitoStatus.Cristalizacao: return new Color(0.45f, 0.95f, 1f);
            default: return Color.white;
        }
    }

    /// <summary>Quanto tempo (segundos de luta) o efeito dura.</summary>
    public static float Duracao(EfeitoStatus e)
    {
        switch (e)
        {
            case EfeitoStatus.Veneno: return 12f;
            case EfeitoStatus.Paralisia: return 10f;
            case EfeitoStatus.Sono: return 7f;
            case EfeitoStatus.Confusao: return 8f;
            case EfeitoStatus.Cristalizacao: return 9f;
            default: return 0f;
        }
    }

    /// <summary>Descrição curta (tela de técnicas).</summary>
    public static string Descricao(EfeitoStatus e)
    {
        switch (e)
        {
            case EfeitoStatus.Veneno: return "loses HP over time";
            case EfeitoStatus.Paralisia: return "slow, may fail to act";
            case EfeitoStatus.Sono: return "can't act until hit";
            case EfeitoStatus.Confusao: return "may hit itself";
            case EfeitoStatus.Cristalizacao: return "can't use skills";
            default: return "";
        }
    }

    /// <summary>Lê o nome usado nos arquivos (veneno/poison, paralisia/paralysis...).</summary>
    public static EfeitoStatus Ler(string s)
    {
        switch ((s ?? "").Trim().ToLowerInvariant())
        {
            case "veneno": case "poison": return EfeitoStatus.Veneno;
            case "paralisia": case "paralysis": case "paralyze": return EfeitoStatus.Paralisia;
            case "sono": case "sleep": return EfeitoStatus.Sono;
            case "confusao": case "confusion": case "confuse": return EfeitoStatus.Confusao;
            case "cristalizacao": case "crystal": case "crystallize": case "crystallization": return EfeitoStatus.Cristalizacao;
            default: return EfeitoStatus.Nenhum;
        }
    }

    public static string Chave(EfeitoStatus e) => e.ToString().ToLowerInvariant();
}
