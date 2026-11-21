using System.Collections;
using UnityEngine;

/// <summary>
/// Diálogos de tutorial e de personagens (Resources/Dialogos/*.txt), cada um mostrado só na primeira vez.
/// - <see cref="Mostrar"/>: roda o diálogo <paramref name="chave"/> se o jogador ainda não viu.
/// - Os comandos "@missao id" e "@item id N" dos diálogos chegam aqui (<see cref="EntregarMissao"/>, <see cref="DarItem"/>).
/// O que já foi visto fica em PerfilJogador.instrucoesVistas (com o prefixo "dlg_").
/// </summary>
public static class Tutoriais
{
    private const string Prefixo = "dlg_";

    /// <summary>Diálogo mostrado quando cada tela abre pela primeira vez (tipo da tela → arquivo).</summary>
    private static readonly (System.Type tela, string chave)[] DasTelas =
    {
        (typeof(TelaBag), "menu_bag"),
        (typeof(TelaStorage), "menu_storage"),
        (typeof(TelaScanLista), "menu_scan"),
        (typeof(TelaPerfil), "menu_perfil"),
        (typeof(TelaParceiro), "menu_parceiro"),
        (typeof(TelaSettings), "menu_settings"),
        (typeof(TelaRecompensaDiaria), "recompensa_diaria"),
        (typeof(TelaDigidex), "menu_digidex"),
        (typeof(TelaConquistas), "menu_conquistas"),
        (typeof(TelaAmigos), "menu_amigos"),
        (typeof(TelaRaid), "menu_raid"),
        (typeof(TelaOvos), "menu_ovos"),
        (typeof(TelaPvp), "menu_pvp"),
    };

    public static bool JaViu(string chave)
    {
        var p = PerfilJogador.Atual;
        return p != null && p.instrucoesVistas.Contains(Prefixo + chave);
    }

    public static void MarcarVisto(string chave)
    {
        var p = PerfilJogador.Atual;
        if (p == null || p.instrucoesVistas.Contains(Prefixo + chave)) return;
        p.instrucoesVistas.Add(Prefixo + chave);
        p.Salvar();
    }

    /// <summary>Roda o diálogo se ainda não foi visto (e se não houver outro aberto). Retorna true se começou.</summary>
    public static bool Mostrar(string chave, string quem = "Jijimon")
    {
        if (JaViu(chave) || Dialogo.Aberto) return false;
        if (Resources.Load<TextAsset>("Dialogos/" + chave) == null) { MarcarVisto(chave); return false; }
        MarcarVisto(chave); // marca já: o diálogo não volta mesmo se o jogador pular ou sair no meio
        Executor.Rodar(Dialogo.Rodar(chave, quem));
        return true;
    }

    /// <summary>Para usar dentro de uma corrotina: espera o diálogo terminar (não faz nada se já foi visto).</summary>
    public static IEnumerator MostrarEEsperar(string chave, string quem = "Jijimon")
    {
        if (JaViu(chave) || Resources.Load<TextAsset>("Dialogos/" + chave) == null) yield break;
        while (Dialogo.Aberto) yield return null;
        MarcarVisto(chave);
        yield return Dialogo.Rodar(chave, quem);
    }

    private static string _agendado;

    /// <summary>Guarda um diálogo para mostrar assim que a tela atual fechar (ex.: depois da animação de digivolução).</summary>
    public static void Agendar(string chave)
    {
        if (!JaViu(chave)) _agendado = chave;
    }

    /// <summary>Mostra o diálogo agendado, se houver (chame quando não houver outra tela aberta). Retorna true se mostrou.</summary>
    public static bool MostrarAgendado()
    {
        if (_agendado == null || Dialogo.Aberto || TelaFigma.AlgumaAberta) return false;
        var chave = _agendado;
        _agendado = null;
        return Mostrar(chave);
    }

    /// <summary>Chamado pela TelaFigma ao abrir uma tela: explica o menu na primeira vez.</summary>
    public static void AoAbrirTela(TelaFigma tela)
    {
        foreach (var (tipo, chave) in DasTelas)
            if (tipo.IsInstanceOfType(tela)) { Mostrar(chave); return; }
    }

    /// <summary>"@missao id": entrega uma missão de personagem (Missoes.BancoNpc).</summary>
    public static void EntregarMissao(string id)
    {
        var def = Missoes.Atribuir(id?.Trim());
        if (def != null) AvisoNaTela.Mostrar($"New mission: {def.Titulo}");
    }

    /// <summary>"@item id N": dá N itens ao jogador.</summary>
    public static void DarItem(string arg)
    {
        if (string.IsNullOrWhiteSpace(arg)) return;
        var partes = arg.Trim().Split(' ');
        var id = partes[0];
        var n = partes.Length > 1 && int.TryParse(partes[1], out var q) ? Mathf.Max(1, q) : 1;
        var def = Itens.Buscar(id);
        if (def == null) { Debug.LogWarning($"[Tutoriais] item desconhecido: {id}"); return; }
        var p = PerfilJogador.Atual;
        p.AdicionarItem(id, n);
        p.Salvar();
        AvisoNaTela.Mostrar($"Received {n}x {def.Nome}!");
    }

    /// <summary>Roda corrotinas que não têm dono (sobrevive à troca de cena só até o diálogo acabar).</summary>
    private class Executor : MonoBehaviour
    {
        private static Executor _instancia;

        public static void Rodar(IEnumerator rotina)
        {
            if (_instancia == null)
            {
                _instancia = new GameObject("Tutoriais").AddComponent<Executor>();
                _instancia.gameObject.hideFlags = HideFlags.HideInHierarchy;
            }
            _instancia.StartCoroutine(rotina);
        }
    }
}
