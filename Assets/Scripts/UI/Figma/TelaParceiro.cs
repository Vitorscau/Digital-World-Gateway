using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tela "Digivice": o parceiro em três páginas — foto, status e técnicas (Moves), trocadas arrastando —, com os botões
/// Moves, Digidex e Back. Arrastando para o lado (ou pelas setas) troca de página; o botão Moves vai direto às técnicas.
/// A mesma tela é a página de um Digimon do Storage (<see cref="TelaDigimon"/>), com "Set as Partner" e "Release".
/// Os dados do Tamer ficam na <see cref="TelaPerfil"/>.
/// </summary>
public class TelaParceiro : TelaFigma
{
    private TMP_Text _parceiroNome, _parceiroDP, _parceiroAtivo, _detalhes;
    private RawImage _foto;
    private TMP_Text _tituloFoto;   // tema Windows 95: nome na barra de título da janela da foto
    private RetratoVivo _vivo;      // tema Windows 95: o Digimon 3D animado na janela
    private DigimonBase _fichaViva;

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (_vivo != null) Destroy(_vivo.gameObject); // o modelo 3D vivo fica fora da tela
    }
    private Image _tipo;
    private TMP_Text _rotuloParceiro;

    // Páginas da área do Digimon (0 = foto, 1 = status, 2 = técnicas).
    private RectTransform _pagina1, _pagina2, _pagina3;
    private PaginasArrastaveis _paginas;
    private GameObject _setaEsquerda, _setaDireita;
    private float _topo, _fim; // área das páginas (coordenadas do Figma)

    /// <summary>Digimon mostrado (aqui, o parceiro atual).</summary>
    protected virtual DigimonSalvo Mostrado => PerfilJogador.Atual.Parceiro;

    /// <summary>true = página de um Digimon do Storage (Set as Partner / Release); false = o parceiro (Digidex).</summary>
    protected virtual bool DoStorage => false;

    protected override void Construir()
    {
        FigmaUI.Fundo(Raiz);

        // Título e divisor (padding de 120 no topo, espaços de 40).
        FigmaUI.TextoEm(Raiz, 0, 120f, FigmaUI.Largura, 42f, DoStorage ? "Digimon" : "Digivice", 48f, FigmaUI.Peso.Negrito, sombra: false);
        FigmaUI.Divisor(Raiz, 202f);

        // Sem o bloco do Tamer (que agora fica no Profile): tudo sobe o tamanho dele (404).
        const float sobe = 404f;

        var nomeY = 1532f - sobe;
        _topo = 646f - sobe;
        _fim = nomeY + 189f;

        // Área de arrasto atrás das páginas (transparente, só pega o dedo).
        var area = FigmaUI.Ret(Raiz, "ArrastarPaginas", 0, _topo, FigmaUI.Largura, _fim - _topo);
        FigmaUI.Imagem(area, null, new Color(0, 0, 0, 0)).raycastTarget = true;
        _paginas = area.gameObject.AddComponent<PaginasArrastaveis>();

        _pagina1 = NovaPagina("Pagina_Digimon");
        _pagina2 = NovaPagina("Pagina_Status");
        _pagina3 = NovaPagina("Pagina_Moves");

        // ---------------- Página 1: foto, nome e EXP
        // Em cima da foto: estágio, atributo, tipo e personalidade (e as fraquezas do Time Stranger).
        _detalhes = FigmaUI.TextoEm(_pagina1, 0, 646f - sobe, FigmaUI.Largura, 58f, "", 44f, FigmaUI.Peso.Negrito);
        // Duas linhas: diminui para caber.
        _detalhes.enableAutoSizing = true;
        _detalhes.fontSizeMax = 44f;
        _detalhes.fontSizeMin = 20f;
        const float caixaX = (FigmaUI.Largura - 704f) / 2f;
        var caixaY = 744f + 32f - sobe;
        if (TemaUI.Win95)
        {
            // Tema Windows 95: a foto é uma janela com o fundo digital (como a da chocagem) e o Digimon 3D se mexendo.
            var janela = FigmaUI.Ret(_pagina1, "JanelaFoto", caixaX, caixaY, 704f, 704f);
            var tela = FigmaUI.Janela(janela, "", Fechar, 50f, true); // _ □ x como as outras janelas; o X fecha o perfil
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
            FigmaUI.CaixaVidro(_pagina1, caixaX, caixaY, 704f, 704f);
            FigmaUI.Cantos(_pagina1, caixaX + 38.7f, caixaY + 32.9f, 704f - 77.4f, 704f - 65.8f);
            var foto = FigmaUI.Ret(_pagina1, "Foto", caixaX + 77f, caixaY + 70f, 550f, 550f);
            _foto = foto.gameObject.AddComponent<RawImage>();
            _foto.raycastTarget = false;
        }
        // Só o tipo (Vírus/Data/Vacina/Free), na cor do elemento, no canto de cima à direita da caixa.
        _tipo = FigmaUI.Imagem(FigmaUI.Ret(_pagina1, "Tipo", caixaX + 704f - 130f, caixaY + 50f, 80f, 80f), null);
        _tipo.preserveAspect = true;

        // Nome em cima da imagem (dentro da caixa); embaixo da imagem, o DP com o mesmo tamanho do nome e há quanto
        // tempo o Digimon está ativo (desde que chocou ou foi baixado).
        _parceiroNome = FigmaUI.TextoEm(_pagina1, caixaX, caixaY + 14f, 704f, 58f, "", 48f, FigmaUI.Peso.Negrito);
        if (TemaUI.Win95) _parceiroNome.gameObject.SetActive(false); // o nome vai na barra de título da janela
        _parceiroDP = FigmaUI.TextoEm(_pagina1, 0, nomeY, FigmaUI.Largura, 58f, "", 48f, FigmaUI.Peso.Negrito);
        _parceiroAtivo = FigmaUI.TextoEm(_pagina1, 0, nomeY + 80f, FigmaUI.Largura, 58f, "", 40f, FigmaUI.Peso.Normal);

        // ---------------- Setas e pontinhos das páginas
        var setaY = caixaY + 352f - 60f;
        _setaEsquerda = Seta(16f, setaY, "<", () => _paginas.Ir(_paginas.Atual - 1));
        _setaDireita = Seta(FigmaUI.Largura - 16f - 64f, setaY, ">", () => _paginas.Ir(_paginas.Atual + 1));
        const int nPaginas = 3;
        var pontos = new Image[nPaginas];
        for (var i = 0; i < nPaginas; i++)
        {
            var p = FigmaUI.Ret(Raiz, "Ponto" + i, FigmaUI.Largura / 2f - (nPaginas * 38f - 20f) / 2f + i * 38f, nomeY + 196f, 18f, 18f);
            pontos[i] = FigmaUI.Imagem(p, FigmaUI.Arredondado());
            pontos[i].type = Image.Type.Sliced;
            pontos[i].pixelsPerUnitMultiplier = 1.25f; // cantos maiores que o ponto: vira bolinha
        }
        _paginas.Paginas = new[] { _pagina1, _pagina2, _pagina3 };
        _paginas.Pontos = pontos;
        _paginas.AoMudar = AoMudarPagina;
        AoMudarPagina(0);

        FigmaUI.Divisor(Raiz, nomeY + 229f);

        const float botaoX = (FigmaUI.Largura - 855f) / 2f;
        var primeiroBotao = nomeY + 314f;
        if (DoStorage)
        {
            // Digimon do Storage: escolher como parceiro, técnicas e soltar.
            var b = FigmaUI.BotaoLargo(Raiz, botaoX, primeiroBotao, "Set as Partner", EscolherParceiro);
            _rotuloParceiro = b.GetComponentInChildren<TMP_Text>();
            FigmaUI.BotaoLargo(Raiz, botaoX, primeiroBotao + 173f, "Moves", AlternarPagina);
            // Soltar (libera espaço no Storage): dois toques para confirmar.
            var s = FigmaUI.BotaoLargo(Raiz, botaoX, primeiroBotao + 346f, "Release", Soltar);
            _rotuloSoltar = s.GetComponentInChildren<TMP_Text>();
        }
        else
        {
            // Digivice: Status e Moves só pelas páginas (arrastar); aqui fica o Digidex.
            FigmaUI.BotaoLargo(Raiz, botaoX, primeiroBotao, "Digidex", () => Abrir<TelaDigidex>());
        }
        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2019.5f, Voltar);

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

    /// <summary>Botão "Moves": vai direto para a página de técnicas (e volta para a foto se já estiver nela).</summary>
    private void AlternarPagina() => _paginas.Ir(_paginas.Atual == PaginaMoves ? 0 : PaginaMoves);

    private const int PaginaStatus = 1, PaginaMoves = 2;

    private void AoMudarPagina(int pagina)
    {
        if (_setaEsquerda != null) _setaEsquerda.SetActive(pagina > 0);
        if (_setaDireita != null) _setaDireita.SetActive(pagina < PaginaMoves);
    }

    protected virtual void Voltar() => Fechar();

    protected override void AoMudarPerfil()
    {
        var p = PerfilJogador.Atual;
        var d = Mostrado;
        var ficha = d?.Ficha;
        // Sem nível (estilo Next Order): nome, DP e há quanto tempo está ativo.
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

        if (_detalhes != null)
        {
            // Com os dados do Time Stranger: tipo (ex.: Machine), personalidade e as fraquezas/resistências da espécie.
            var ts = DadosTS.De(ficha);
            _detalhes.text = ficha == null ? ""
                : ts == null ? $"{NomeEstagio(ficha.Stage)}  ·  {ficha.Type}  ·  {DadosTS.NomePersonalidade(ficha)}"
                : $"{NomeEstagio(ficha.Stage)}  ·  {ficha.Type}  ·  {ts.Tipo}  ·  {ts.Personalidade}" +
                  (string.IsNullOrEmpty(DadosTS.Resumo(ficha)) ? "" : $"\n<size=75%>{DadosTS.Resumo(ficha)}</size>");
        }
        if (_rotuloParceiro != null)
            _rotuloParceiro.text = d != null && d.id == p.parceiroId ? "Current Partner" : "Set as Partner";

        // Páginas de status e de técnicas: refaz com os dados novos (ex.: subiu de nível).
        MontarStatus();
        MontarMoves();
    }

    private TMP_Text _rotuloSoltar;
    private bool _confirmarSoltar;

    /// <summary>Solta o Digimon mostrado (não o parceiro): primeiro toque pede confirmação, o segundo solta.</summary>
    private void Soltar()
    {
        var d = Mostrado;
        var p = PerfilJogador.Atual;
        if (d == null) return;
        var nome = d.Ficha != null ? d.Ficha.Name.Trim() : d.especie;
        if (d.id == p.parceiroId) { AvisoNaTela.Mostrar($"{nome} is your partner. Choose another partner first."); return; }
        if (!_confirmarSoltar)
        {
            _confirmarSoltar = true;
            if (_rotuloSoltar != null) _rotuloSoltar.text = "Tap again to release";
            return;
        }
        if (!p.Soltar(d)) return;
        Sons.Win95("file-trash"); // foi para a Lixeira
        AvisoNaTela.Mostrar($"{nome} was released. +{PerfilJogador.BitsAoSoltar} BIT  ·  Storage {p.colecao.Count}/{p.LimiteStorage}");
        Abrir<TelaStorage>();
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

    private const float PainelX = 87f, PainelLargura = 855f;
    private static float LinhaStatus => TemaUI.Win95 ? 82f : 66f; // Windows 95: barras mais grossas

    /// <summary>
    /// Página de status no estilo da tela do Time Stranger, com as peças do Windows 95: cabeçalho (sprite, nome,
    /// atributo / tipo / estágio e DP), HP, SP e Bond com barras à esquerda, ATK/DEF/INT/SPI/SPD à direita (com o
    /// treino de cada um na cor dele e o teto do estágio), personalidade e as resistências de atributo e de elemento.
    /// </summary>
    private void MontarStatus()
    {
        var ativa = _pagina2.gameObject.activeSelf;
        _pagina2.gameObject.SetActive(true);
        // Tira as peças antigas na hora (o Destroy só acontece no fim do quadro).
        foreach (var c in _pagina2.Cast<Transform>().ToList()) { c.SetParent(null, false); Destroy(c.gameObject); }

        var d = Mostrado;
        var ficha = d?.Ficha;
        FigmaUI.TextoEm(_pagina2, 0, _topo, FigmaUI.Largura, 58f, "Status", 44f, FigmaUI.Peso.Negrito);
        if (ficha == null)
        {
            FigmaUI.TextoEm(_pagina2, 0, _topo + 200f, FigmaUI.Largura, 58f, "No data.", 40f, FigmaUI.Peso.Normal);
            _pagina2.gameObject.SetActive(ativa);
            return;
        }

        CuidadoDigimon.Atualizar(d); // HP que voltou com o tempo
        var dados = new Digimon(d);
        var ts = DadosTS.De(ficha);

        // Janela cinza em relevo.
        var janelaY = _topo + 80f;
        var janela = FigmaUI.Ret(_pagina2, "JanelaStatus", PainelX, janelaY, PainelLargura, _fim - janelaY);
        FigmaUI.Imagem(janela, Win95UI.Elevado);
        const float m = 22f, w = PainelLargura - 2f * m;

        // ---- Cabeçalho: sprite, nome, "Data / Machine / Rookie" e o DP à direita.
        var moldura = FigmaUI.Local(janela, "Retrato", m, m, 120f, 120f);
        FigmaUI.Imagem(moldura, Win95UI.Afundado);
        var retrato = FigmaUI.Local(moldura, "Img", 8f, 8f, 104f, 104f);
        if (SpritesDigimon.Tem(ficha)) SpritesDigimon.Mostrar(FigmaUI.Imagem(retrato, null), ficha);
        else
        {
            var raw = retrato.gameObject.AddComponent<RawImage>();
            raw.texture = RetratoDigimon.Obter(ficha, 256);
            raw.raycastTarget = false;
        }
        Txt(janela, m + 140f, m + 4f, 460f, 60f, ficha.Name.Trim(), 46f, true, Win95UI.Texto);
        var tipoTs = ts != null ? ts.Tipo : ficha.Atribute.ToString();
        var icone = FigmaUI.Imagem(FigmaUI.Local(janela, "Tipo", m + 140f, m + 72f, 40f, 40f), TelaStorage.IconeTipo(ficha));
        icone.preserveAspect = true;
        Txt(janela, m + 190f, m + 70f, 440f, 46f, $"{ficha.Type}  /  {tipoTs}  /  {NomeEstagio(ficha.Stage)}", 30f, true, Win95UI.Azul);
        Txt(janela, m + w - 200f, m + 4f, 200f, 40f, "DP", 30f, true, Win95UI.Texto, TextAlignmentOptions.Right);
        Txt(janela, m + w - 200f, m + 40f, 200f, 76f, $"{CrescimentoDigimon.DP(dados)}", 66f, true, Win95UI.Azul, TextAlignmentOptions.Right);

        var y = m + 140f;
        Separador(janela, m, y, w);
        y += 14f;

        // ---- Duas colunas: HP, SP e Bond (com barras) | ATK, DEF, INT, SPI, SPD.
        const float gap = 30f;
        var col = (w - gap) / 2f;
        var xEsq = m;
        var xDir = m + col + gap;
        var hpAtual = CuidadoDigimon.HpAtual(d);
        var hpMax = CuidadoDigimon.HpMaximo(d);
        LinhaComBarra(janela, xEsq, y, col, "HP", $"{hpAtual} / {hpMax}", hpMax > 0 ? (float)hpAtual / hpMax : 0f, d, StatusTreino.Physical);
        LinhaComBarra(janela, xEsq, y + 104f, col, "SP", $"{dados.MaxMp}", Prog(d, StatusTreino.Wisdom), d, StatusTreino.Wisdom);
        LinhaComBarra(janela, xEsq, y + 208f, col, "Bond", $"{d.amizade}%", d.amizade / 100f, d, null);
        var linhas = new (string nome, int valor, StatusTreino treino)[]
        {
            ("ATK", dados.Offense, StatusTreino.Offense), ("DEF", dados.Defense, StatusTreino.Defense),
            ("INT", dados.Brains, StatusTreino.Brains), ("SPI", dados.Spirit, StatusTreino.Spirit), ("SPD", dados.Speed, StatusTreino.Speed),
        };
        for (var i = 0; i < linhas.Length; i++)
            LinhaSimples(janela, xDir, y + i * 62f, col, linhas[i].nome, linhas[i].valor, d, linhas[i].treino);
        y += 312f;

        // Personalidade do Time Stranger.
        var bonus = DadosTS.TextoBonus(ficha);
        var pers = DadosTS.NomePersonalidade(ficha) + (bonus.Length > 0 ? $"  <color=#0050C0>{bonus}</color>" : ""); // nome do Time Stranger + o bônus de status
        Txt(janela, xEsq, y, w * 0.5f, 46f, "Personality", 32f, true, Win95UI.Texto);
        Txt(janela, xEsq, y, w, 46f, pers, 32f, true, Win95UI.Texto, TextAlignmentOptions.Right);
        y += 58f;

        // ---- Resistências: atributo (Vaccine/Data/Virus/Free) e elemento (as afinidades da espécie no Time Stranger).
        var larguraAtr = w * 0.36f;
        var larguraEle = w - larguraAtr - 12f;
        Faixa(janela, xEsq, y, larguraAtr, "Attribute Resistance");
        Faixa(janela, xEsq + larguraAtr + 12f, y, larguraEle, "Elemental Resistance");
        y += 56f;

        var tipos = new[] { DigimonType.Vaccine, DigimonType.Data, DigimonType.Virus, DigimonType.Free };
        var passoAtr = larguraAtr / tipos.Length;
        for (var i = 0; i < tipos.Length; i++)
        {
            var mult = CalculoDano.VantagemTipo(tipos[i], ficha.Type);
            Resistencia(janela, xEsq + i * passoAtr, y, passoAtr, TelaStorage.IconeTipo(DigimonAttribute.Null, tipos[i]), mult);
        }
        var elementos = new[]
        {
            DigimonAttribute.Fire, DigimonAttribute.Water, DigimonAttribute.Plant, DigimonAttribute.Electric, DigimonAttribute.Earth,
            DigimonAttribute.Wind, DigimonAttribute.Light, DigimonAttribute.Dark, DigimonAttribute.Steel, DigimonAttribute.Null,
        };
        var xEle = xEsq + larguraAtr + 12f;
        var passoEle = larguraEle / elementos.Length;
        foreach (var e in elementos)
        {
            Resistencia(janela, xEle, y, passoEle, TelaStorage.IconeElemento(e), CalculoDano.VantagemElemento(e, ficha));
            xEle += passoEle;
        }
        y += 110f;

        // Legenda.
        Legenda(janela, xEsq, y, w);

        _pagina2.gameObject.SetActive(ativa);
    }

    private static TMP_Text Txt(RectTransform pai, float x, float y, float w, float h, string texto, float tamanho, bool negrito, Color cor,
        TextAlignmentOptions alinhamento = TextAlignmentOptions.Left)
    {
        var t = FigmaUI.TextoLocal(pai, x, y, w, h, texto, tamanho, negrito ? FigmaUI.Peso.Negrito : FigmaUI.Peso.Normal, alinhamento, false);
        t.color = cor;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    /// <summary>Linha dupla do Windows 95 (cinza escuro em cima, branca embaixo).</summary>
    private static void Separador(RectTransform pai, float x, float y, float w)
    {
        var s = FigmaUI.Local(pai, "Separador", x, y, w, 4f);
        var img = FigmaUI.Imagem(s, Win95UI.Linha);
        img.type = Image.Type.Sliced;
    }

    /// <summary>Faixa azul-marinho de título (como a barra de título de uma janela), com o texto em branco.</summary>
    private static void Faixa(RectTransform pai, float x, float y, float w, string texto)
    {
        var f = FigmaUI.Local(pai, "Faixa", x, y, w, 46f);
        var img = FigmaUI.Imagem(f, Win95UI.Liso);
        img.color = Win95UI.Azul;
        Txt(f, 12f, 0f, w - 24f, 46f, texto, 27f, true, Win95UI.Branco, TextAlignmentOptions.MidlineLeft);
    }

    /// <summary>Texto do treino na cor dele com o teto do estágio (ex.: "Offense ≤85").</summary>
    private static string TextoTreino(DigimonSalvo d, StatusTreino t)
    {
        // Amarelo do Physical some no cinza: aqui ele fica um amarelo queimado.
        var cor = t == StatusTreino.Physical ? new Color32(0xB0, 0x7A, 0x00, 0xFF) : (Color32)CuidadoDigimon.Cor(t);
        return $"<color=#{ColorUtility.ToHtmlStringRGB(cor)}>{CuidadoDigimon.Nome(t)} ≤{CrescimentoDigimon.TetoNaLuta(d, CrescimentoDigimon.DoTreino(t))}</color>";
    }

    /// <summary>HP / SP / Bond: sigla e treino em cima, valor à direita e a barra de progresso do Windows 95 embaixo.</summary>
    private static void LinhaComBarra(RectTransform pai, float x, float y, float w, string nome, string valor, float fracao, DigimonSalvo d, StatusTreino? treino)
    {
        Txt(pai, x, y, w, 44f, nome, 32f, true, Win95UI.Texto);
        if (treino.HasValue) Txt(pai, x + 90f, y, w - 90f, 44f, TextoTreino(d, treino.Value), 30f, true, Win95UI.Texto);
        Txt(pai, x, y, w, 44f, valor, 32f, true, Win95UI.Texto, TextAlignmentOptions.Right);
        // Barra: moldura afundada branca com os blocos azul-marinho.
        var barra = FigmaUI.Local(pai, "Barra" + nome, x, y + 50f, w, 34f);
        FigmaUI.Imagem(barra, Win95UI.Afundado);
        var cheio = FigmaUI.Local(barra, "Blocos", 4f, 4f, (w - 8f) * Mathf.Clamp01(fracao), 26f);
        FigmaUI.BlocosNaBarra(cheio, 26f);
        cheio.gameObject.SetActive(fracao > 0.001f);
    }

    /// <summary>ATK / DEF...: sigla, o treino (na cor dele) e o valor à direita.</summary>
    private static void LinhaSimples(RectTransform pai, float x, float y, float w, string nome, int valor, DigimonSalvo d, StatusTreino treino)
    {
        Txt(pai, x, y, w, 50f, nome, 32f, true, Win95UI.Texto);
        Txt(pai, x + 80f, y, w - 80f, 50f, TextoTreino(d, treino), 30f, true, Win95UI.Texto);
        Txt(pai, x, y, w, 50f, $"{valor}", 32f, true, Win95UI.Texto, TextAlignmentOptions.Right);
    }

    private enum Marca { Normal, Resiste, Imune, Fraco, MuitoFraco }

    private static readonly Color Vermelho95 = new Color(0.78f, 0f, 0f), Azul95 = new Color(0f, 0.31f, 0.75f);

    private static Marca MarcaDe(float mult) =>
        mult <= 0.01f ? Marca.Imune : mult < 0.95f ? Marca.Resiste : mult > 1.75f ? Marca.MuitoFraco : mult > 1.05f ? Marca.Fraco : Marca.Normal;

    /// <summary>Um ícone (atributo ou elemento) com a marca embaixo.</summary>
    private static void Resistencia(RectTransform pai, float x, float y, float largura, Sprite icone, float mult)
    {
        var tam = Mathf.Min(46f, largura - 6f);
        var ic = FigmaUI.Local(pai, "Icone", x + (largura - tam) / 2f, y, tam, tam);
        var img = FigmaUI.Imagem(ic, icone);
        img.preserveAspect = true;
        if (icone == null) img.color = new Color(0, 0, 0, 0);
        DesenharMarca(pai, x + largura / 2f, y + tam + 24f, MarcaDe(mult));
    }

    /// <summary>
    /// A marca desenhada (a fonte não tem △ ◎): fraco = círculo vermelho; muito fraco = círculo vermelho com anel;
    /// resiste = anel azul; imune = X azul; normal = traço cinza. <paramref name="cx"/>/<paramref name="cy"/> = centro.
    /// </summary>
    private static void DesenharMarca(RectTransform pai, float cx, float cy, Marca marca)
    {
        void Disco(float d, Color c)
        {
            var rt = FigmaUI.Local(pai, "Marca", cx - d / 2f, cy - d / 2f, d, d);
            var i = rt.gameObject.AddComponent<Image>();
            i.sprite = Circulo;
            i.color = c;
            i.raycastTarget = false;
        }
        switch (marca)
        {
            case Marca.Fraco: Disco(26f, Vermelho95); break;
            case Marca.MuitoFraco: Disco(30f, Vermelho95); Disco(20f, Win95UI.Cinza); Disco(12f, Vermelho95); break;
            case Marca.Resiste: Disco(26f, Azul95); Disco(15f, Win95UI.Cinza); break;
            case Marca.Imune: Txt(pai, cx - 20f, cy - 20f, 40f, 40f, "X", 32f, true, Azul95, TextAlignmentOptions.Center); break;
            default: Txt(pai, cx - 20f, cy - 20f, 40f, 40f, "-", 32f, true, Win95UI.CinzaEscuro, TextAlignmentOptions.Center); break;
        }
    }

    /// <summary>Legenda das marcas, centralizada na largura <paramref name="w"/>.</summary>
    private static void Legenda(RectTransform pai, float x, float y, float w)
    {
        var itens = new[] { (Marca.MuitoFraco, "very weak"), (Marca.Fraco, "weak"), (Marca.Resiste, "resists"), (Marca.Imune, "immune") };
        const float larguraItem = 190f;
        var inicio = x + (w - itens.Length * larguraItem) / 2f;
        for (var i = 0; i < itens.Length; i++)
        {
            var ix = inicio + i * larguraItem;
            DesenharMarca(pai, ix + 18f, y + 20f, itens[i].Item1);
            Txt(pai, ix + 40f, y, larguraItem - 40f, 40f, itens[i].Item2, 26f, false, Win95UI.Texto, TextAlignmentOptions.MidlineLeft);
        }
    }

    private static Sprite _circulo;

    /// <summary>Círculo cheio branco (com borda suave) para pintar com a cor da marca.</summary>
    private static Sprite Circulo
    {
        get
        {
            if (_circulo != null) return _circulo;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            var r = n / 2f;
            for (var yy = 0; yy < n; yy++)
            for (var xx = 0; xx < n; xx++)
            {
                var dist = Mathf.Sqrt((xx + 0.5f - r) * (xx + 0.5f - r) + (yy + 0.5f - r) * (yy + 0.5f - r));
                px[yy * n + xx] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - dist));
            }
            tex.SetPixels(px);
            tex.Apply();
            _circulo = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
            return _circulo;
        }
    }

    // ------------------------------------------------------------ Página 3: técnicas (Moves)

    private void MontarMoves()
    {
        var ativa = _pagina3.gameObject.activeSelf;
        _pagina3.gameObject.SetActive(true);
        foreach (var c in _pagina3.Cast<Transform>().ToList()) { c.SetParent(null, false); Destroy(c.gameObject); }

        var d = Mostrado;
        FigmaUI.TextoEm(_pagina3, 0, _topo, FigmaUI.Largura, 58f, "Moves", 44f, FigmaUI.Peso.Negrito);
        if (d?.Ficha == null)
        {
            FigmaUI.TextoEm(_pagina3, 0, _topo + 200f, FigmaUI.Largura, 58f, "No data.", 40f, FigmaUI.Peso.Normal);
            _pagina3.gameObject.SetActive(ativa);
            return;
        }

        // Caixa fixa (sem rolagem) com o golpe básico, os especiais da espécie e os 4 drop-downs das skills.
        var golpesY = _topo + 98f;
        var golpesAltura = _fim - golpesY;
        var painel = FigmaUI.CaixaVidro(_pagina3, PainelX, golpesY, PainelLargura, golpesAltura);
        var area = FigmaUI.Local(painel, "Lista", 36f, 28f, PainelLargura - 72f, golpesAltura - 48f);
        var layout = area.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        _listaGolpes = area;
        MontarGolpes(d);

        _pagina3.gameObject.SetActive(ativa);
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
        FigmaUI.Barra(_pagina2, x, y + 45f, w, TemaUI.Win95 ? 30f : 14f, Mathf.Clamp01(barra), out _);
    }

    private RectTransform _listaGolpes;

    /// <summary>Espaço aberto (1 a 4; lista de opções à mostra por cima): 0 = nenhum.</summary>
    private int _slotAberto;
    private GameObject _listaAberta;
    private readonly RectTransform[] _campos = new RectTransform[TecnicasDigimon.MaxEquipadas + 1];

    /// <summary>
    /// (Re)monta a tela de técnicas: o golpe básico e os especiais da espécie (fixos: vão sempre para a luta assim que
    /// liberados) e 4 drop-downs para as skills. Tocar num drop-down abre a lista por cima, como no Windows 95.
    /// </summary>
    private void MontarGolpes(DigimonSalvo d)
    {
        if (_listaGolpes == null || d == null) return;
        FecharLista();
        foreach (var f in _listaGolpes.Cast<Transform>().ToList()) { f.SetParent(null, false); Destroy(f.gameObject); }
        TecnicasDigimon.Garantir(d);

        var basico = Tecnica.Basico(d.Ficha != null ? d.Ficha.Atribute : DigimonAttribute.Null);
        LinhaFixa("Attack", basico, Descrever(basico) + "  ·  always");
        var especiais = TecnicasDigimon.Especiais(d);
        if (especiais.Count == 0) LinhaFixa("Special", null, "No special move unlocked yet");
        foreach (var nome in especiais)
        {
            var t = Tecnica.PorNome(nome);
            if (t != null) LinhaFixa("Special", t, Descrever(t));
        }

        for (var slot = 1; slot <= TecnicasDigimon.MaxEquipadas; slot++)
        {
            var s = slot;
            var nome = TecnicasDigimon.NoSlot(d, s);
            var t = nome != null ? Tecnica.PorNome(nome) : null;
            _campos[s] = CaixaCombinacao($"Skill {s}", t, t != null ? Descrever(t) : "Empty slot", _slotAberto == s, () =>
            {
                _slotAberto = _slotAberto == s ? 0 : s;
                MontarGolpes(d);
            });
        }

        if (_slotAberto > 0) AbrirLista(d, _slotAberto);
    }

    private void FecharLista()
    {
        if (_listaAberta != null) Destroy(_listaAberta);
        _listaAberta = null;
    }

    private void OnDisable()
    {
        FecharLista();
    }

    /// <summary>
    /// A lista do drop-down aberta por cima de tudo (borda preta, fundo branco, a escolhida em azul-marinho), logo
    /// abaixo do campo (ou acima, se não couber). Tocar fora fecha.
    /// </summary>
    private void AbrirLista(DigimonSalvo d, int slot)
    {
        var campo = _campos[slot];
        if (campo == null) return;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_listaGolpes);

        // Fundo transparente na tela toda: tocar fora fecha.
        var bloqueio = FigmaUI.Ret(Raiz, "FecharDropDown", 0, 0, FigmaUI.Largura, FigmaUI.Altura);
        FigmaUI.Esticar(bloqueio);
        _listaAberta = bloqueio.gameObject;
        FigmaUI.BotaoEm(bloqueio, () => { _slotAberto = 0; MontarGolpes(d); }).transition = Selectable.Transition.None;

        void Escolher(string nome)
        {
            var aviso = TecnicasDigimon.Equipar(d, slot, nome);
            if (aviso != null) AvisoNaTela.Mostrar(aviso);
            else PerfilJogador.Atual.Salvar();
            _slotAberto = 0;
            MontarGolpes(d);
        }

        var itens = new List<(string nome, Tecnica t, string info, bool marcada, System.Action acao)>();
        var atual = TecnicasDigimon.NoSlot(d, slot);
        if (atual != null) itens.Add(("(empty)", null, "Leave this slot empty", false, () => Escolher(null)));
        var opcoes = TecnicasDigimon.OpcoesNormais(d);
        if (opcoes.Count == 0) itens.Add(("Nothing to equip", null, "Learn skills by winning battles or with Skill Disks", false, null));
        foreach (var nome in opcoes)
        {
            var t = Tecnica.PorNome(nome);
            if (t == null) continue;
            var n = nome;
            var outro = 0;
            for (var i = 1; i <= TecnicasDigimon.MaxEquipadas; i++)
                if (i != slot && TecnicasDigimon.NoSlot(d, i) == nome) outro = i;
            var extra = outro > 0 ? $"  ·  in Skill {outro} (swap)" : "";
            itens.Add((nome, t, Descrever(t) + extra, nome == atual, nome == atual ? (System.Action)null : () => Escolher(n)));
        }

        // Posição: a largura do campo branco, logo embaixo dele (ou em cima, se passar do fim da tela).
        var cantos = new Vector3[4];
        campo.GetWorldCorners(cantos); // 0 = baixo-esq, 1 = cima-esq, 2 = cima-dir
        var baixoEsq = bloqueio.InverseTransformPoint(cantos[0]);
        var cimaDir = bloqueio.InverseTransformPoint(cantos[2]);
        const float alturaItem = 84f, maxVisiveis = 6f;
        var altura = Mathf.Min(itens.Count, maxVisiveis) * alturaItem + 6f;
        var limiteBaixo = bloqueio.rect.yMin + 40f;
        var paraCima = baixoEsq.y - altura < limiteBaixo;

        var caixa = new GameObject("ListaDropDown", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        caixa.SetParent(bloqueio, false);
        caixa.anchorMin = caixa.anchorMax = new Vector2(0.5f, 0.5f);
        caixa.pivot = new Vector2(0f, paraCima ? 0f : 1f);
        caixa.sizeDelta = new Vector2(cimaDir.x - baixoEsq.x, altura);
        caixa.anchoredPosition = new Vector2(baixoEsq.x - bloqueio.rect.center.x, (paraCima ? cimaDir.y : baixoEsq.y) - bloqueio.rect.center.y);
        var borda = caixa.GetComponent<Image>();
        borda.sprite = Win95UI.Liso;
        borda.color = Color.black;
        borda.raycastTarget = true; // toque na borda não fecha

        // Mais de 6 opções: a lista rola por dentro (como a do Windows).
        var janela = FigmaUI.Local(caixa, "Itens", 0, 0, 1, 1);
        FigmaUI.Esticar(janela);
        janela.offsetMin = new Vector2(3f, 3f);
        janela.offsetMax = new Vector2(-3f, -3f);
        janela.gameObject.AddComponent<RectMask2D>();
        var conteudo = FigmaUI.Local(janela, "Conteudo", 0, 0, 1, 1);
        conteudo.anchorMin = new Vector2(0, 1);
        conteudo.anchorMax = new Vector2(1, 1);
        conteudo.pivot = new Vector2(0.5f, 1f);
        conteudo.sizeDelta = new Vector2(0, itens.Count * alturaItem);
        conteudo.anchoredPosition = Vector2.zero;
        var vl = conteudo.gameObject.AddComponent<VerticalLayoutGroup>();
        vl.childControlWidth = vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;
        if (itens.Count > maxVisiveis)
        {
            var sr = janela.gameObject.AddComponent<ScrollRect>();
            sr.content = conteudo;
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 40f;
        }
        foreach (var it in itens) ItemLista(conteudo, it.nome, it.t, it.info, it.marcada, it.acao, alturaItem);
    }

    // ------------------------------------------------------------ Peças no estilo Windows 95

    private static readonly Color CinzaTexto95 = new Color(0.31f, 0.31f, 0.31f);

    /// <summary>Ícone redondo do elemento da técnica (Resources/UI/Elementos).</summary>
    private static void IconeElemento(RectTransform pai, Tecnica t, float x, float tamanho)
    {
        if (t == null) return;
        var sprite = TelaStorage.IconeElemento(t.Atributo);
        if (sprite == null) return;
        var rt = FigmaUI.Local(pai, "Elemento", 0, 0, tamanho, tamanho);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(x, 0f);
        rt.sizeDelta = new Vector2(tamanho, tamanho);
        var img = FigmaUI.Imagem(rt, sprite);
        img.preserveAspect = true;
        img.raycastTarget = false;
    }

    /// <summary>Linha fixa (golpe básico e especiais): rótulo, ícone do elemento, nome e a descrição embaixo.</summary>
    private void LinhaFixa(string rotulo, Tecnica t, string info)
    {
        var linha = Filho(_listaGolpes, "Fixa_" + rotulo, 96f);
        var r = FigmaUI.Texto(linha, rotulo + ":", 30f, FigmaUI.Peso.Negrito, TextAlignmentOptions.TopLeft, false);
        FigmaUI.Esticar(r.rectTransform);
        r.rectTransform.offsetMax = new Vector2(0f, -4f);
        var corpo = FigmaUI.Local(linha, "Corpo", 0, 0, 1, 1);
        corpo.anchorMin = new Vector2(0f, 0f);
        corpo.anchorMax = new Vector2(1f, 1f);
        corpo.offsetMin = new Vector2(170f, 0f);
        corpo.offsetMax = Vector2.zero;
        var linhaNome = FigmaUI.Local(corpo, "Nome", 0, 0, 1, 1);
        linhaNome.anchorMin = new Vector2(0f, 0.45f);
        linhaNome.anchorMax = Vector2.one;
        linhaNome.offsetMin = linhaNome.offsetMax = Vector2.zero;
        IconeElemento(linhaNome, t, 0f, 46f);
        var n = FigmaUI.Texto(linhaNome, t != null ? t.Nome : "—", 32f, FigmaUI.Peso.Negrito, TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(n.rectTransform);
        n.margin = new Vector4(t != null ? 58f : 0f, 0f, 0f, 0f);
        var i = FigmaUI.Texto(corpo, info, 24f, FigmaUI.Peso.Normal, TextAlignmentOptions.BottomLeft, false);
        FigmaUI.Esticar(i.rectTransform);
        i.color = TemaUI.Win95 ? CinzaTexto95 : new Color(1f, 1f, 1f, 0.85f);
        i.overflowMode = TextOverflowModes.Ellipsis;
    }

    /// <summary>
    /// Caixa de combinação do Windows 95: rótulo à esquerda, campo branco afundado (ícone do elemento + nome) e o
    /// botão cinza com a seta à direita; embaixo, a descrição da skill. Tocar abre/fecha a lista.
    /// </summary>
    private RectTransform CaixaCombinacao(string rotulo, Tecnica t, string info, bool aberta, System.Action aoTocar)
    {
        var bloco = Filho(_listaGolpes, "Combo_" + rotulo, 112f);

        var linha = FigmaUI.Local(bloco, "Linha", 0, 0, 1, 1);
        linha.anchorMin = new Vector2(0f, 1f);
        linha.anchorMax = Vector2.one;
        linha.pivot = new Vector2(0.5f, 1f);
        linha.offsetMin = new Vector2(0f, -72f);
        linha.offsetMax = Vector2.zero;

        var r = FigmaUI.Texto(linha, rotulo + ":", 30f, FigmaUI.Peso.Negrito, TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(r.rectTransform);

        var campo = FigmaUI.Local(linha, "Campo", 0, 0, 1, 1);
        campo.anchorMin = Vector2.zero;
        campo.anchorMax = Vector2.one;
        campo.offsetMin = new Vector2(170f, 0f);
        campo.offsetMax = Vector2.zero;

        var branco = FigmaUI.Local(campo, "Branco", 0, 0, 1, 1);
        branco.anchorMin = Vector2.zero;
        branco.anchorMax = Vector2.one;
        branco.offsetMin = Vector2.zero;
        branco.offsetMax = new Vector2(-68f, 0f);
        FigmaUI.Imagem(branco, Win95UI.Afundado);
        IconeElemento(branco, t, 12f, 46f);
        var tv = FigmaUI.Texto(branco, t != null ? t.Nome : "(empty)", 31f, FigmaUI.Peso.Negrito, TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(tv.rectTransform);
        tv.margin = new Vector4(t != null ? 68f : 16f, 0f, 10f, 0f);
        tv.color = t != null ? Win95UI.Texto : Win95UI.TextoDesabilitado;
        tv.overflowMode = TextOverflowModes.Ellipsis;

        var botao = FigmaUI.Local(campo, "Seta", 0, 0, 1, 1);
        botao.anchorMin = new Vector2(1f, 0f);
        botao.anchorMax = Vector2.one;
        botao.pivot = new Vector2(1f, 0.5f);
        botao.offsetMin = new Vector2(-68f, 0f);
        botao.offsetMax = Vector2.zero;
        FigmaUI.Imagem(botao, aberta ? Win95UI.Pressionado : Win95UI.Elevado);
        var ts = FigmaUI.Texto(botao, "▼", 28f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center, false);
        FigmaUI.Esticar(ts.rectTransform);
        ts.color = Win95UI.Texto;
        if (aberta) ts.rectTransform.anchoredPosition = new Vector2(2f, -2f); // botão afundado: o desenho desce um pouco

        var di = FigmaUI.Local(bloco, "Info", 0, 0, 1, 1);
        di.anchorMin = Vector2.zero;
        di.anchorMax = new Vector2(1f, 0f);
        di.pivot = new Vector2(0.5f, 0f);
        di.offsetMin = new Vector2(170f, 0f);
        di.offsetMax = new Vector2(0f, 36f);
        var ti = FigmaUI.Texto(di, info, 24f, FigmaUI.Peso.Normal, TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(ti.rectTransform);
        ti.color = TemaUI.Win95 ? CinzaTexto95 : new Color(1f, 1f, 1f, 0.85f);
        ti.overflowMode = TextOverflowModes.Ellipsis;

        FigmaUI.BotaoEm(campo, aoTocar).transition = Selectable.Transition.None;
        return branco;
    }

    /// <summary>Uma opção da lista aberta: branca com texto preto; a escolhida em azul-marinho com texto branco.</summary>
    private static void ItemLista(RectTransform lista, string nome, Tecnica t, string info, bool marcada, System.Action aoTocar, float altura)
    {
        var item = new GameObject("Item", typeof(RectTransform), typeof(Image), typeof(LayoutElement)).GetComponent<RectTransform>();
        item.SetParent(lista, false);
        item.GetComponent<LayoutElement>().preferredHeight = altura;
        var fundo = item.GetComponent<Image>();
        fundo.sprite = Win95UI.Liso;
        fundo.color = marcada ? Win95UI.Azul : Win95UI.Branco;
        fundo.raycastTarget = true;
        var corNome = marcada ? Win95UI.Branco : aoTocar == null ? Win95UI.TextoDesabilitado : Win95UI.Texto;
        var corInfo = marcada ? new Color(0.85f, 0.85f, 1f) : CinzaTexto95;
        var esquerda = t != null ? 70f : 16f;
        IconeElemento(item, t, 12f, 46f);

        var n = FigmaUI.Texto(item, nome, 30f, FigmaUI.Peso.Negrito, TextAlignmentOptions.TopLeft, false);
        FigmaUI.Esticar(n.rectTransform);
        n.margin = new Vector4(esquerda, 8f, 12f, 0f);
        n.color = corNome;
        var i = FigmaUI.Texto(item, info, 22f, FigmaUI.Peso.Normal, TextAlignmentOptions.BottomLeft, false);
        FigmaUI.Esticar(i.rectTransform);
        i.margin = new Vector4(esquerda, 0f, 12f, 8f);
        i.color = corInfo;
        i.overflowMode = TextOverflowModes.Ellipsis;
        if (aoTocar != null) FigmaUI.BotaoEm(item, () => aoTocar()).transition = Selectable.Transition.None;
    }

    private static RectTransform Filho(RectTransform pai, string nome, float altura)
    {
        var rt = new GameObject(nome, typeof(RectTransform), typeof(LayoutElement)).GetComponent<RectTransform>();
        rt.SetParent(pai, false);
        rt.GetComponent<LayoutElement>().preferredHeight = altura;
        return rt;
    }

    private static string Descrever(Tecnica t)
    {
        if (t.Basica) return $"Basic attack  ·  Power {t.Poder}  ·  No SP";
        var tipo = t.Tipo == TipoTecnica.Fisica ? "Physical" : t.Tipo == TipoTecnica.Magica ? "Ranged" : "Support";
        var poder = t.Tipo == TipoTecnica.Suporte ? "" : $"  ·  Power {t.Poder}";
        var elemento = $"  ·  {t.Atributo}";
        var extra = "";
        if (t.Efeito != EfeitoStatus.Nenhum) extra += $"  ·  {InfoStatus.Nome(t.Efeito)} {Mathf.RoundToInt(t.ChanceEfeito * 100f)}%";
        if (t.Cura > 0f) extra += $"  ·  Heals {Mathf.RoundToInt(t.Cura * 100f)}% HP";
        if (t.Purifica) extra += "  ·  Cures status";
        if (t.Fortalece) extra += $"  ·  {t.TextoBuff} {t.TempoEfeito:0}s";
        return $"{tipo}{poder}  ·  SP {t.CustoMP}{elemento}{extra}";
    }

    private static RectTransform Linha(RectTransform lista, string nome, string info, bool aprendido)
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
        return linha;
    }
}

/// <summary>Página de um Digimon do Storage: igual ao Profile, sem o Tamer, com "Set as Partner". Back volta ao Storage.</summary>
public class TelaDigimon : TelaParceiro
{
    private static DigimonSalvo _abrindo;
    private DigimonSalvo _d;

    protected override DigimonSalvo Mostrado => _d;
    protected override bool DoStorage => true;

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
