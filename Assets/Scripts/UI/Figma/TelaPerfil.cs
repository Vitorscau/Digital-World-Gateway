using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tela "Profile" (Figma: Frame 32): nível e EXP do Tamer, foto do parceiro com nível e EXP, botões Moves e Back.
/// A área do Digimon tem duas páginas: arrastando para o lado (ou pelas setas / botão Moves) sai a foto e entram os
/// status e as técnicas dele.
/// A mesma tela, sem o bloco do Tamer, é a página de um Digimon do Storage (<see cref="TelaDigimon"/>).
/// </summary>
public class TelaPerfil : TelaFigma
{
    private TMP_Text _tamerNivel, _tamerXp, _parceiroNome, _parceiroDP, _parceiroAtivo, _detalhes;
    private RectTransform _barraTamer, _cheioTamer;
    private RawImage _foto;
    private Image _tipo;
    private TMP_Text _rotuloParceiro;

    // Páginas da área do Digimon (0 = foto, 1 = status e técnicas).
    private RectTransform _pagina1, _pagina2;
    private PaginasArrastaveis _paginas;
    private GameObject _setaEsquerda, _setaDireita;
    private float _topo, _fim; // área das páginas (coordenadas do Figma)

    /// <summary>Digimon mostrado (no Profile, o parceiro atual).</summary>
    protected virtual DigimonSalvo Mostrado => PerfilJogador.Atual.Parceiro;

    /// <summary>false = página de Digimon (sem o bloco do Tamer).</summary>
    protected virtual bool ComTamer => true;

    protected override void Construir()
    {
        FigmaUI.Fundo(Raiz);

        // Título e divisor (padding de 120 no topo, espaços de 40).
        FigmaUI.TextoEm(Raiz, 0, 120f, FigmaUI.Largura, 42f, ComTamer ? "Profile" : "Digimon", 48f, FigmaUI.Peso.Negrito, sombra: false);
        FigmaUI.Divisor(Raiz, 202f);

        // Sem o Tamer, tudo sobe o tamanho do bloco dele (404).
        var sobe = 0f;
        if (ComTamer)
        {
            // Tamer (bloco de 324 em y = 242)
            FigmaUI.TextoEm(Raiz, 0, 242f + 58f, FigmaUI.Largura, 58f, "Tamer", 64f, FigmaUI.Peso.Negrito);
            _tamerNivel = FigmaUI.TextoEm(Raiz, 0, 242f + 135f, FigmaUI.Largura, 58f, "", 48f, FigmaUI.Peso.Negrito);
            _barraTamer = FigmaUI.Barra(Raiz, 128.5f, 242f + 212f, 772f, 54f, 0f, out _cheioTamer);
            _tamerXp = FigmaUI.TextoEm(Raiz, 128.5f, 242f + 266f, 772f, 58f, "", 40f, FigmaUI.Peso.Normal, TextAlignmentOptions.Right);
            FigmaUI.Divisor(Raiz, 606f);
            // Amigos (código de amigo, pedidos e lista), no canto do bloco do Tamer.
            FigmaUI.BotaoBack(Raiz, FigmaUI.Largura - 60f - 395f * 0.55f, 242f + 40f, () => Abrir<TelaAmigos>(), "Friends", 0.55f);
        }
        else sobe = 404f;

        var nomeY = 1532f - sobe;
        _topo = 646f - sobe;
        _fim = nomeY + 189f;

        // Área de arrasto atrás das páginas (transparente, só pega o dedo).
        var area = FigmaUI.Ret(Raiz, "ArrastarPaginas", 0, _topo, FigmaUI.Largura, _fim - _topo);
        FigmaUI.Imagem(area, null, new Color(0, 0, 0, 0)).raycastTarget = true;
        _paginas = area.gameObject.AddComponent<PaginasArrastaveis>();

        _pagina1 = NovaPagina("Pagina_Digimon");
        _pagina2 = NovaPagina("Pagina_Status");

        // ---------------- Página 1: foto, nome e EXP
        // Partner (título em y = 646, caixa de 748 em y = 744). Na página de Digimon o título vira estágio, tipo e elemento.
        if (ComTamer) FigmaUI.TextoEm(_pagina1, 0, 646f, FigmaUI.Largura, 58f, "Partner", 64f, FigmaUI.Peso.Negrito);
        else _detalhes = FigmaUI.TextoEm(_pagina1, 0, 646f - sobe, FigmaUI.Largura, 58f, "", 44f, FigmaUI.Peso.Negrito);
        const float caixaX = (FigmaUI.Largura - 704f) / 2f;
        var caixaY = 744f + 32f - sobe;
        FigmaUI.CaixaVidro(_pagina1, caixaX, caixaY, 704f, 704f);
        FigmaUI.Cantos(_pagina1, caixaX + 38.7f, caixaY + 32.9f, 704f - 77.4f, 704f - 65.8f);
        var foto = FigmaUI.Ret(_pagina1, "Foto", caixaX + 77f, caixaY + 70f, 550f, 550f);
        _foto = foto.gameObject.AddComponent<RawImage>();
        _foto.raycastTarget = false;
        // Só o tipo (Vírus/Data/Vacina/Free), na cor do elemento, no canto de cima à direita da caixa.
        _tipo = FigmaUI.Imagem(FigmaUI.Ret(_pagina1, "Tipo", caixaX + 704f - 130f, caixaY + 50f, 80f, 80f), null);
        _tipo.preserveAspect = true;

        // Nome em cima da imagem (dentro da caixa); embaixo da imagem, o DP com o mesmo tamanho do nome e há quanto
        // tempo o Digimon está ativo (desde que chocou ou foi baixado).
        _parceiroNome = FigmaUI.TextoEm(_pagina1, caixaX, caixaY + 14f, 704f, 58f, "", 48f, FigmaUI.Peso.Negrito);
        _parceiroDP = FigmaUI.TextoEm(_pagina1, 0, nomeY, FigmaUI.Largura, 58f, "", 48f, FigmaUI.Peso.Negrito);
        _parceiroAtivo = FigmaUI.TextoEm(_pagina1, 0, nomeY + 80f, FigmaUI.Largura, 58f, "", 40f, FigmaUI.Peso.Normal);

        // ---------------- Setas e pontinhos das páginas
        var setaY = caixaY + 352f - 60f;
        _setaEsquerda = Seta(16f, setaY, "<", () => _paginas.Ir(0));
        _setaDireita = Seta(FigmaUI.Largura - 16f - 64f, setaY, ">", () => _paginas.Ir(1));
        var pontos = new Image[2];
        for (var i = 0; i < 2; i++)
        {
            var p = FigmaUI.Ret(Raiz, "Ponto" + i, FigmaUI.Largura / 2f - 28f + i * 38f, nomeY + 196f, 18f, 18f);
            pontos[i] = FigmaUI.Imagem(p, FigmaUI.Arredondado());
            pontos[i].type = Image.Type.Sliced;
            pontos[i].pixelsPerUnitMultiplier = 1.25f; // cantos maiores que o ponto: vira bolinha
        }
        _paginas.Paginas = new[] { _pagina1, _pagina2 };
        _paginas.Pontos = pontos;
        _paginas.AoMudar = AoMudarPagina;
        AoMudarPagina(0);

        FigmaUI.Divisor(Raiz, nomeY + 229f);

        const float botaoX = (FigmaUI.Largura - 855f) / 2f;
        if (ComTamer)
        {
            FigmaUI.BotaoLargo(Raiz, botaoX, 1846f, "Moves", AlternarPagina);
        }
        else
        {
            // Página de Digimon: escolher como parceiro, status/técnicas e voltar ao Storage.
            var primeiroBotao = nomeY + 314f;
            var b = FigmaUI.BotaoLargo(Raiz, botaoX, primeiroBotao, "Set as Partner", EscolherParceiro);
            _rotuloParceiro = b.GetComponentInChildren<TMP_Text>();
            FigmaUI.BotaoLargo(Raiz, botaoX, primeiroBotao + 173f, "Moves", AlternarPagina);
        }
        if (ComTamer)
        {
            // Digidex e Conquistas dos lados do Back.
            const float e = 0.78f, w = 395f * e;
            FigmaUI.BotaoBack(Raiz, 40f, 2019.5f + 15f, () => Abrir<TelaDigidex>(), "Digidex", e);
            FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - w) / 2f, 2019.5f + 15f, Voltar, "Back", e);
            FigmaUI.BotaoBack(Raiz, FigmaUI.Largura - 40f - w, 2019.5f + 15f, () => Abrir<TelaConquistas>(), "Achievements", e);
        }
        else FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2019.5f, Voltar);

        AoMudarPerfil();
    }

    private RectTransform NovaPagina(string nome)
    {
        var rt = FigmaUI.Ret(Raiz, nome, 0, 0, 1, 1);
        FigmaUI.Esticar(rt);
        return rt;
    }

    private GameObject Seta(float x, float y, string simbolo, System.Action aoTocar)
    {
        var rt = FigmaUI.Ret(Raiz, "Seta" + simbolo, x, y, 64f, 120f);
        var t = FigmaUI.Texto(rt, simbolo, 64f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center);
        t.richText = false; // "<" sem virar tag
        FigmaUI.Esticar(t.rectTransform);
        FigmaUI.BotaoEm(rt, aoTocar);
        return rt.gameObject;
    }

    private void AlternarPagina() => _paginas.Ir(_paginas.Atual == 0 ? 1 : 0);

    private void AoMudarPagina(int pagina)
    {
        if (_setaEsquerda != null) _setaEsquerda.SetActive(pagina > 0);
        if (_setaDireita != null) _setaDireita.SetActive(pagina == 0);
    }

    protected virtual void Voltar() => Fechar();

    protected override void AoMudarPerfil()
    {
        var p = PerfilJogador.Atual;
        if (ComTamer)
        {
            var xpProx = PerfilJogador.XpParaProximoNivel(p.nivel);
            _tamerNivel.text = $"{p.nome} {p.nivel} Level";
            _tamerXp.text = $"{p.xp}/{xpProx}";
            FigmaUI.AtualizarBarra(_barraTamer, _cheioTamer, (float)p.xp / xpProx);
        }

        var d = Mostrado;
        var ficha = d?.Ficha;
        // Sem nível (estilo Next Order): nome, DP e há quanto tempo está ativo.
        _parceiroNome.text = d != null ? (ficha != null ? ficha.Name.Trim() : d.especie) : "-";
        _parceiroDP.text = d != null && ficha != null ? $"DP {CrescimentoDigimon.DP(d)}" : "";
        _parceiroAtivo.text = d != null ? TextoAtivo(d) : "";
        _foto.texture = RetratoDigimon.Obter(ficha);
        _foto.color = _foto.texture != null ? Color.white : new Color(1, 1, 1, 0);
        _tipo.sprite = TelaStorage.IconeTipo(ficha);
        _tipo.enabled = _tipo.sprite != null;

        if (_detalhes != null)
            _detalhes.text = ficha != null ? $"{NomeEstagio(ficha.Stage)}  ·  {ficha.Type}  ·  {ficha.Atribute}" : "";
        if (_rotuloParceiro != null)
            _rotuloParceiro.text = d != null && d.id == p.parceiroId ? "Current Partner" : "Set as Partner";

        // Página de status: refaz com os dados novos (ex.: subiu de nível).
        MontarStatus();
    }

    private void EscolherParceiro()
    {
        var d = Mostrado;
        var p = PerfilJogador.Atual;
        if (d == null || d.id == p.parceiroId) return;
        p.DefinirParceiro(d);
        var controlador = FindFirstObjectByType<DigimonController>();
        if (controlador != null && d.Ficha != null) controlador.SetDigimon(d.Ficha);
        AvisoNaTela.Mostrar($"{(d.Ficha != null ? d.Ficha.Name.Trim() : d.especie)} is now your partner!");
        AoMudarPerfil();
    }

    /// <summary>"Active for 37h": horas desde que o Digimon chocou ou foi baixado.</summary>
    private static string TextoAtivo(DigimonSalvo d)
    {
        var desde = d.capturadoEm > 0 ? d.capturadoEm : d.nasceuEm;
        if (desde <= 0) return "";
        var horas = Mathf.Max(0, (int)((System.DateTimeOffset.UtcNow.ToUnixTimeSeconds() - desde) / 3600));
        return $"Active for {horas}h";
    }

    private static string NomeEstagio(DigimonStage e) => e == DigimonStage.InTraining ? "In-Training" : e.ToString();

    // ------------------------------------------------------------ Página 2: status e técnicas

    private const float PainelX = 87f, PainelLargura = 855f, LinhaStatus = 66f;

    private void MontarStatus()
    {
        var ativa = _pagina2.gameObject.activeSelf;
        _pagina2.gameObject.SetActive(true);
        // Tira as peças antigas na hora (o Destroy só acontece no fim do quadro).
        foreach (var c in _pagina2.Cast<Transform>().ToList()) { c.SetParent(null, false); Destroy(c.gameObject); }

        var d = Mostrado;
        var ficha = d?.Ficha;
        FigmaUI.TextoEm(_pagina2, 0, _topo, FigmaUI.Largura, 58f, "Status", ComTamer ? 64f : 44f, FigmaUI.Peso.Negrito);
        if (ficha == null)
        {
            FigmaUI.TextoEm(_pagina2, 0, _topo + 200f, FigmaUI.Largura, 58f, "No data.", 40f, FigmaUI.Peso.Normal);
            _pagina2.gameObject.SetActive(ativa);
            return;
        }

        CuidadoDigimon.Atualizar(d); // HP que voltou com o tempo
        var dados = new Digimon(d);

        // ---- Status (caixa de vidro com 7 linhas: sigla à esquerda; treino, teto do estágio e valor à direita; barra
        // embaixo). HP mostra o HP atual na barra; os outros, quanto do caminho até o teto do estágio já andaram.
        var caixaY = _topo + 98f;
        var caixaAltura = 7 * LinhaStatus + 40f;
        FigmaUI.CaixaVidro(_pagina2, PainelX, caixaY, PainelLargura, caixaAltura);
        var y = caixaY + 20f;
        var hpAtual = CuidadoDigimon.HpAtual(d);
        var hpMax = CuidadoDigimon.HpMaximo(d);
        LinhaDeStatus(y, "HP", $"{hpAtual}/{hpMax}", hpMax > 0 ? (float)hpAtual / hpMax : 0f, d, StatusTreino.Physical); y += LinhaStatus;
        LinhaDeStatus(y, "SP", $"{dados.MaxMp}", Prog(d, StatusTreino.Wisdom), d, StatusTreino.Wisdom); y += LinhaStatus;
        LinhaDeStatus(y, "ATK", $"{dados.Offense}", Prog(d, StatusTreino.Offense), d, StatusTreino.Offense); y += LinhaStatus;
        LinhaDeStatus(y, "DEF", $"{dados.Defense}", Prog(d, StatusTreino.Defense), d, StatusTreino.Defense); y += LinhaStatus;
        LinhaDeStatus(y, "INT", $"{dados.Brains}", Prog(d, StatusTreino.Brains), d, StatusTreino.Brains); y += LinhaStatus;
        LinhaDeStatus(y, "SPI", $"{dados.Spirit}", Prog(d, StatusTreino.Spirit), d, StatusTreino.Spirit); y += LinhaStatus;
        LinhaDeStatus(y, "SPD", $"{dados.Speed}", Prog(d, StatusTreino.Speed), d, StatusTreino.Speed);

        // Jeito de lutar e amizade, logo abaixo da caixa.
        var infoY = caixaY + caixaAltura + 12f;
        FigmaUI.TextoEm(_pagina2, PainelX, infoY, PainelLargura, 44f,
            $"DP {CrescimentoDigimon.DP(dados)}  ·  {dados.Personalidade}  ·  Friendship {d.amizade}", 34f, FigmaUI.Peso.Normal);

        // ---- Técnicas (caixa com rolagem até o fim da área)
        var golpesY = infoY + 62f;
        var golpesAltura = _fim - golpesY;
        var painel = FigmaUI.CaixaVidro(_pagina2, PainelX, golpesY, PainelLargura, golpesAltura);
        var titulo = FigmaUI.Texto(painel, "Moves", 40f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center);
        titulo.rectTransform.anchorMin = new Vector2(0, 1);
        titulo.rectTransform.anchorMax = new Vector2(1, 1);
        titulo.rectTransform.pivot = new Vector2(0.5f, 1);
        titulo.rectTransform.anchoredPosition = new Vector2(0, -16);
        titulo.rectTransform.sizeDelta = new Vector2(0, 54);

        var areaLista = FigmaUI.Local(painel, "Lista", 40f, 76f, PainelLargura - 80f, golpesAltura - 96f);
        var lista = Rolagem(areaLista);
        var layout = lista.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        // O que ele usa na arena agora (mesmo cálculo da batalha).
        var nomes = new HashSet<string>();
        foreach (var t in Tecnica.Repertorio(dados))
        {
            nomes.Add(t.Nome);
            Linha(lista, t.Nome, Descrever(t), true);
        }
        // Golpes da ficha que ainda vai aprender.
        if (ficha.LearnableMoves != null)
            foreach (var g in ficha.LearnableMoves.Where(g => g != null && g.movebase != null && g.level > dados.Level).OrderBy(g => g.level))
            {
                var t = Tecnica.DeGolpe(g.movebase);
                if (t == null || !nomes.Add(t.Nome)) continue;
                Linha(lista, t.Nome, $"Learns as it grows stronger  ·  {Descrever(t)}", false);
            }

        _pagina2.gameObject.SetActive(ativa);
    }

    private static float Prog(DigimonSalvo d, StatusTreino t) => CuidadoDigimon.Treino(d, t) / 100f;

    /// <param name="treino">Treino que melhora este status (mostra "Offense · limit 85" ao lado do valor); null = sem treino.</param>
    private void LinhaDeStatus(float y, string nome, string valor, float barra, DigimonSalvo d, StatusTreino? treino)
    {
        const float x = PainelX + 40f, w = PainelLargura - 80f;
        FigmaUI.TextoEm(_pagina2, x, y, w, 42f, nome, 36f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left);
        var texto = treino.HasValue
            ? $"<size=25><alpha=#B0>{CuidadoDigimon.Nome(treino.Value)} · limit {CrescimentoDigimon.TetoNaLuta(d, CrescimentoDigimon.DoTreino(treino.Value))}</size><alpha=#FF>   {valor}"
            : valor;
        FigmaUI.TextoEm(_pagina2, x, y, w, 42f, texto, 36f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Right);
        FigmaUI.Barra(_pagina2, x, y + 45f, w, 14f, Mathf.Clamp01(barra), out _);
    }

    /// <summary>Área com rolagem vertical que deixa o arrasto de lado trocar de página.</summary>
    private RectTransform Rolagem(RectTransform area)
    {
        area.gameObject.AddComponent<RectMask2D>();
        var fundo = area.gameObject.AddComponent<Image>();
        fundo.color = new Color(0, 0, 0, 0);
        var conteudo = FigmaUI.Local(area, "Conteudo", 0, 0, area.sizeDelta.x, 0);
        conteudo.anchorMin = new Vector2(0, 1);
        conteudo.anchorMax = new Vector2(1, 1);
        conteudo.sizeDelta = new Vector2(0, 0);
        conteudo.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sr = area.gameObject.AddComponent<RolagemPaginas>();
        sr.Paginas = _paginas;
        sr.content = conteudo;
        sr.horizontal = false;
        sr.movementType = ScrollRect.MovementType.Clamped;
        sr.scrollSensitivity = 40f;
        return conteudo;
    }

    private static string Descrever(Tecnica t)
    {
        if (t.Basica) return $"Basic attack  ·  Power {t.Poder}  ·  No SP";
        var tipo = t.Tipo == TipoTecnica.Fisica ? "Physical" : t.Tipo == TipoTecnica.Magica ? "Ranged" : "Support";
        var poder = t.Tipo == TipoTecnica.Suporte ? "" : $"  ·  Power {t.Poder}";
        var elemento = t.Atributo != DigimonAttribute.Neutral ? $"  ·  {t.Atributo}" : "";
        return $"{tipo}{poder}  ·  SP {t.CustoMP}{elemento}";
    }

    private static void Linha(RectTransform lista, string nome, string info, bool aprendido)
    {
        var go = new GameObject("Golpe", typeof(RectTransform));
        var linha = (RectTransform)go.transform;
        linha.SetParent(lista, false);
        go.AddComponent<LayoutElement>().preferredHeight = 92f;

        var n = FigmaUI.Texto(linha, (aprendido ? "" : "<alpha=#88>") + nome, 36f, FigmaUI.Peso.Negrito, TextAlignmentOptions.TopLeft);
        FigmaUI.Esticar(n.rectTransform);
        var i = FigmaUI.Texto(linha, info, 27f, FigmaUI.Peso.Normal, TextAlignmentOptions.BottomLeft, false);
        FigmaUI.Esticar(i.rectTransform);
        i.color = new Color(1, 1, 1, aprendido ? 0.9f : 0.6f);
    }
}

/// <summary>Página de um Digimon do Storage: igual ao Profile, sem o Tamer, com "Set as Partner". Back volta ao Storage.</summary>
public class TelaDigimon : TelaPerfil
{
    private static DigimonSalvo _abrindo;
    private DigimonSalvo _d;

    protected override DigimonSalvo Mostrado => _d;
    protected override bool ComTamer => false;

    public static void Abrir(DigimonSalvo d)
    {
        if (d == null) return;
        _abrindo = d;
        Abrir<TelaDigimon>(); // Construir roda aqui dentro e já lê _abrindo
        _abrindo = null;
    }

    protected override void Construir()
    {
        _d = _abrindo;
        base.Construir();
    }

    protected override void Voltar() => Abrir<TelaStorage>();
}
