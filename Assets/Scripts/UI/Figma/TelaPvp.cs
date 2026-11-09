using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PvP: o parceiro com o DP, as 4 ligas (DP máximo de cada uma; bloqueada se o parceiro passar do limite), a
/// divisão e os pontos da liga escolhida, e os botões Normal / Ranked. A busca de oponente mostra o tempo e, ao
/// achar, um "VS" com o Tamer e o Digimon dele antes de ir para a arena.
/// </summary>
public class TelaPvp : TelaFigma
{
    private int _liga;
    private RectTransform _conteudo;
    private RetratoVivo _retratoOponente;
    private bool _procurando, _cancelar;

    protected override void Construir()
    {
        MontarMolduraComTitulo("PvP Battle");
        var p = PerfilJogador.Atual;
        Pvp.VerificarTemporada(p);
        // Começa na liga mais alta em que o parceiro pode entrar... da mais baixa para cima.
        _liga = System.Array.FindIndex(Pvp.Ligas, l => Pvp.PodeEntrar(l, p.Parceiro));
        if (_liga < 0) _liga = Pvp.Ligas.Length - 1;
        Montar();
    }

    private void Montar()
    {
        if (_conteudo != null) Destroy(_conteudo.gameObject);
        _conteudo = FigmaUI.Ret(Raiz, "Conteudo", 0f, 0f, FigmaUI.Largura, FigmaUI.Altura);
        var c = _conteudo;
        var p = PerfilJogador.Atual;
        var parceiro = p.Parceiro;
        var ficha = parceiro?.Ficha;

        // Parceiro e DP.
        FigmaUI.TextoEm(c, 87f, 210f, 855f, 60f, ficha != null ? $"{ficha.Name.Trim()}   ·   DP {CrescimentoDigimon.DP(parceiro)}" : "No partner", 44f, FigmaUI.Peso.Negrito);
        var t = Pvp.FimDaTemporada;
        FigmaUI.TextoEm(c, 87f, 272f, 855f, 46f, $"Season ends in {t.Days}d {t.Hours}h   ·   Record {p.pvpVitorias}W / {p.pvpPartidas - p.pvpVitorias}L", 30f,
            FigmaUI.Peso.Normal).color = new Color(1, 1, 1, 0.85f);

        // As 4 ligas.
        for (var i = 0; i < Pvp.Ligas.Length; i++)
        {
            var liga = Pvp.Ligas[i];
            var x = 87f + (i % 2) * 435f;
            var y = 345f + (i / 2) * 215f;
            var rt = FigmaUI.Ret(c, "Liga_" + liga.Id, x, y, 420f, 195f);
            FigmaUI.PainelAzul(rt, i == _liga);
            var pode = Pvp.PodeEntrar(liga, parceiro);
            var fundo = rt.GetComponent<Image>();
            fundo.color = i == _liga ? liga.Cor : Color.Lerp(liga.Cor, new Color(0.1f, 0.2f, 0.35f), 0.55f);
            FigmaUI.TextoLocal(rt, 0f, 22f, 420f, 56f, liga.Nome, 38f, FigmaUI.Peso.Negrito);
            FigmaUI.TextoLocal(rt, 0f, 80f, 420f, 46f, liga.TextoLimite, 30f, FigmaUI.Peso.Normal);
            var pts = Pvp.Pontos(p, liga);
            FigmaUI.TextoLocal(rt, 0f, 128f, 420f, 46f, pode ? $"{Pvp.Divisao(pts).nome} · {pts}" : parceiro?.Ficha == null ? "No partner" : "DP too high", 30f, FigmaUI.Peso.Negrito)
                .color = pode ? Pvp.Divisao(pts).cor : new Color(1f, 0.6f, 0.6f);
            if (!pode) rt.gameObject.AddComponent<CanvasGroup>().alpha = 0.6f;
            var indice = i;
            FigmaUI.BotaoEm(rt, () => { if (_procurando) return; _liga = indice; Montar(); });
        }

        // Liga escolhida.
        var atual = Pvp.Ligas[_liga];
        var podeAtual = Pvp.PodeEntrar(atual, parceiro);
        var pontos = Pvp.Pontos(p, atual);
        var div = Pvp.Divisao(pontos);
        FigmaUI.CaixaVidro(c, 87f, 800f, 855f, 330f);
        FigmaUI.TextoEm(c, 107f, 820f, 815f, 60f, atual.Nome, 44f, FigmaUI.Peso.Negrito).color = atual.Cor;
        FigmaUI.TextoEm(c, 107f, 885f, 815f, 70f, $"{div.nome}  —  {pontos} pts", 52f, FigmaUI.Peso.Negrito).color = div.cor;
        var proxima = System.Array.Find(Pvp.Divisoes, d => d.min > pontos);
        var texto = proxima.nome != null ? $"{proxima.min - pontos} pts to {proxima.nome}" : "Top rank!";
        FigmaUI.TextoEm(c, 107f, 965f, 815f, 50f, texto, 32f, FigmaUI.Peso.Normal);
        FigmaUI.TextoEm(c, 107f, 1025f, 815f, 90f,
            podeAtual ? "Normal: no points at stake.  Ranked: win to climb the divisions!"
                : ficha == null ? "Hatch a Digitama and choose a partner first." : $"{ficha.Name.Trim()} is above {atual.DpMaximo} DP. Choose another league or partner.",
            30f, FigmaUI.Peso.Normal).textWrappingMode = TextWrappingModes.Normal;

        var bNormal = FigmaUI.BotaoLargo(c, 87f, 1190f, "Normal match", () => Procurar(false));
        var bRank = FigmaUI.BotaoLargo(c, 87f, 1345f, "Ranked match", () => Procurar(true));
        if (!podeAtual)
            foreach (var b in new[] { bNormal, bRank }) b.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;

        FigmaUI.TextoEm(c, 87f, 1510f, 855f, 140f,
            Rede.Online ? "Matchmaking with Tamers online. If no one is found, you face a rival's saved partner."
                        : "Offline: you face CPU rivals. Sign in with Google to battle other Tamers.",
            30f, FigmaUI.Peso.Normal).textWrappingMode = TextWrappingModes.Normal;

        FigmaUI.BotaoBack(c, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);
    }

    private void Procurar(bool ranqueada)
    {
        if (_procurando) return;
        var p = PerfilJogador.Atual;
        var liga = Pvp.Ligas[_liga];
        if (p.Parceiro?.Ficha == null) { AvisoNaTela.Mostrar("Choose a partner first."); return; }
        if (!Pvp.PodeEntrar(liga, p.Parceiro)) { AvisoNaTela.Mostrar($"Your partner is above {liga.DpMaximo} DP."); return; }
        StartCoroutine(ProcurarRotina(liga, ranqueada));
    }

    private IEnumerator ProcurarRotina(LigaPvp liga, bool ranqueada)
    {
        _procurando = true;
        _cancelar = false;
        // Painel de busca por cima de tudo.
        var painel = FigmaUI.Ret(Raiz, "Busca", 0, 0, 1, 1);
        FigmaUI.TelaCheia(painel);
        FigmaUI.Imagem(painel, null, new Color(0.02f, 0.06f, 0.14f, 0.92f)).raycastTarget = true;
        var area = FigmaUI.Ret(Raiz, "BuscaArea", 0f, 0f, FigmaUI.Largura, FigmaUI.Altura);
        FigmaUI.TextoEm(area, 0f, 600f, FigmaUI.Largura, 70f, ranqueada ? "RANKED MATCH" : "NORMAL MATCH", 52f, FigmaUI.Peso.Negrito).color = liga.Cor;
        FigmaUI.TextoEm(area, 0f, 680f, FigmaUI.Largura, 50f, liga.Nome, 38f, FigmaUI.Peso.Normal);
        var estado = FigmaUI.TextoEm(area, 0f, 900f, FigmaUI.Largura, 60f, "Searching...", 40f, FigmaUI.Peso.Normal);
        var cancelar = FigmaUI.BotaoBack(area, (FigmaUI.Largura - 395f) / 2f, 1500f, () => _cancelar = true, "Cancel");

        OponentePvp oponente = null;
        yield return Pvp.ProcurarOponente(liga, ranqueada, s => estado.text = s, () => _cancelar, o => oponente = o);
        if (_cancelar || oponente == null)
        {
            Destroy(painel.gameObject);
            Destroy(area.gameObject);
            _procurando = false;
            yield break;
        }

        // VS!
        Destroy(cancelar.gameObject);
        estado.text = "";
        var fichaOp = oponente.Digimon.Ficha;
        FigmaUI.TextoEm(area, 0f, 790f, FigmaUI.Largura, 70f, "OPPONENT FOUND!", 50f, FigmaUI.Peso.Negrito);
        var foto = FigmaUI.Ret(area, "Oponente", (FigmaUI.Largura - 520f) / 2f, 880f, 520f, 520f).gameObject.AddComponent<RawImage>();
        if (fichaOp != null)
        {
            _retratoOponente = RetratoVivo.Criar(fichaOp, 512, true);
            foto.texture = _retratoOponente.Textura;
        }
        foto.raycastTarget = false;
        var origem = oponente.Origem == "live" ? "Online now" : oponente.Origem == "ghost" ? "Rival's partner" : "CPU";
        FigmaUI.TextoEm(area, 0f, 1420f, FigmaUI.Largura, 60f, oponente.Nome, 46f, FigmaUI.Peso.Negrito);
        FigmaUI.TextoEm(area, 0f, 1485f, FigmaUI.Largura, 50f,
            $"{fichaOp?.Name.Trim()}  ·  DP {CrescimentoDigimon.DP(oponente.Digimon)}" + (ranqueada ? $"  ·  {oponente.Pontos} pts" : "") + $"  ·  {origem}",
            32f, FigmaUI.Peso.Normal);
        yield return new WaitForSecondsRealtime(2.5f);
        _procurando = false;
        Pvp.Comecar(liga, ranqueada, oponente);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        _cancelar = true;
        if (_retratoOponente != null) Destroy(_retratoOponente.gameObject);
    }
}
