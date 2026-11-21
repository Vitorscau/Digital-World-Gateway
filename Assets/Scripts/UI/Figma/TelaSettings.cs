using TMPro;
using UnityEngine;

/// <summary>
/// Tela "Settings" (botão de engrenagem da HUD). Não há tela desenhada no Figma para ela,
/// então segue o mesmo padrão de Storage e Bag: som, nome do Tamer e recomeçar o progresso.
/// </summary>
public class TelaSettings : TelaFigma
{
    private TMP_Text _rotuloSom, _rotuloAR, _rotuloARCuidado, _rotuloNotificacoes, _rotuloConta, _rotuloReset, _textoSave;
    private bool _confirmarReset;

    /// <summary>Aplica o volume salvo (chamado ao abrir o mapa).</summary>
    public static void AplicarSom() => AudioListener.volume = PerfilJogador.Atual.somLigado ? 1f : 0f;

    protected override void Construir()
    {
        MontarMolduraComTitulo("Settings");

        FigmaUI.TextoEm(Raiz, 0, 260f, FigmaUI.Largura, 58f, "Tamer", 48f, FigmaUI.Peso.Negrito);
        var campo = TelaStorage.CampoBusca(Raiz, 340f, null);
        campo.placeholder.GetComponent<TMP_Text>().text = "Tamer name";
        campo.text = PerfilJogador.Atual.nome;
        campo.characterLimit = 16;
        campo.onEndEdit.AddListener(v =>
        {
            v = v.Trim();
            if (string.IsNullOrEmpty(v)) return;
            PerfilJogador.Atual.nome = v;
            PerfilJogador.Atual.Salvar();
        });
        FigmaUI.Divisor(Raiz, 480f);

        _rotuloSom = BotaoComRotulo(560f, AlternarSom);
        _rotuloAR = BotaoComRotulo(740f, AlternarAR);
        _rotuloARCuidado = BotaoComRotulo(920f, AlternarARCuidado);
        _rotuloNotificacoes = BotaoComRotulo(1100f, AlternarNotificacoes);
        _rotuloConta = BotaoComRotulo(1280f, AlternarConta);
        _rotuloReset = BotaoComRotulo(1460f, Resetar);
        // Tema da interface: Windows 95 ou o azul clássico (recarrega a cena com o novo visual).
        BotaoComRotulo(1640f, TemaUI.Trocar).text = TemaUI.Win95 ? "Theme: Windows 95" : "Theme: Classic";
        // Filtro de monitor antigo (só no tema Windows 95).
        if (TemaUI.Win95)
        {
            TMP_Text rotuloCrt = null;
            rotuloCrt = BotaoComRotulo(1820f, () => { FiltroCRT.Ligado = !FiltroCRT.Ligado; rotuloCrt.text = FiltroCRT.Ligado ? "CRT filter: On" : "CRT filter: Off"; });
            rotuloCrt.text = FiltroCRT.Ligado ? "CRT filter: On" : "CRT filter: Off";
        }
        _textoSave = FigmaUI.TextoEm(Raiz, 87f, TemaUI.Win95 ? 1960f : 1800f, 855f, TemaUI.Win95 ? 90f : 160f, "", 32f, FigmaUI.Peso.Normal);
        _textoSave.color = new Color(1, 1, 1, 0.75f);
        ContaJogador.Mudou += AtualizarRotulos;
        ContaJogador.Instancia.StartCoroutine(ContaJogador.Instancia.Iniciar());

        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);
        AtualizarRotulos();
    }

    private TMP_Text BotaoComRotulo(float y, System.Action aoTocar) =>
        FigmaUI.BotaoLargo(Raiz, 87f, y, "", aoTocar).GetComponentInChildren<TMP_Text>();

    private void AtualizarRotulos()
    {
        _rotuloSom.text = PerfilJogador.Atual.somLigado ? "Sound: On" : "Sound: Off";
        _rotuloAR.text = PerfilJogador.Atual.batalhaAR ? "AR Battles: On" : "AR Battles: Off";
        _rotuloARCuidado.text = PerfilJogador.Atual.cuidadoAR ? "AR Care: On" : "AR Care: Off";
        _rotuloNotificacoes.text = PerfilJogador.Atual.notificacoes ? "Notifications: On" : "Notifications: Off";
        _rotuloReset.text = _confirmarReset ? "Are you sure? Tap again to erase everything" : "Reset progress";
        var conectado = ContaJogador.Estado == ContaJogador.Situacao.Conectado;
        _rotuloConta.text = ContaJogador.Estado switch
        {
            ContaJogador.Situacao.Conectado => "Sign out (" + (string.IsNullOrEmpty(ContaJogador.Email) ? ContaJogador.Nome : ContaJogador.Email) + ")",
            ContaJogador.Situacao.Entrando => "Signing in...",
            ContaJogador.Situacao.Iniciando => "Account: loading...",
            ContaJogador.Situacao.Indisponivel => "Account: unavailable",
            _ => "Sign in with Google",
        };
        _textoSave.text = conectado ? (string.IsNullOrEmpty(ContaJogador.StatusNuvem) ? "Progress is saved on this device and in the cloud." : ContaJogador.StatusNuvem) :
            string.IsNullOrEmpty(ContaJogador.UltimoErro) ? "Progress is saved on this device." : ContaJogador.UltimoErro;
    }

    private void AlternarSom()
    {
        var p = PerfilJogador.Atual;
        p.somLigado = !p.somLigado;
        p.Salvar();
        AplicarSom();
        AtualizarRotulos();
    }

    /// <summary>Batalhas em AR (câmera do celular) ou na arena 3D comum.</summary>
    private void AlternarAR()
    {
        var p = PerfilJogador.Atual;
        p.batalhaAR = !p.batalhaAR;
        p.Salvar();
        AtualizarRotulos();
    }

    /// <summary>Área de cuidado em AR (câmera do celular) ou no cenário 3D comum.</summary>
    private void AlternarARCuidado()
    {
        var p = PerfilJogador.Atual;
        p.cuidadoAR = !p.cuidadoAR;
        p.Salvar();
        AtualizarRotulos();
    }

    /// <summary>Avisos no celular quando o parceiro precisa de cuidado (fome, sujeira, ferimento...).</summary>
    private void AlternarNotificacoes()
    {
        TrocarNotificacoes();
        AtualizarRotulos();
    }

    /// <summary>Liga/desliga as notificações (Settings e o botão da bandeja do tema Windows 95).</summary>
    public static void TrocarNotificacoes()
    {
        var p = PerfilJogador.Atual;
        p.notificacoes = !p.notificacoes;
        p.Salvar();
        if (p.notificacoes) NotificacoesCuidado.AoLigar();
        AvisosOnline.Atualizar(); // pedidos de amizade e convites de raid com o jogo fechado
    }

    private void OnDestroy() => ContaJogador.Mudou -= AtualizarRotulos;

    /// <summary>Entra com a conta Google (se o save da nuvem for mais novo, recarrega o jogo com ele) ou sai.</summary>
    private void AlternarConta()
    {
        if (ContaJogador.Estado == ContaJogador.Situacao.Conectado) { ContaJogador.Instancia.Sair(); return; }
        if (ContaJogador.Estado != ContaJogador.Situacao.Desconectado) return;
        ContaJogador.Instancia.EntrarComGoogle(entrou =>
        {
            if (!entrou || !ContaJogador.SaveTrocado) return;
            ContaJogador.SaveTrocado = false;
            if (this != null) Fechar();
            TelaCarregamento.Ir(Cenas.Inicio);
        });
    }

    private void Resetar()
    {
        if (!_confirmarReset)
        {
            _confirmarReset = true;
            AtualizarRotulos();
            return;
        }
        PerfilJogador.Resetar();
        PlayerPrefs.DeleteKey("DigimonNexus.SpawnsVistos");
        Fechar();
        // Jogo novo: começa de novo pela escolha do Digitama.
        TelaCarregamento.Ir(Cenas.Digitama);
    }
}
