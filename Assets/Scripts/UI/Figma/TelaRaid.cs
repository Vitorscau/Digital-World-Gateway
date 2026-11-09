using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tela de uma raid: o chefe grande (foto 3D), estrelas, a vida compartilhada, quanto tempo falta, quem já lutou
/// e os botões Battle, Invite friends e (depois que o chefe cai) Claim reward.
/// Abre ao tocar num Encrypted Data com raid, por um convite de amigo ou ao voltar da batalha.
/// </summary>
public class TelaRaid : TelaFigma
{
    private static readonly Color Vermelho = new Color(1f, 0.32f, 0.36f);

    private InfoRaid _raid;
    private PontoDados _ponto;
    private EstadoRaid _estado;
    private RetratoVivo _retrato;
    private RectTransform _barraFundo, _barraCheia;
    private TMP_Text _hp, _tempo, _participantes, _botaoTexto;
    private float _proximaLeitura, _proximoRelogio;
    private bool _lendo;

    public static TelaRaid Abrir(InfoRaid raid, PontoDados ponto)
    {
        var tela = Abrir<TelaRaid>();
        tela._raid = raid;
        tela._ponto = ponto;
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

        // Vida compartilhada.
        _barraFundo = FigmaUI.Barra(Raiz, 87f, 1040f, 855f, 40f, 1f, out _barraCheia);
        _barraCheia.GetComponent<Image>().color = Vermelho;
        _hp = FigmaUI.TextoEm(Raiz, 87f, 1088f, 855f, 46f, "HP: ...", 34f, FigmaUI.Peso.Negrito);
        _tempo = FigmaUI.TextoEm(Raiz, 87f, 1140f, 855f, 46f, "", 32f, FigmaUI.Peso.Normal);
        _tempo.color = new Color(1, 1, 1, 0.85f);

        FigmaUI.CaixaVidro(Raiz, 87f, 1205f, 855f, 330f);
        FigmaUI.TextoEm(Raiz, 107f, 1220f, 815f, 50f, "Tamers in this raid", 36f, FigmaUI.Peso.Negrito);
        _participantes = FigmaUI.TextoEm(Raiz, 107f, 1278f, 815f, 245f, Rede.Online ? "Loading..." : "Playing solo (sign in to raid with friends).", 32f,
            FigmaUI.Peso.Normal, TextAlignmentOptions.Top);
        _participantes.textWrappingMode = TextWrappingModes.Normal;

        var botao = FigmaUI.BotaoLargo(Raiz, 87f, 1575f, "Battle!", AoTocarPrincipal);
        _botaoTexto = botao.GetComponentInChildren<TMP_Text>();
        FigmaUI.BotaoLargo(Raiz, 87f, 1730f, "Invite friends", () => TelaAmigos.AbrirParaConvidar(_raid, _ponto));

        if (_ponto != null)
        {
            const float e = 0.78f, w = 395f * e;
            FigmaUI.BotaoBack(Raiz, 120f, 2034.5f, () => TelaDadosCriptografados.AbrirSemRaid(_ponto), "Data", e);
            FigmaUI.BotaoBack(Raiz, FigmaUI.Largura - 120f - w, 2034.5f, Fechar, "Back", e);
        }
        else FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);

        Ler();
    }

    private void Ler()
    {
        if (_lendo) return;
        _lendo = true;
        _proximaLeitura = Time.unscaledTime + 8f;
        StartCoroutine(LerRotina());
    }

    private IEnumerator LerRotina()
    {
        yield return Raids.Estado(_raid, e => _estado = e);
        _lendo = false;
        Mostrar();
    }

    private void Mostrar()
    {
        if (_estado == null) return;
        var prog = _estado.HpMax > 0 ? _estado.Hp / (float)_estado.HpMax : 0f;
        FigmaUI.AtualizarBarra(_barraFundo, _barraCheia, prog);
        _hp.text = _estado.Derrotado ? "BOSS DEFEATED!" : $"HP: {_estado.Hp} / {_estado.HpMax}";

        if (Rede.Online || _estado.Participantes.Count > 0)
        {
            var sb = new System.Text.StringBuilder();
            var n = 0;
            foreach (var (nome, dano) in _estado.Participantes)
            {
                if (++n > 6) { sb.AppendLine($"+{_estado.Participantes.Count - 6} more"); break; }
                sb.AppendLine($"{nome}  —  {dano} dmg");
            }
            _participantes.text = sb.Length > 0 ? sb.ToString() : "No one has battled yet. Be the first!";
        }

        if (Raids.PodeResgatar(_raid, _estado)) _botaoTexto.text = "Claim reward!";
        else if (_estado.Derrotado) _botaoTexto.text = PerfilJogador.Atual.raidsResgatadas.Contains(_raid.Id) ? "Reward claimed" : "Boss defeated";
        else _botaoTexto.text = "Battle!";
    }

    private void Update()
    {
        if (_raid == null) return;
        if (Time.unscaledTime > _proximoRelogio)
        {
            _proximoRelogio = Time.unscaledTime + 0.5f;
            var r = _raid.Resta;
            var lugar = string.IsNullOrEmpty(_raid.Lugar) ? "" : $"{_raid.Lugar}  ·  ";
            _tempo.text = r.TotalSeconds > 0 ? $"{lugar}Ends in {(int)r.TotalMinutes}:{r.Seconds:00}" : "This raid has ended.";
        }
        if (Time.unscaledTime > _proximaLeitura) Ler();
    }

    private void AoTocarPrincipal()
    {
        if (_estado == null) { AvisoNaTela.Mostrar("Loading the raid..."); return; }
        if (Raids.PodeResgatar(_raid, _estado))
        {
            Raids.Resgatar(_raid);
            Mostrar();
            Fechar(); // o popup de recompensa aparece no mapa
            return;
        }
        if (_estado.Derrotado) return;
        if (!_raid.Ativa) { AvisoNaTela.Mostrar("This raid has ended."); return; }
        if (Raids.Batalhar(_raid, _estado)) Fechar();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (_retrato != null) Destroy(_retrato.gameObject);
    }
}
