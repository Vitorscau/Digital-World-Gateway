using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Carregamento do tema Windows 95 (maquete do Figma + a animação de e-mail de Digimon Tamers): o "MS-DOS Prompt"
/// na tela toda, com linhas aparecendo como um programa rodando, e uma caixa de mensagem (que pode ser arrastada)
/// em que um Digimon leva uma cartinha do computador até o globo enquanto a barra de blocos enche.
/// </summary>
public class CarregamentoDos : MonoBehaviour
{
    private const int MaxLinhas = 34;

    /// <summary>Linhas do "programa" no começo (aparecem uma a uma, como no DOS).</summary>
    private static readonly string[] Abertura =
    {
        "Digimon(R) Gateway 95",
        "   (C)Copyright Digital World Corp 1981-1995.",
        "",
        "C:\\>cd \\GATEWAY",
        "C:\\GATEWAY>GATEWAY.EXE /DIGITAL",
        "Digital World Gateway 95  [Version 4.00.950]",
        "Loading HIMEM.SYS .................. OK",
        "Loading DIGIVICE.SYS ............... OK",
        "Loading DIGIMON.DRV ................ OK",
        "Mounting FILE_ISLAND.DAT ........... OK",
        "Scanning for wild Digimon .......... OK",
        "Opening the Digital Gate ...",
    };

    /// <summary>Linhas que o "programa" continua mostrando enquanto espera (uma de vez em quando, sem repetir).</summary>
    private static readonly string[] Extras =
    {
        "Checking DIGIVICE firmware ......... v1.95",
        "Syncing DIGIDEX.DB ................. OK",
        "Calibrating GPS beacon ............. OK",
        "Decrypting CREST.DAT ............... OK",
        "Allocating memory for Digi-Eggs .... 640K",
        "Pinging Primary Village ............ 12 ms",
        "Compressing data streams ........... OK",
        "Scanning for Dark Gears ............ none found",
        "Warming up the Digivolution core ... OK",
        "Establishing link with your partner  OK",
    };

    private TMP_Text _prompt, _mensagem;
    private readonly List<string> _linhas = new List<string>();
    private readonly Queue<string> _fila = new Queue<string>();
    private RectTransform _caixa, _caminho, _viajante;
    private Image _sprite;
    private Sprite[] _quadros;
    private float _progresso, _mostrado;
    private bool _cursor;
    private float _parado;
    private int _extra;

    public RectTransform BarraTrilho { get; private set; }
    public RectTransform BarraCheia { get; private set; }
    public TMP_Text Dica { get; private set; }
    public CanvasGroup Grupo { get; private set; }

    /// <summary>
    /// Monta o carregamento dentro de <paramref name="area"/> (uma prancheta do Figma, 1029 x 2228).
    /// <paramref name="viajante"/>: quem leva a carta (sem sprite, o Agumon).
    /// </summary>
    public static CarregamentoDos Montar(RectTransform area, DigimonBase viajante = null)
    {
        var c = area.gameObject.AddComponent<CarregamentoDos>();
        c.Construir(area, viajante);
        return c;
    }

    private void Construir(RectTransform area, DigimonBase viajante)
    {
        Grupo = gameObject.GetComponent<CanvasGroup>();
        if (Grupo == null) Grupo = gameObject.AddComponent<CanvasGroup>();
        // O prompt cobre a tela toda, por cima da janela "My Computer" (como na maquete).
        var desenho = area.GetComponent<AreaDeDesenho>();
        if (desenho != null) desenho.IgnorarJanela = true;

        var preto = FigmaUI.Ret(area, "Fundo", 0, 0, 1, 1);
        FigmaUI.TelaCheia(preto);
        FigmaUI.Imagem(preto, null, Color.black).raycastTarget = true;

        // Janela do prompt (tela toda).
        var janela = FigmaUI.Ret(area, "Dos", 0f, 0f, FigmaUI.Largura, FigmaUI.Altura);
        var conteudo = FigmaUI.Janela(janela, "MS-DOS Prompt", null, 42f);
        var icone = FigmaUI.Local(janela, "IconeDos", 10f, 10f, 34f, 34f);
        FigmaUI.Imagem(icone, Win95UI.Icone("dos")).preserveAspect = true;
        var titulo = janela.Find("Titulo/TextoTitulo") as RectTransform;
        if (titulo != null) titulo.offsetMin = new Vector2(48f, 0f);
        var tela = FigmaUI.Local(conteudo, "Tela", 0, 0, 1, 1);
        FigmaUI.Esticar(tela);
        FigmaUI.Imagem(tela, Win95UI.Liso, Color.black);
        _prompt = FigmaUI.Texto(tela, "", 24f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft, false);
        _prompt.color = new Color(0.75f, 0.75f, 0.75f);
        _prompt.textWrappingMode = TextWrappingModes.Normal;
        FigmaUI.Esticar(_prompt.rectTransform);
        _prompt.rectTransform.offsetMin = new Vector2(10f, 0f);
        _prompt.rectTransform.offsetMax = new Vector2(-10f, -12f);

        // Caixa de mensagem: computador -> Digimon com a carta -> globo, dica e barra.
        const float w = 900f, h = 470f;
        _caixa = FigmaUI.Ret(area, "Mensagem", (FigmaUI.Largura - w) / 2f, (FigmaUI.Altura - h) / 2f + 120f, w, h);
        var miolo = FigmaUI.Janela(_caixa, "Connecting to the Digital World...", null, 42f);
        var barraTitulo = _caixa.Find("Titulo");
        if (barraTitulo != null)
        {
            barraTitulo.gameObject.AddComponent<ArrastarJanela>().Alvo = _caixa;
            barraTitulo.GetComponent<Image>().raycastTarget = true; // recebe o arraste
        }

        var lado = 32f * Win95UI.Pixel;
        var pc = FigmaUI.Local(miolo, "Computador", 30f, 24f, lado, lado);
        FigmaUI.Imagem(pc, Win95UI.Icone("computador")).preserveAspect = true;
        var globo = FigmaUI.Local(miolo, "Globo", 0, 24f, lado, lado);
        globo.anchorMin = globo.anchorMax = new Vector2(1f, 1f);
        globo.pivot = new Vector2(1f, 1f);
        globo.anchoredPosition = new Vector2(-30f, -24f);
        FigmaUI.Imagem(globo, Win95UI.Icone("globo")).preserveAspect = true;

        // Caminho entre os dois ícones; o viajante anda nele conforme o progresso.
        _caminho = FigmaUI.Local(miolo, "Caminho", 30f + lado * 0.6f, 24f, w - 2f * (30f + lado * 0.6f) - 12f, lado);
        _viajante = FigmaUI.Local(_caminho, "Viajante", 0, 0, lado, lado);
        _viajante.anchorMin = _viajante.anchorMax = new Vector2(0f, 0.5f);
        _viajante.pivot = new Vector2(0.5f, 0.5f);
        _sprite = FigmaUI.Imagem(_viajante, null);
        _sprite.preserveAspect = true;
        // As sprites olham para a esquerda; o Digimon anda para a direita (a carta, filha, vira junto).
        _viajante.localScale = new Vector3(-1f, 1f, 1f);
        var ficha = viajante ?? CatalogoDigimon.Buscar("Agumon");
        _quadros = ficha != null ? SpritesDigimon.Quadros(ficha) : null;
        if (_quadros != null && _quadros.Length > 0) _sprite.sprite = _quadros[0];
        else _sprite.sprite = Win95UI.Icone("dos");
        // Cartinha na frente do Digimon (como no e-mail de Digimon Tamers).
        var carta = FigmaUI.Local(_viajante, "Carta", 0, 0, lado * 0.42f, lado * 0.3f);
        carta.anchorMin = carta.anchorMax = new Vector2(0f, 0.5f); // espelhado: fica na frente, à direita
        carta.pivot = new Vector2(0.5f, 0.5f);
        carta.anchoredPosition = new Vector2(lado * 0.08f, -lado * 0.05f);
        FigmaUI.Imagem(carta, Envelope());

        Dica = FigmaUI.TextoLocal(miolo, 30f, 120f, w - 80f, 130f, "", 26f, FigmaUI.Peso.Normal, TextAlignmentOptions.BottomLeft, false);
        Dica.textWrappingMode = TextWrappingModes.Normal;
        Dica.enableAutoSizing = true;
        Dica.fontSizeMin = 16f;
        Dica.fontSizeMax = 26f;
        BarraTrilho = FigmaUI.Local(miolo, "Barra", 30f, 262f, w - 80f, 44f);
        BarraCheia = TelaCarregamento.BarraFina(BarraTrilho);
        TelaCarregamento.AtualizarBarraFina(BarraTrilho, BarraCheia, 0f);
        _mensagem = FigmaUI.TextoLocal(miolo, 0f, 318f, w - 20f, 40f, "", 24f, FigmaUI.Peso.Normal, TextAlignmentOptions.Center, false);

        foreach (var l in Abertura) _fila.Enqueue(l);
        StartCoroutine(Digitar());
        StartCoroutine(Andar());
    }

    /// <summary>Uma linha nova no prompt (linhas "Algo... 12/279" seguidas substituem a anterior).</summary>
    public void Linha(string texto)
    {
        if (string.IsNullOrEmpty(texto)) return;
        _fila.Enqueue("> " + texto);
        if (_mensagem != null) _mensagem.text = texto;
    }

    /// <summary>Progresso de 0 a 1 (a barra é atualizada por quem chama; aqui anda o Digimon).</summary>
    public void Progresso(float p) => _progresso = Mathf.Clamp01(p);

    private IEnumerator Digitar()
    {
        while (true)
        {
            if (_fila.Count > 0)
            {
                var l = _fila.Dequeue();
                // Mesma etapa com outro número (ex.: "Loading Digimon data... 12/279"): troca a última linha.
                var prefixo = l.Contains("...") ? l.Substring(0, l.IndexOf("...")) : null;
                if (prefixo != null && _linhas.Count > 0 && _linhas[_linhas.Count - 1].StartsWith(prefixo)) _linhas[_linhas.Count - 1] = l;
                else _linhas.Add(l);
                while (_linhas.Count > MaxLinhas) _linhas.RemoveAt(0);
                Mostrar();
                yield return new WaitForSecondsRealtime(_fila.Count > 6 ? 0.03f : Random.Range(0.06f, 0.16f));
            }
            else
            {
                _cursor = !_cursor; // cursor piscando no fim
                Mostrar();
                yield return new WaitForSecondsRealtime(0.4f);
                // Parado há um tempo: o programa continua "trabalhando" com mais uma linha.
                _parado += 0.4f;
                if (_parado >= 1.2f && _extra < Extras.Length)
                {
                    _parado = 0f;
                    _fila.Enqueue(Extras[_extra++]);
                }
                continue;
            }
            _parado = 0f;
        }
    }

    private void Mostrar()
    {
        if (_prompt == null) return;
        _prompt.text = string.Join("\n", _linhas) + (_cursor ? "_" : "");
    }

    /// <summary>O Digimon anda do computador até o globo, trocando os quadros de andar.</summary>
    private IEnumerator Andar()
    {
        var quadro = 0;
        var proximo = 0f;
        while (true)
        {
            _mostrado = Mathf.MoveTowards(_mostrado, _progresso, Time.unscaledDeltaTime * 0.9f);
            if (_caminho != null && _viajante != null)
                _viajante.anchoredPosition = new Vector2(_caminho.rect.width * _mostrado, Mathf.Abs(Mathf.Sin(Time.unscaledTime * 9f)) * 6f);
            if (_quadros != null && _quadros.Length > 1 && Time.unscaledTime >= proximo)
            {
                proximo = Time.unscaledTime + 0.18f;
                quadro = 1 - quadro;
                _sprite.sprite = _quadros[quadro];
            }
            yield return null;
        }
    }

    private static Sprite _envelope;

    /// <summary>Envelope branco de pixel (10 x 7) com contorno preto.</summary>
    private static Sprite Envelope()
    {
        if (_envelope != null) return _envelope;
        const int w = 10, h = 7;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var borda = x == 0 || y == 0 || x == w - 1 || y == h - 1;
            var aba = (h - 1 - y) == Mathf.Min(x, w - 1 - x) && y > 1; // o "V" da aba
            t.SetPixel(x, y, borda || aba ? Color.black : Color.white);
        }
        t.Apply();
        _envelope = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 10f);
        return _envelope;
    }
}

/// <summary>Arrasta uma janela pela barra de título (dentro da tela).</summary>
public class ArrastarJanela : MonoBehaviour, IDragHandler, IBeginDragHandler
{
    public RectTransform Alvo;

    public void OnBeginDrag(PointerEventData e)
    {
        if (Alvo != null) Alvo.SetAsLastSibling();
    }

    public void OnDrag(PointerEventData e)
    {
        if (Alvo == null) return;
        var pai = Alvo.parent as RectTransform;
        if (pai == null) return;
        // Delta da tela para o espaço do pai (considera a escala do canvas / da prancheta).
        var escala = pai.lossyScale.x;
        if (escala <= 0f) return;
        var antes = Alvo.anchoredPosition;
        Alvo.anchoredPosition += e.delta / escala;
        // Não deixa a janela sair da área: a barra de título continua dentro (pelo menos 120 de largura à vista).
        var c = new Vector3[4];
        var p = new Vector3[4];
        Alvo.GetWorldCorners(c);
        pai.GetWorldCorners(p);
        var folga = 120f * escala;
        if (c[1].y > p[1].y || c[1].y < p[0].y + folga * 0.6f || c[2].x < p[0].x + folga || c[0].x > p[2].x - folga)
            Alvo.anchoredPosition = antes;
    }
}
