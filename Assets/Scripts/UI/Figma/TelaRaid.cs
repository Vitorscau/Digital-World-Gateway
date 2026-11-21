using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tela de uma raid: o chefe grande (foto 3D), estrelas, a vida do chefe, quanto tempo falta, o grupo e os botões
/// Join, Invite friends, Items e Shop.
/// Como no Pokémon GO: "Join" gasta um Raid Pass (um grátis por dia) e entra numa sala; os amigos convidados entram
/// na mesma sala; quando a contagem acaba, todos lutam juntos. Sair da sala antes da primeira luta devolve o passe.
/// Cada luta começa com o chefe de vida cheia: perdeu, tenta de novo (sem gastar outro passe nesta raid).
/// Venceu, a recompensa entra na hora. Dá para ir à Bag e à loja e voltar (aba "Raid" na barra de tarefas).
/// </summary>
public class TelaRaid : TelaFigma
{
    private static readonly Color Vermelho = new Color(1f, 0.32f, 0.36f);

    private InfoRaid _raid;
    private PontoDados _ponto;
    private RetratoVivo _retrato;
    private RectTransform _barraFundo, _barraCheia;
    private TMP_Text _hp, _tempo, _participantes, _botaoTexto;
    private float _proximoRelogio, _proximaSala;
    private TMP_Text _tituloCaixa;
    // Sala (lobby): fica em Raids.MeuGrupo, para continuar valendo enquanto convida amigos ou volta ao mapa.
    private Raids.Grupo Grupo => Raids.MeuGrupo != null && _raid != null && Raids.MeuGrupo.Raid.Id == _raid.Id ? Raids.MeuGrupo : null;
    private Raids.SalaRaid _sala => Grupo?.Sala;
    private string _passe;      // passe gasto enquanto entra (vai para o grupo quando entrar)
    private bool _entrando, _lendoSala, _comecou;
    private bool _indoParaOutra; // abrindo a Bag/loja daqui: continua "visitada" para voltar

    /// <summary>A raid mostrada.</summary>
    public InfoRaid Raid => _raid;

    public static TelaRaid Abrir(InfoRaid raid, PontoDados ponto)
    {
        var tela = Abrir<TelaRaid>();
        tela._raid = raid;
        tela._ponto = ponto;
        Raids.Visitada = raid;
        Raids.PontoVisitado = ponto;
        tela.Preencher();
        return tela;
    }

    protected override void Construir() => MontarMolduraComTitulo("Raid Battle");

    private void Preencher()
    {
        var f = _raid.Ficha;
        var titulo = FigmaUI.TextoEm(Raiz, 87f, 205f, 855f, 60f, $"{_raid.Estrelas}-STAR RAID", 44f, FigmaUI.Peso.Negrito);
        titulo.color = Vermelho;
        FigmaUI.TextoEm(Raiz, 87f, 268f, 855f, 70f, f != null ? f.Name.Trim() : _raid.Especie, 60f, FigmaUI.Peso.Negrito);
        if (f != null)
            FigmaUI.TextoEm(Raiz, 87f, 340f, 855f, 46f, $"{Digidex.NomeEstagio(f.Stage)}  ·  {f.Atribute}  ·  {f.Type}", 32f, FigmaUI.Peso.Normal)
                .color = new Color(1, 1, 1, 0.85f);

        // Chefe gigante girando, num fundo vermelho.
        const float lado = 600f;
        var x = (FigmaUI.Largura - lado) / 2f;
        FigmaUI.Imagem(FigmaUI.Ret(Raiz, "FundoChefe", x, 400f, lado, lado), FigmaUI.Arredondado(), new Color(0.55f, 0.1f, 0.18f, 0.85f)).type = Image.Type.Sliced;
        FigmaUI.Cantos(Raiz, x - 14f, 386f, lado + 28f, lado + 28f, 60f);
        if (f != null)
        {
            _retrato = RetratoVivo.Criar(f, 512, true);
            var foto = FigmaUI.Ret(Raiz, "Chefe", x, 400f, lado, lado).gameObject.AddComponent<RawImage>();
            foto.texture = _retrato.Textura;
            foto.raycastTarget = false;
        }

        // Vida do chefe (cheia a cada tentativa).
        _barraFundo = FigmaUI.Barra(Raiz, 87f, 1040f, 855f, 40f, 1f, out _barraCheia);
        _barraCheia.GetComponent<Image>().color = Vermelho;
        _hp = FigmaUI.TextoEm(Raiz, 87f, 1088f, 855f, 46f, "", 34f, FigmaUI.Peso.Negrito);
        _tempo = FigmaUI.TextoEm(Raiz, 87f, 1140f, 855f, 46f, "", 32f, FigmaUI.Peso.Normal);
        _tempo.color = new Color(1, 1, 1, 0.85f);

        FigmaUI.CaixaVidro(Raiz, 87f, 1205f, 855f, 330f);
        _tituloCaixa = FigmaUI.TextoEm(Raiz, 107f, 1220f, 815f, 50f, "How it works", 36f, FigmaUI.Peso.Negrito);
        _participantes = FigmaUI.TextoEm(Raiz, 107f, 1278f, 815f, 245f, "", 30f, FigmaUI.Peso.Normal, TextAlignmentOptions.Top);
        _participantes.textWrappingMode = TextWrappingModes.Normal;

        var botao = FigmaUI.BotaoLargo(Raiz, 87f, 1575f, "Battle!", AoTocarPrincipal);
        _botaoTexto = botao.GetComponentInChildren<TMP_Text>();
        _botaoPrincipal = botao.gameObject;
        // Host na sala: "Start now" (começa antes do tempo) e "Leave" no lugar do botão grande.
        var iniciar = FigmaUI.BotaoBack(Raiz, 87f, 1575f, ComecarAgora, "Start now");
        var sair = FigmaUI.BotaoBack(Raiz, 87f + 855f - 395f, 1575f, AoTocarPrincipal, "Leave");
        _botaoIniciar = iniciar.gameObject;
        _botaoSair = sair.gameObject;
        _textoSair = sair.GetComponentInChildren<TMP_Text>();
        FigmaUI.BotaoLargo(Raiz, 87f, 1720f, "Invite friends", () =>
        {
            if (_sala == null) { AvisoNaTela.Mostrar("Join the raid first, then invite your friends to your group."); return; }
            _indoParaOutra = true;
            TelaAmigos.AbrirParaConvidar(_raid, _ponto);
        });

        // Bag e loja sem sair da raid (curar o parceiro, comprar um Raid Pass...). Volta pela aba "Raid".
        const float e = 0.78f, w = 395f * e;
        FigmaUI.BotaoBack(Raiz, 120f, 1870f, AbrirOutra<TelaBag>, "Items", e);
        FigmaUI.BotaoBack(Raiz, FigmaUI.Largura - 120f - w, 1870f, AbrirOutra<TelaLoja>, "Shop", e);

        if (_ponto != null)
        {
            FigmaUI.BotaoBack(Raiz, 120f, 2034.5f, () => { Raids.Visitada = null; TelaDadosCriptografados.AbrirSemRaid(_ponto); }, "Data", e);
            FigmaUI.BotaoBack(Raiz, FigmaUI.Largura - 120f - w, 2034.5f, Fechar, "Back", e);
        }
        else FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);

        Mostrar();
    }

    private void AbrirOutra<T>() where T : TelaFigma
    {
        if (Dialogo.Aberto) return;
        _indoParaOutra = true;
        Raids.VoltarAoFechar = true; // fechou a Bag/loja: volta para a raid
        Abrir<T>();
    }

    private int Aliados => _sala != null ? Mathf.Max(0, _sala.Membros.Count - 1) : 0;

    private void Mostrar()
    {
        var vencida = Raids.Vencida(_raid);
        FigmaUI.AtualizarBarra(_barraFundo, _barraCheia, vencida ? 0f : 1f);
        _hp.text = vencida ? "BOSS DEFEATED!" : $"Boss HP: {Raids.HpDaLuta(_raid, Aliados)}" + (Aliados > 0 ? $"  (+{Aliados * 50}% for your group)" : "");

        if (_sala != null) MostrarSala();
        else
        {
            _tituloCaixa.text = "How it works";
            _participantes.text = vencida
                ? "You beat this raid boss! The rewards are already in your Bag."
                : Raids.Paga(_raid)
                    ? "You already used a Raid Pass here: try again as many times as you want while the raid lasts.\n<alpha=#99>Each try starts with the boss at full HP."
                    : "Use a Raid Pass to join. Beat the boss before the time runs out to get the rewards right away.\n" +
                      "<alpha=#99>Lost? Try again for free (same raid). Invite friends to fight together.";
        }
        AtualizarBotao();
    }

    private GameObject _botaoPrincipal, _botaoIniciar, _botaoSair;
    private TMP_Text _textoSair;

    /// <summary>Host: começa a raid agora, sem esperar o tempo da sala acabar.</summary>
    private void ComecarAgora()
    {
        if (_sala == null || !_sala.SouHost || _comecou) return;
        Raids.ComecarAgora(_raid, _sala);
        AvisoNaTela.Mostrar(_sala.Membros.Count > 1 ? "Starting the raid with your group!" : "Starting the raid!");
        AtualizarBotao();
    }

    private void AtualizarBotao()
    {
        var host = _sala != null && _sala.SouHost && !_comecou && !Raids.Vencida(_raid);
        if (_botaoPrincipal.activeSelf == host) _botaoPrincipal.SetActive(!host);
        if (_botaoIniciar.activeSelf != host) { _botaoIniciar.SetActive(host); _botaoSair.SetActive(host); }
        if (host) _textoSair.text = $"Leave · {_sala.Resta / 60}:{_sala.Resta % 60:00}";
        if (Raids.Vencida(_raid)) _botaoTexto.text = "Raid cleared";
        else if (_entrando) _botaoTexto.text = "Joining...";
        else if (_sala != null) _botaoTexto.text = $"Starts in {_sala.Resta / 60}:{_sala.Resta % 60:00} · Leave";
        else if (Raids.Paga(_raid)) _botaoTexto.text = "Try again (free)";
        else _botaoTexto.text = "Join raid (1 Raid Pass)";
    }

    /// <summary>Quem está na sala e quanto falta para a luta começar.</summary>
    private void MostrarSala()
    {
        _tituloCaixa.text = $"Raid group ({_sala.Membros.Count}/{Raids.MaxNaSala})  ·  starts in {_sala.Resta / 60}:{_sala.Resta % 60:00}";
        var sb = new System.Text.StringBuilder();
        foreach (var m in _sala.Membros)
        {
            var f = CatalogoDigimon.Buscar(m.Especie);
            var host = m.Uid == _sala.Host ? "  <color=#FFD54D>(host)</color>" : "";
            sb.AppendLine($"{(m.SouEu ? "You" : m.Nome)}{host}  —  {(f != null ? f.Name.Trim() : m.Especie)}");
        }
        if (_sala.Membros.Count <= 1)
            sb.AppendLine(_sala.SouHost
                ? "<alpha=#99>Invite friends: everyone fights together when the timer ends, or tap Start now."
                : "<alpha=#99>Everyone fights together when the timer ends or the host starts the raid.");
        _participantes.text = sb.ToString();
    }

    private IEnumerator EntrarNaSala()
    {
        _entrando = true;
        AtualizarBotao();
        Raids.SalaRaid sala = null;
        string erro = null;
        yield return Raids.EntrarNaSala(_raid, (s, e) => { sala = s; erro = e; });
        _entrando = false;
        if (sala == null)
        {
            Raids.DevolverPasse(_passe, _raid);
            _passe = null;
            AvisoNaTela.Mostrar(erro ?? "Couldn't join the raid. Try again.");
        }
        else
        {
            Raids.MeuGrupo = new Raids.Grupo { Raid = _raid, Sala = sala, Passe = _passe };
            Raids.Marcar(_raid); // paga: vira aba e as próximas tentativas são grátis
            AvisoNaTela.Mostrar(_passe == "gratis" ? "Used your free daily Raid Pass." : _passe == "item" ? "Used 1 Raid Pass." : "Joined again (no pass needed).");
            _passe = null;
        }
        Mostrar();
    }

    private IEnumerator LerSala()
    {
        _lendoSala = true;
        Raids.SalaRaid lida = null;
        yield return Raids.LerSala(_raid, _sala?.Host, s => lida = s);
        _lendoSala = false;
        var g = Grupo;
        if (lida != null && g != null && !_comecou)
        {
            var eu = g.Sala.Membros.Find(m => m.SouEu);
            if (!lida.Membros.Exists(m => m.SouEu) && eu != null) lida.Membros.Insert(0, eu); // ainda gravando
            lida.Inicio = System.Math.Min(lida.Inicio, g.Sala.Inicio); // o início só adianta (o host pode ter começado antes)
            g.Sala = lida;
            Mostrar();
        }
    }

    /// <summary>A contagem acabou: todos da sala lutam juntos.</summary>
    private IEnumerator Comecar()
    {
        _comecou = true;
        var g = Grupo;
        if (g == null) yield break;
        if (Rede.Online)
        {
            Raids.SalaRaid lida = null;
            yield return Raids.LerSala(_raid, g.Sala.Host, s => lida = s);
            if (lida != null)
            {
                var eu = g.Sala.Membros.Find(m => m.SouEu);
                if (!lida.Membros.Exists(m => m.SouEu) && eu != null) lida.Membros.Insert(0, eu);
                lida.Inicio = System.Math.Min(lida.Inicio, g.Sala.Inicio); // o início só adianta (o host pode ter começado antes)
                g.Sala = lida;
            }
        }
        if (Raids.BatalharEmGrupo(_raid, g.Sala)) Fechar();
        else _comecou = false;
    }

    /// <summary>Sai da sala antes de começar: tira o nome dela e devolve o passe (se gastou um nesta entrada).</summary>
    private void SairDaSala()
    {
        if (Grupo == null || _comecou) return;
        var devolve = Grupo.Passe == "gratis" || Grupo.Passe == "item";
        Raids.SairDoGrupo();
        AvisoNaTela.Mostrar(devolve ? "You left the group. Your Raid Pass was returned." : "You left the group.");
    }

    private void Update()
    {
        if (_raid == null) return;
        if (Time.unscaledTime > _proximoRelogio)
        {
            _proximoRelogio = Time.unscaledTime + 0.5f;
            var r = _raid.Resta;
            var lugar = string.IsNullOrEmpty(_raid.Lugar) ? "" : $"{_raid.Lugar}  ·  ";
            _tempo.text = (r.TotalSeconds > 0 ? $"{lugar}Ends in {(int)r.TotalMinutes}:{r.Seconds:00}" : "This raid has ended.") +
                          (Raids.Paga(_raid) ? "  ·  Retries: free" : $"  ·  Raid Passes: {Raids.Passes}");
            if (_sala != null) { MostrarSala(); AtualizarBotao(); }
        }
        if (_sala != null && !_comecou)
        {
            if (_sala.Resta <= 0) { StartCoroutine(Comecar()); return; }
            if (Rede.Online && !_lendoSala && Time.unscaledTime > _proximaSala)
            {
                _proximaSala = Time.unscaledTime + 3f;
                StartCoroutine(LerSala());
            }
        }
    }

    private void AoTocarPrincipal()
    {
        if (Raids.Vencida(_raid) || _entrando || _comecou) return;
        if (_sala != null) { SairDaSala(); Mostrar(); return; }
        if (!_raid.Ativa) { AvisoNaTela.Mostrar("This raid has ended."); return; }
        var parceiro = PerfilJogador.Atual.Parceiro;
        if (parceiro?.Ficha == null) return;
        CuidadoDigimon.Atualizar(parceiro);
        if (parceiro.vida <= 0.001f) { AvisoNaTela.Mostrar($"{parceiro.Ficha.Name.Trim()} has no HP left! Heal it first (Items)."); return; }
        if (_raid.Resta.TotalSeconds < Raids.TempoSala + 30) { AvisoNaTela.Mostrar("This raid is about to end."); return; }
        if (Raids.MeuGrupo != null) Raids.SairDoGrupo(); // estava no grupo de outra raid: sai (o passe volta)
        _passe = Raids.GastarPasse(_raid);
        if (_passe == null) { AvisoNaTela.Mostrar("You need a Raid Pass. You get 1 free every day (or buy one in the Shop)."); return; }
        StartCoroutine(EntrarNaSala());
    }

    public override void Fechar()
    {
        // Fechou de verdade (Back/X): não volta mais para cá sozinho. Trocou por outra tela (Bag, loja...): continua "visitada".
        if (!_indoParaOutra && !Substituindo && Raids.Visitada == _raid) { Raids.Visitada = null; Raids.PontoVisitado = null; }
        base.Fechar();
    }

    protected override void OnDestroy()
    {
        // (o grupo continua: convidando amigos ou no mapa, a luta começa quando a contagem acabar)
        if (_passe != null) { Raids.DevolverPasse(_passe, _raid); _passe = null; } // fechou no meio da entrada
        base.OnDestroy();
        if (_retrato != null) Destroy(_retrato.gameObject);
    }
}
