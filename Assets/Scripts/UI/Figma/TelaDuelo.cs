using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Popup do duelo com um amigo (mesmo visual do convite de raid):
/// - <see cref="Desafiar"/>: manda o desafio e espera o amigo aceitar (botão Cancel).
/// - <see cref="Receber"/>: um amigo desafiou; Accept vai para a arena, Decline recusa.
/// </summary>
public class TelaDuelo : TelaFigma
{
    private const float X = 79f, Y = 560f, W = 872f, H = 877f;

    private RectTransform _painel;
    private TMP_Text _status;
    private RetratoVivo _retrato;
    private bool _cancelado, _respondeu;
    private Duelos.Convite _convite;
    private float _expiraEm;

    /// <summary>Desafia o amigo (abre o popup e espera a resposta).</summary>
    public static void Desafiar(Amigos.Ficha amigo)
    {
        var t = Abrir<TelaDuelo>();
        t.Montar($"Duel {amigo.Nome}!", CatalogoDigimon.Buscar(amigo.Parceiro), $"Lv {amigo.Nivel}  ·  {(amigo.Online ? "Online" : amigo.VistoTexto)}");
        t.Botao("Cancel", () => { t._cancelado = true; Abrir<TelaAmigos>(); }, true);
        // Roda fora da tela: se ela fechar (tela destruída), o desafio é cancelado na nuvem.
        Rede.Rodar(Duelos.Desafiar(amigo, s => { if (t != null && t._status != null) t._status.text = s; }, () => t == null || t._cancelado,
            (id, oponente) => { if (t != null) t._respondeu = true; Duelos.Comecar(id, oponente, true); }));
    }

    /// <summary>Um amigo desafiou: mostra o Digimon dele e Accept / Decline.</summary>
    public static void Receber(Duelos.Convite c)
    {
        var t = Abrir<TelaDuelo>();
        t._convite = c;
        t._expiraEm = Time.realtimeSinceStartup + Mathf.Max(5f, Duelos.TempoConvite - (Rede.Agora - c.Em));
        var f = c.Digimon?.Ficha;
        t.Montar($"{c.DeNome} challenges you!", f, f != null ? $"{f.Name.Trim()}  ·  DP {CrescimentoDigimon.DP(c.Digimon)}" : "");
        t.Botao("Accept", t.Aceitar, false);
        t.Botao("Decline", () => { t._respondeu = true; Duelos.Recusar(c); t.Fechar(); }, true);
    }

    protected override void Construir()
    {
        var veu = FigmaUI.Ret(Raiz, "Veu", 0, 0, 1, 1);
        FigmaUI.TelaCheia(veu);
        FigmaUI.Imagem(veu, null, new Color(0, 0, 0, 0.5f)).raycastTarget = true;
    }

    private void Montar(string titulo, DigimonBase ficha, string detalhe)
    {
        var sprite = FigmaUI.S("painel_recompensa");
        FigmaUI.Imagem(FigmaUI.Ret(Raiz, "Borda", X - 4f, Y - 4f, W + 8f, H + 8f), sprite, Color.white);
        _painel = FigmaUI.Ret(Raiz, "Painel", X, Y, W, H);
        FigmaUI.Imagem(_painel, sprite);

        FigmaUI.TextoLocal(_painel, 40f, 95f, W - 80f, 60f, titulo, 46f, FigmaUI.Peso.Negrito);
        FigmaUI.TextoLocal(_painel, 40f, 160f, W - 80f, 50f, detalhe, 34f, FigmaUI.Peso.Normal).color = new Color(1f, 0.85f, 0.45f);
        if (ficha != null)
        {
            _retrato = RetratoVivo.Criar(ficha, 512, true);
            var foto = FigmaUI.Local(_painel, "Digimon", (W - 380f) / 2f, 220f, 380f, 380f).gameObject.AddComponent<RawImage>();
            foto.texture = _retrato.Textura;
            foto.raycastTarget = false;
        }
        var meu = PerfilJogador.Atual.Parceiro;
        _status = FigmaUI.TextoLocal(_painel, 40f, 610f, W - 80f, 90f,
            meu?.Ficha != null ? $"Your {meu.Ficha.Name.Trim()} (DP {CrescimentoDigimon.DP(meu)}) will fight." : "You need a partner to duel.", 32f, FigmaUI.Peso.Normal);
        _status.textWrappingMode = TextWrappingModes.Normal;
    }

    private void Botao(string rotulo, System.Action aoTocar, bool direita)
    {
        const float e = 0.8f, w = 395f * e;
        var x = direita ? X + W - 60f - w : X + 60f;
        FigmaUI.BotaoBack(Raiz, x, Y + 710f, aoTocar, rotulo, e);
    }

    private void Aceitar()
    {
        if (_respondeu || _convite == null) return;
        _respondeu = true;
        _status.text = "Connecting...";
        var c = _convite;
        StartCoroutine(Duelos.Aceitar(c, erro =>
        {
            if (erro != null) { AvisoNaTela.Mostrar(erro); Fechar(); return; }
            var op = Duelos.Oponente(UnityEngine.JsonUtility.ToJson(c.Digimon), c.DeNome, c.De);
            if (op == null) { AvisoNaTela.Mostrar("Couldn't load your friend's partner."); Fechar(); return; }
            Duelos.Comecar(c.Id, op, false);
        }));
    }

    private void Update()
    {
        // Convite recebido: some sozinho quando o tempo do desafio acaba.
        if (_convite == null || _respondeu || _status == null) return;
        var resta = Mathf.CeilToInt(_expiraEm - Time.realtimeSinceStartup);
        if (resta <= 0) { AvisoNaTela.Mostrar("The duel challenge expired."); Fechar(); return; }
        var meu = PerfilJogador.Atual.Parceiro;
        _status.text = (meu?.Ficha != null ? $"Your {meu.Ficha.Name.Trim()} (DP {CrescimentoDigimon.DP(meu)}) will fight." : "You need a partner to duel.")
                       + $"\nAnswer in {resta}s";
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        _cancelado = !_respondeu; // fechou a tela esperando: cancela o desafio
        if (_retrato != null) Destroy(_retrato.gameObject);
    }
}
