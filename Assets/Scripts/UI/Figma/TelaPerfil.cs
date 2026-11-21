using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tela "Profile" (Figma: Frame 32): o Tamer (nome, nível e EXP, com Edit Name e Friends nos cantos) e embaixo a
/// janela do parceiro com o Digimon 3D (como antes), o DP e há quanto tempo está ativo. Tocar no parceiro abre o
/// Digivice (<see cref="TelaParceiro"/>: status, técnicas e Digidex). Embaixo, Achievements e Back.
/// </summary>
public class TelaPerfil : TelaFigma
{
    private TMP_Text _tamerNivel, _tamerXp, _parceiroNome, _parceiroDP, _parceiroAtivo, _tituloFoto;
    private RectTransform _barraTamer, _cheioTamer;
    private RawImage _foto;
    private Image _tipo;
    private RetratoVivo _vivo;      // tema Windows 95: o Digimon 3D animado na janela
    private DigimonBase _fichaViva;

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (_vivo != null) Destroy(_vivo.gameObject); // o modelo 3D vivo fica fora da tela
    }

    protected override void Construir()
    {
        FigmaUI.Fundo(Raiz);

        // Título e divisor (padding de 120 no topo, espaços de 40).
        FigmaUI.TextoEm(Raiz, 0, 120f, FigmaUI.Largura, 42f, "Profile", 48f, FigmaUI.Peso.Negrito, sombra: false);
        FigmaUI.Divisor(Raiz, 202f);

        // ---- Tamer (bloco de 324 em y = 242)
        FigmaUI.TextoEm(Raiz, 0, 242f + 58f, FigmaUI.Largura, 58f, "Tamer", 64f, FigmaUI.Peso.Negrito);
        _tamerNivel = FigmaUI.TextoEm(Raiz, 0, 242f + 135f, FigmaUI.Largura, 58f, "", 48f, FigmaUI.Peso.Negrito);
        _barraTamer = FigmaUI.Barra(Raiz, 128.5f, 242f + 212f, 772f, 54f, 0f, out _cheioTamer);
        _tamerXp = FigmaUI.TextoEm(Raiz, 128.5f, 242f + 266f, 772f, 58f, "", 40f, FigmaUI.Peso.Normal, TextAlignmentOptions.Right);
        FigmaUI.Divisor(Raiz, 606f);
        // Amigos e Editar nome nos cantos do bloco do Tamer (tocar no nome também edita).
        FigmaUI.BotaoBack(Raiz, FigmaUI.Largura - 60f - 395f * 0.55f, 242f + 40f, () => Abrir<TelaAmigos>(),
            Amigos.PedidosPendentes > 0 ? $"Friends ({Amigos.PedidosPendentes})" : "Friends", 0.55f);
        FigmaUI.BotaoBack(Raiz, 60f, 242f + 40f, EditarNome, "Edit Name", 0.55f);
        FigmaUI.BotaoEm(FigmaUI.Ret(Raiz, "TocarNome", 128.5f, 242f + 135f, 772f, 58f), EditarNome).transition = Selectable.Transition.None;

        // ---- Parceiro (título em y = 646, janela de 704 em y = 776)
        FigmaUI.TextoEm(Raiz, 0, 646f, FigmaUI.Largura, 58f, "Partner", 64f, FigmaUI.Peso.Negrito);
        const float caixaX = (FigmaUI.Largura - 704f) / 2f, caixaY = 776f, nomeY = 1532f;
        if (TemaUI.Win95)
        {
            // Janela com o fundo digital e o Digimon 3D se mexendo.
            var janela = FigmaUI.Ret(Raiz, "JanelaFoto", caixaX, caixaY, 704f, 704f);
            var tela = FigmaUI.Janela(janela, "", Fechar, 50f, true);
            _tituloFoto = janela.Find("Titulo/TextoTitulo").GetComponent<TMP_Text>();
            var dentro = FigmaUI.Local(tela, "Tela", 0, 0, 1, 1);
            FigmaUI.Esticar(dentro);
            dentro.offsetMin = new Vector2(4f, 4f);
            dentro.offsetMax = new Vector2(-4f, -4f);
            ChocagemWin95.FundoDigital(dentro);
            var f = FigmaUI.Local(dentro, "Foto", 0, 0, 1, 1);
            FigmaUI.Esticar(f);
            _foto = f.gameObject.AddComponent<RawImage>();
            _foto.raycastTarget = false;
        }
        else
        {
            FigmaUI.CaixaVidro(Raiz, caixaX, caixaY, 704f, 704f);
            FigmaUI.Cantos(Raiz, caixaX + 38.7f, caixaY + 32.9f, 704f - 77.4f, 704f - 65.8f);
            var foto = FigmaUI.Ret(Raiz, "Foto", caixaX + 77f, caixaY + 70f, 550f, 550f);
            _foto = foto.gameObject.AddComponent<RawImage>();
            _foto.raycastTarget = false;
        }
        _tipo = FigmaUI.Imagem(FigmaUI.Ret(Raiz, "Tipo", caixaX + 704f - 130f, caixaY + 50f, 80f, 80f), null);
        _tipo.preserveAspect = true;
        _parceiroNome = FigmaUI.TextoEm(Raiz, caixaX, caixaY + 14f, 704f, 58f, "", 48f, FigmaUI.Peso.Negrito);
        if (TemaUI.Win95) _parceiroNome.gameObject.SetActive(false); // o nome vai na barra de título da janela
        // Tocar no parceiro abre o Digivice (status, técnicas e Digidex).
        FigmaUI.BotaoEm(FigmaUI.Ret(Raiz, "AbrirDigivice", caixaX, caixaY + 60f, 704f, 644f), () => Abrir<TelaParceiro>())
            .transition = Selectable.Transition.None;
        _parceiroDP = FigmaUI.TextoEm(Raiz, 0, nomeY, FigmaUI.Largura, 58f, "", 48f, FigmaUI.Peso.Negrito);
        _parceiroAtivo = FigmaUI.TextoEm(Raiz, 0, nomeY + 80f, FigmaUI.Largura, 58f, "", 40f, FigmaUI.Peso.Normal);
        FigmaUI.Divisor(Raiz, nomeY + 229f);

        // ---- Botões
        const float botaoX = (FigmaUI.Largura - 855f) / 2f;
        FigmaUI.BotaoLargo(Raiz, botaoX, 1846f, "Achievements", () => Abrir<TelaConquistas>());
        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2019.5f, Fechar);

        AoMudarPerfil();
    }

    protected override void AoMudarPerfil()
    {
        var p = PerfilJogador.Atual;
        var xpProx = PerfilJogador.XpParaProximoNivel(p.nivel);
        _tamerNivel.text = $"{p.nome} {p.nivel} Level";
        _tamerXp.text = $"{p.xp}/{xpProx}";
        FigmaUI.AtualizarBarra(_barraTamer, _cheioTamer, (float)p.xp / Mathf.Max(1, xpProx));

        var d = p.Parceiro;
        var ficha = d?.Ficha;
        _parceiroNome.text = d != null ? (ficha != null ? ficha.Name.Trim() : d.especie) : "-";
        _parceiroDP.text = d != null && ficha != null ? $"DP {CrescimentoDigimon.DP(d)}" : "";
        _parceiroAtivo.text = d != null ? TextoAtivo(d) : "";
        if (TemaUI.Win95)
        {
            if (_tituloFoto != null) _tituloFoto.text = _parceiroNome.text;
            // Digimon 3D vivo (corpo inteiro, animado); troca só quando muda de espécie.
            if (ficha != _fichaViva)
            {
                if (_vivo != null) Destroy(_vivo.gameObject);
                _vivo = ficha != null ? RetratoVivo.Criar(ficha, 512, true) : null;
                _fichaViva = ficha;
            }
            _foto.texture = _vivo != null ? _vivo.Textura : null;
        }
        else _foto.texture = RetratoDigimon.Obter(ficha);
        _foto.color = _foto.texture != null ? Color.white : new Color(1, 1, 1, 0);
        _tipo.sprite = TelaStorage.IconeTipo(ficha);
        _tipo.enabled = _tipo.sprite != null;
    }

    /// <summary>"Active for 37h": horas desde que o Digimon chocou ou foi baixado.</summary>
    private static string TextoAtivo(DigimonSalvo d)
    {
        var desde = d.capturadoEm > 0 ? d.capturadoEm : d.nasceuEm;
        if (desde <= 0) return "";
        var horas = Mathf.Max(0, (int)((System.DateTimeOffset.UtcNow.ToUnixTimeSeconds() - desde) / 3600));
        return $"Active for {horas}h";
    }

    // ------------------------------------------------------------ Nome do Tamer

    private GameObject _popupNome;

    /// <summary>Popup para trocar o nome do Tamer (mesmo visual do da introdução), com OK e Cancel.</summary>
    private void EditarNome()
    {
        if (_popupNome != null) return;
        const float x = 79f, y = 560f, w = 872f, h = 620f;
        var grupo = FigmaUI.Ret(Raiz, "EditarNome", 0, 0, FigmaUI.Largura, FigmaUI.Altura);
        _popupNome = grupo.gameObject;
        // Fundo escuro que bloqueia os toques na tela de trás.
        FigmaUI.Imagem(grupo, null, new Color(0, 0, 0, 0.6f)).raycastTarget = true;

        var sprite = FigmaUI.S("painel_recompensa");
        FigmaUI.Imagem(FigmaUI.Ret(grupo, "Borda", x - 4f, y - 4f, w + 8f, h + 8f), sprite, Color.white);
        var painel = FigmaUI.Ret(grupo, "Painel", x, y, w, h);
        FigmaUI.Imagem(painel, sprite);
        painel.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        FigmaUI.Imagem(FigmaUI.Local(painel, "Textura", 0, 0, w, h), FigmaUI.S("textura_pixel"), new Color(1, 1, 1, 0.15f));

        var titulo = FigmaUI.Texto(FigmaUI.Local(painel, "Titulo", 40f, 95f, w - 80f, 70f), "Change your name", 46f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center);
        FigmaUI.Esticar(titulo.rectTransform);
        FigmaUI.Imagem(FigmaUI.Local(painel, "Divisor", 91f, 190f, 690f, 5f), FigmaUI.S("divisor"));

        var campo = TelaStorage.CampoBusca(grupo, y + 250f, null);
        var caixaCampo = (RectTransform)campo.transform.parent;
        FigmaUI.Posicionar(caixaCampo, x + 45f, y + 250f, 947f, 80f);
        caixaCampo.localScale = Vector3.one * ((w - 90f) / 947f);
        campo.placeholder.GetComponent<TMP_Text>().text = "Tamer name";
        campo.characterLimit = 16;
        campo.text = PerfilJogador.Atual.nome ?? "";
        var aviso = FigmaUI.TextoEm(grupo, x, y + 350f, w, 50f, "", 30f, FigmaUI.Peso.Normal);
        aviso.color = new Color(1f, 0.85f, 0.4f);

        const float e = 0.78f, bw = 395f * e;
        FigmaUI.BotaoBack(grupo, x + w / 2f - bw - 20f, y + 450f, () => { Destroy(grupo.gameObject); _popupNome = null; }, "Cancel", e);
        var ok = FigmaUI.BotaoBack(grupo, x + w / 2f + 20f, y + 450f, () =>
        {
            var v = campo.text.Trim();
            if (v.Length == 0) { aviso.text = "Type a name first."; return; }
            var p = PerfilJogador.Atual;
            if (v != p.nome)
            {
                p.nome = v;
                p.Salvar();
                AvisoNaTela.Mostrar($"Your name is now {v}!");
            }
            Destroy(grupo.gameObject);
            _popupNome = null;
            AoMudarPerfil();
        }, "OK", e);
        campo.onSubmit.AddListener(_ => ok.onClick.Invoke());
        campo.ActivateInputField();
    }
}
