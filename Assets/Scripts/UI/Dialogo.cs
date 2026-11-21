using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sistema de diálogo (estilo NPC do Pokémon GO): o personagem 3D aparece grande, em busto, ocupando a largura da
/// tela, e a caixa de fala (no formato do painel de missão da HUD) fica presa no pé da tela. O texto aparece letra
/// por letra; tocar completa a frase e tocar de novo avança. Também pede o nome do Tamer.
///
/// As falas ficam em Resources/Dialogos/*.txt, uma por linha: "animacao|texto" (ex.: "win|Ho ho ho!").
///   {nome} = nome do Tamer · {parceiro} = espécie do parceiro
///   @quem Nome    troca quem fala (ex.: @quem Tentomon)
///   @nome         abre a tela para o Tamer digitar o nome
///   @missao id    entrega uma missão (ver Tutoriais.Missao)
///   @item Id N    dá N unidades de um item
/// Linhas com # são comentários.
/// </summary>
public class Dialogo : MonoBehaviour
{
    public struct Fala
    {
        public string Animacao;   // estado do Animator de quem fala (vazio = idle)
        public string Texto;
        public string Comando;    // "nome", "quem", "missao", "item" (linhas com @)
        public string Argumento;  // o resto da linha do comando
        public bool PedirNome => Comando == "nome";
    }

    private const float LetrasPorSegundo = 45f;
    private const float AlturaCaixa = 495f;   // sem contar a área da barra de gestos (330 + 50%)
    private const float AlturaJanela = 380f;  // tema Windows 95: a janela de e-mail flutuante é mais baixa
    private const int TamanhoRetrato = 1536;
    private const float LarguraCaixa = 1045f;  // um pouco mais larga que o painel de missão da HUD (999)

    /// <summary>A caixa acompanha a largura da prancheta do Figma (como o painel de missão da HUD).</summary>
    private void LateUpdate()
    {
        if (_caixa == null || _area == null) return;
        var k = _area.localScale.x > 0f ? _area.localScale.x : 1f;
        var largura = LarguraCaixa * k;
        if (!Mathf.Approximately(_caixa.sizeDelta.x, largura)) _caixa.sizeDelta = new Vector2(largura, _caixa.sizeDelta.y);
    }

    private Canvas _canvas;
    private RectTransform _fundoCanvas, _caixa, _seta, _area, _personagem;
    private RawImage _imagemPersonagem;
    private RawImage _retratoJanela; // tema Windows 95: o retrato dentro da janela de e-mail
    private RetratoVivo _retrato;
    private TMP_Text _quem, _texto;
    private bool _tocou, _pular;
    private int _animacao;

    /// <summary>O jogador tocou em "Skip": as falas seguintes passam direto (o nome ainda é pedido).</summary>
    public bool Pulando => _pular;

    /// <summary>Algum diálogo está aberto agora (os toques do jogo ficam bloqueados).</summary>
    public static bool Aberto { get; private set; }

    // ------------------------------------------------------------ Arquivo de falas

    /// <summary>Lê as falas de Resources/Dialogos/{nome}.txt.</summary>
    public static List<Fala> Carregar(string nome)
    {
        var lista = new List<Fala>();
        var arquivo = Resources.Load<TextAsset>("Dialogos/" + nome);
        if (arquivo == null) { Debug.LogWarning("[Diálogo] Não achei Resources/Dialogos/" + nome); return lista; }
        foreach (var bruta in arquivo.text.Split('\n'))
        {
            var linha = bruta.Trim();
            if (linha.Length == 0 || linha.StartsWith("#")) continue;
            if (linha.StartsWith("@"))
            {
                var espaco = linha.IndexOf(' ');
                lista.Add(new Fala
                {
                    Comando = (espaco > 0 ? linha.Substring(1, espaco - 1) : linha.Substring(1)).ToLowerInvariant(),
                    Argumento = espaco > 0 ? linha.Substring(espaco + 1).Trim() : ""
                });
                continue;
            }
            var barra = linha.IndexOf('|');
            lista.Add(barra >= 0
                ? new Fala { Animacao = linha.Substring(0, barra).Trim(), Texto = linha.Substring(barra + 1).Trim() }
                : new Fala { Texto = linha });
        }
        return lista;
    }

    /// <summary>
    /// Roda um diálogo inteiro do arquivo (com o personagem, o nome, missões e itens) e fecha no fim.
    /// <paramref name="quem"/> = quem fala no começo (o arquivo pode trocar com @quem).
    /// </summary>
    public static IEnumerator Rodar(string arquivo, string quem = "Jijimon")
    {
        var falas = Carregar(arquivo);
        if (falas.Count == 0) yield break;
        var d = Criar(quem, CatalogoDigimon.Buscar(quem));
        yield return d.RodarFalas(falas);
        d.Fechar();
    }

    /// <summary>Roda uma lista de falas nesta caixa (sem fechar no fim).</summary>
    public IEnumerator RodarFalas(List<Fala> falas)
    {
        var perfil = PerfilJogador.Atual;
        foreach (var f in falas)
        {
            switch (f.Comando)
            {
                case "nome":
                    yield return PedirNome(perfil.nome, n => { perfil.nome = n; perfil.Salvar(); });
                    Animar("win");
                    continue;
                case "quem":
                    TrocarPersonagem(f.Argumento, CatalogoDigimon.Buscar(f.Argumento));
                    continue;
                case "missao":
                    Tutoriais.EntregarMissao(f.Argumento);
                    continue;
                case "item":
                    Tutoriais.DarItem(f.Argumento);
                    continue;
            }
            if (_pular) continue;
            Animar(f.Animacao);
            yield return Falar(Preencher(f.Texto));
        }
    }

    /// <summary>Troca {nome} e {parceiro} pelos do jogador.</summary>
    public static string Preencher(string texto)
    {
        if (string.IsNullOrEmpty(texto)) return "";
        var p = PerfilJogador.Atual;
        var parceiro = p.Parceiro != null && p.Parceiro.Ficha != null ? p.Parceiro.Ficha.name : "your partner";
        return texto.Replace("{nome}", p.nome).Replace("{parceiro}", parceiro);
    }

    // ------------------------------------------------------------ Montagem

    /// <summary>Cria a caixa de diálogo com o personagem <paramref name="retrato"/> em busto (escondida até a primeira fala).</summary>
    public static Dialogo Criar(string quem, DigimonBase retrato = null)
    {
        var go = new GameObject("Dialogo");
        var d = go.AddComponent<Dialogo>();
        d.Montar(quem, retrato);
        Aberto = true;
        return d;
    }

    private void Montar(string quem, DigimonBase retrato)
    {
        _area = FigmaUI.Tela(transform, "Canvas", 300); // área segura nas medidas do Figma (Skip, popup do nome)
        _canvas = _area.GetComponentInParent<Canvas>();
        _fundoCanvas = (RectTransform)_canvas.transform;

        // Toque em qualquer lugar da tela avança (também bloqueia os toques no jogo atrás).
        var toque = Esticado("Toque", _fundoCanvas);
        FigmaUI.BotaoEm(toque, () => _tocou = true);

        // Personagem em busto: quadrado da largura da tela, apoiado em cima da caixa (um pouco atrás dela).
        _personagem = new GameObject("Personagem", typeof(RectTransform)).GetComponent<RectTransform>();
        _personagem.SetParent(_fundoCanvas, false);
        // A janela do retrato é MargemBusto x maior que o busto: a imagem passa das bordas da tela na mesma proporção.
        var sobra = (RetratoVivo.MargemBusto - 1f) * 0.5f;
        _personagem.anchorMin = new Vector2(-sobra, 0f);
        _personagem.anchorMax = new Vector2(1f + sobra, 0f);
        _personagem.pivot = new Vector2(0.5f, 0f);
        var ajuste = _personagem.gameObject.AddComponent<AspectRatioFitter>();
        ajuste.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
        ajuste.aspectRatio = 1f;
        _imagemPersonagem = _personagem.gameObject.AddComponent<RawImage>();
        _imagemPersonagem.raycastTarget = false;
        TrocarPersonagem(quem, retrato);

        // Caixa no formato e na largura do painel de missão da HUD (999 do Figma), centralizada e presa no pé da tela.
        var inset = AreaGestos();
        _caixa = new GameObject("Caixa", typeof(RectTransform)).GetComponent<RectTransform>();
        _caixa.SetParent(_fundoCanvas, false);
        _caixa.anchorMin = _caixa.anchorMax = new Vector2(0.5f, 0f);
        _caixa.pivot = new Vector2(0.5f, 0f);
        _caixa.sizeDelta = new Vector2(LarguraCaixa, AlturaCaixa + inset);
        _caixa.anchoredPosition = new Vector2(0f, -14f); // a borda de baixo do painel fica para fora da tela
        FigmaUI.Imagem(_caixa, FigmaUI.S("hud_painel_missao")).raycastTarget = false; // o toque passa para o "Toque" (avançar)
        _personagem.anchoredPosition = new Vector2(0f, AlturaCaixa + inset - 60f);

        if (TemaUI.Win95)
        {
            // Tema Windows 95 (referência: o e-mail de Digimon Adventure / Tamers): uma janela de e-mail com o nome de
            // quem fala na barra de título, o retrato numa moldura à esquerda e a fala à direita, sobre o fundo lilás
            // quadriculado. O busto grande por cima não aparece (o retrato está dentro da janela).
            // Janela flutuante: mais estreita que a tela e solta acima da barra de tarefas (dá para arrastar).
            _caixa.sizeDelta = new Vector2(LarguraCaixa - 110f, AlturaJanela);
            _caixa.anchoredPosition = new Vector2(0f, inset + 120f);
            _personagem.localScale = Vector3.zero;
            var borda = 3f * Win95UI.Pixel;
            const float alturaTitulo = 48f;
            var barra = Topo(_caixa, "Titulo", borda, borda, borda, alturaTitulo);
            FigmaUI.Imagem(barra, Win95UI.Liso, Win95UI.Azul);
            var icone = FigmaUI.Local(barra, "Icone", 8f, 5f, 38f, 38f);
            FigmaUI.Imagem(icone, Win95UI.Icone("globo")).preserveAspect = true;
            _quem = FigmaUI.Texto(barra, TituloJanela(quem), 30f, FigmaUI.Peso.Negrito, TextAlignmentOptions.MidlineLeft, false);
            FigmaUI.Esticar(_quem.rectTransform);
            _quem.rectTransform.offsetMin = new Vector2(54f, 0f);
            _quem.rectTransform.offsetMax = new Vector2(-150f, 0f);
            _quem.color = Color.white;
            // Minimizar / maximizar / fechar (enfeite, como na referência).
            for (var i = 0; i < 3; i++)
            {
                var b = FigmaUI.Local(barra, "Botao" + i, 0, 0, 40f, 36f);
                b.anchorMin = b.anchorMax = new Vector2(1f, 0.5f);
                b.pivot = new Vector2(1f, 0.5f);
                b.anchoredPosition = new Vector2(-4f - (2 - i) * 42f - (i < 2 ? 4f : 0f), 0f);
                FigmaUI.Imagem(b, Win95UI.Elevado);
                var t = FigmaUI.Texto(b, i == 0 ? "_" : i == 1 ? "□" : "x", 26f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center, false);
                FigmaUI.Esticar(t.rectTransform);
            }
            var corpo = Topo(_caixa, "Corpo", borda, borda + alturaTitulo + 2f, borda, AlturaJanela - 2f * borda - alturaTitulo - 2f);
            FigmaUI.Imagem(corpo, Win95UI.Liso, new Color32(0xD6, 0xD6, 0xEA, 0xFF)); // lilás claro liso (sem quadriculado)
            // Retrato (o mesmo busto renderizado) numa moldura afundada com céu azul atrás.
            var lado = AlturaJanela - 2f * borda - alturaTitulo - 70f;
            var moldura = FigmaUI.Local(corpo, "Retrato", 26f, 32f, lado, lado); // quadrada
            FigmaUI.Imagem(moldura, Win95UI.AfundadoFino);
            var ceu = FigmaUI.Local(moldura, "Ceu", 0, 0, 1, 1);
            FigmaUI.Esticar(ceu);
            ceu.offsetMin = new Vector2(Win95UI.Pixel, Win95UI.Pixel);
            ceu.offsetMax = new Vector2(-Win95UI.Pixel, -Win95UI.Pixel);
            FigmaUI.Imagem(ceu, Win95UI.Liso, new Color(0.62f, 0.78f, 0.95f));
            ceu.gameObject.AddComponent<RectMask2D>();
            _retratoJanela = new GameObject("Busto", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            _retratoJanela.rectTransform.SetParent(ceu, false);
            _retratoJanela.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            _retratoJanela.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _retratoJanela.rectTransform.pivot = new Vector2(0.5f, 0f);
            // O busto é renderizado com folga em volta: ampliado, a cabeça e o peito enchem a moldura.
            _retratoJanela.rectTransform.sizeDelta = new Vector2(lado * 2.1f, lado * 2.1f);
            _retratoJanela.rectTransform.anchoredPosition = new Vector2(0f, -lado * 0.42f);
            _retratoJanela.raycastTarget = false;
            _retratoJanela.texture = _imagemPersonagem.texture;
            _retratoJanela.enabled = _imagemPersonagem.texture != null;
            // A fala fica num campo de texto do Windows 95 (caixa branca afundada), à direita do retrato.
            var campo = FigmaUI.Local(corpo, "Campo", 0, 0, 1, 1);
            FigmaUI.Esticar(campo);
            campo.offsetMin = new Vector2(26f + lado + 26f, 32f);
            campo.offsetMax = new Vector2(-26f, -32f);
            FigmaUI.Imagem(campo, Win95UI.Afundado);
            _texto = FigmaUI.Texto(campo, "", 34f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft, false);
            FigmaUI.Esticar(_texto.rectTransform);
            _texto.rectTransform.offsetMin = new Vector2(22f, 50f);
            _texto.rectTransform.offsetMax = new Vector2(-22f, -18f);
            _texto.textWrappingMode = TextWrappingModes.Normal;
        }
        else
        {
            // Nome (título), divisória e fala, como no painel de missão.
            _quem = FigmaUI.Texto(Topo(_caixa, "Quem", 60f, 34f, 60f, 64f), quem, 46f, FigmaUI.Peso.Negrito, TextAlignmentOptions.MidlineLeft);
            FigmaUI.Esticar(_quem.rectTransform);
            FigmaUI.Imagem(Topo(_caixa, "Divisor", 60f, 102f, 60f, 4f), FigmaUI.S("divisor"));
            _texto = FigmaUI.Texto(Topo(_caixa, "Fala", 60f, 122f, 70f, AlturaCaixa - 150f), "", 36f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft);
            FigmaUI.Esticar(_texto.rectTransform);
            _texto.textWrappingMode = TextWrappingModes.Normal;
            _texto.lineSpacing = -4f;
        }

        // Setinha piscando no canto: "toque para continuar" (a seta do balão do Scan, apontando para baixo).
        _seta = new GameObject("Seta", typeof(RectTransform)).GetComponent<RectTransform>();
        _seta.SetParent(_caixa, false);
        _seta.anchorMin = _seta.anchorMax = new Vector2(1f, 1f);
        _seta.pivot = new Vector2(0.5f, 0.5f);
        _seta.sizeDelta = new Vector2(40f, 40f);
        _seta.anchoredPosition = TemaUI.Win95 ? new Vector2(-75f, -(AlturaJanela - 85f)) : new Vector2(-70f, -(AlturaCaixa - 50f)); // Windows 95: dentro do campo de texto
        _seta.localEulerAngles = new Vector3(0, 0, 180f);
        FigmaUI.Imagem(_seta, FigmaUI.S("scan_seta_balao"));

        // "Skip" no canto de cima (dentro da área segura): o botão padrão do jogo, menor.
        var pular = FigmaUI.BotaoBack(_area, FigmaUI.Largura - 260f, 50f, () => { _pular = true; _tocou = true; }, "Skip", 0.55f);
        pular.name = "Pular";

        // Ordem de desenho/toque: o "Toque" (avançar) embaixo de tudo; a área segura (Skip e popup do nome) por cima
        // de tudo. Antes o "Toque" ficava por cima e roubava os toques do Skip e do campo do nome.
        toque.SetAsFirstSibling();
        _area.SetAsLastSibling();
        foreach (var g in _caixa.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
        if (TemaUI.Win95)
        {
            // A barra de título arrasta a janela (e não avança a fala); o resto continua passando o toque.
            var barraTitulo = _caixa.Find("Titulo");
            if (barraTitulo != null)
            {
                barraTitulo.GetComponent<Image>().raycastTarget = true;
                barraTitulo.gameObject.AddComponent<ArrastarJanela>().Alvo = _caixa;
            }
        }

        MostrarCaixa(false);
        StartCoroutine(Entrar());
    }

    /// <summary>Retângulo preso no topo de <paramref name="pai"/>, com margens à esquerda e à direita.</summary>
    private static RectTransform Topo(RectTransform pai, string nome, float esquerda, float y, float direita, float altura)
    {
        var rt = new GameObject(nome, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(pai, false);
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(esquerda, -(y + altura));
        rt.offsetMax = new Vector2(-direita, -y);
        return rt;
    }

    private static RectTransform Esticado(string nome, RectTransform pai)
    {
        var rt = new GameObject(nome, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(pai, false);
        FigmaUI.Esticar(rt);
        return rt;
    }

    /// <summary>Altura da barra de gestos / borda de baixo do aparelho, em unidades do canvas.</summary>
    private float AreaGestos()
    {
        var escala = _canvas != null ? _canvas.scaleFactor : 1f;
        return escala > 0f ? (Screen.safeArea.yMin + Win95Shell.BaixoPx) / escala : 0f; // + barra de tarefas do tema Windows 95
    }

    /// <summary>Título da caixa: no tema Windows 95 é a barra de título do WordPad ("Jijimon - WordPad").</summary>
    private static string TituloJanela(string quem) => TemaUI.Win95 && !string.IsNullOrEmpty(quem) ? quem + " - Digi-Mail" : quem;

    /// <summary>Troca quem está falando (nome e modelo em busto).</summary>
    public void TrocarPersonagem(string quem, DigimonBase ficha)
    {
        if (_quem != null) _quem.text = TituloJanela(quem);
        if (_retrato != null) Destroy(_retrato.gameObject);
        _retrato = ficha != null ? RetratoVivo.Criar(ficha, TamanhoRetrato, false, true) : null;
        _imagemPersonagem.texture = _retrato != null ? _retrato.Textura : null;
        _imagemPersonagem.enabled = _retrato != null;
        if (_retratoJanela != null)
        {
            _retratoJanela.texture = _imagemPersonagem.texture;
            _retratoJanela.enabled = _retrato != null;
        }
    }

    /// <summary>Entrada: o personagem e a caixa sobem do pé da tela.</summary>
    private IEnumerator Entrar()
    {
        var alvoPersonagem = _personagem.anchoredPosition;
        for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            var p = 1f - Mathf.Pow(1f - t / 0.35f, 3f);
            _personagem.anchoredPosition = alvoPersonagem + Vector2.down * (500f * (1f - p));
            _imagemPersonagem.color = new Color(1, 1, 1, p);
            yield return null;
        }
        _personagem.anchoredPosition = alvoPersonagem;
        _imagemPersonagem.color = Color.white;
    }

    private void MostrarCaixa(bool sim) => _caixa.gameObject.SetActive(sim);

    // ------------------------------------------------------------ Falas

    /// <summary>Toca uma animação de quem fala (estado do Animator) e volta para o idle quando ela acaba.</summary>
    public void Animar(string estado)
    {
        var anim = _retrato != null ? _retrato.Animador : null;
        if (anim == null || anim.runtimeAnimatorController == null) return;
        if (string.IsNullOrEmpty(estado)) estado = "idle";
        if (!anim.HasState(0, Animator.StringToHash(estado))) return;
        anim.CrossFadeInFixedTime(estado, 0.2f);
        var id = ++_animacao;
        if (estado != "idle") StartCoroutine(VoltarAoIdle(anim, estado, id));
    }

    private IEnumerator VoltarAoIdle(Animator anim, string estado, int id)
    {
        yield return new WaitForSecondsRealtime(0.3f);
        while (anim != null && id == _animacao)
        {
            var st = anim.GetCurrentAnimatorStateInfo(0);
            if (!st.IsName(estado) || st.normalizedTime >= 0.95f) break;
            yield return null;
        }
        if (anim != null && id == _animacao && anim.HasState(0, Animator.StringToHash("idle")))
            anim.CrossFadeInFixedTime("idle", 0.25f);
    }

    /// <summary>Mostra uma fala letra por letra e espera o toque. Com "Skip", passa direto.</summary>
    public IEnumerator Falar(string texto)
    {
        if (_pular) yield break;
        MostrarCaixa(true);
        _texto.text = texto;
        _texto.maxVisibleCharacters = 0;
        _texto.ForceMeshUpdate();
        var total = _texto.textInfo.characterCount;
        _tocou = false;
        _seta.gameObject.SetActive(false);
        for (float letras = 0f; letras < total; letras += Time.unscaledDeltaTime * LetrasPorSegundo)
        {
            if (_tocou) break; // tocou no meio: completa a frase
            _texto.maxVisibleCharacters = Mathf.FloorToInt(letras);
            yield return null;
        }
        _texto.maxVisibleCharacters = total;
        if (_pular) yield break;
        _tocou = false;
        _seta.gameObject.SetActive(true);
        var img = _seta.GetComponent<Image>();
        while (!_tocou)
        {
            var rgb = TemaUI.Win95 ? 0f : 1f; // seta preta na folha branca do tema Windows 95
            img.color = new Color(rgb, rgb, rgb, 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)));
            yield return null;
        }
        _tocou = false;
    }

    /// <summary>Popup para o Tamer digitar o nome (até 16 letras). <paramref name="pronto"/> recebe o nome.</summary>
    public IEnumerator PedirNome(string atual, Action<string> pronto)
    {
        MostrarCaixa(false);
        _personagem.gameObject.SetActive(false); // o personagem some enquanto o Tamer digita o nome
        // Popup no formato da tela de recompensa (pasta com aba, borda branca e grade de pixels).
        const float x = 79f, y = 560f, w = 872f, h = 620f;
        var grupo = FigmaUI.Ret(_area, "Nome", 0, 0, FigmaUI.Largura, FigmaUI.Altura);
        var sprite = FigmaUI.S("painel_recompensa");
        FigmaUI.Imagem(FigmaUI.Ret(grupo, "Borda", x - 4f, y - 4f, w + 8f, h + 8f), sprite, Color.white);
        var painel = FigmaUI.Ret(grupo, "Painel", x, y, w, h);
        FigmaUI.Imagem(painel, sprite);
        painel.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        FigmaUI.Imagem(FigmaUI.Local(painel, "Textura", 0, 0, w, h), FigmaUI.S("textura_pixel"), new Color(1, 1, 1, 0.15f));

        var titulo = FigmaUI.Texto(FigmaUI.Local(painel, "Titulo", 40f, 95f, w - 80f, 70f), "What's your name, Tamer?", 46f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center);
        FigmaUI.Esticar(titulo.rectTransform);
        FigmaUI.Imagem(FigmaUI.Local(painel, "Divisor", 91f, 190f, 690f, 5f), FigmaUI.S("divisor"));

        // Campo de texto do jogo (o mesmo da busca do Storage, ajustado ao popup) e o botão OK padrão.
        var campo = TelaStorage.CampoBusca(grupo, y + 250f, null);
        var caixaCampo = (RectTransform)campo.transform.parent;
        FigmaUI.Posicionar(caixaCampo, x + 45f, y + 250f, 947f, 80f);
        caixaCampo.localScale = Vector3.one * ((w - 90f) / 947f);
        campo.placeholder.GetComponent<TMP_Text>().text = "Tamer name";
        campo.characterLimit = 16;
        campo.text = atual == "Tamer" ? "" : atual ?? "";
        var aviso = FigmaUI.TextoEm(grupo, x, y + 350f, w, 50f, "", 30f, FigmaUI.Peso.Normal);
        aviso.color = new Color(1f, 0.85f, 0.4f);
        string escolhido = null;
        var ok = FigmaUI.BotaoBack(grupo, x + 238f, y + 440f, () =>
        {
            var v = campo.text.Trim();
            if (v.Length == 0) { aviso.text = "Type a name first."; return; }
            escolhido = v;
        }, "OK");
        ok.name = "Botao_OK";
        campo.onSubmit.AddListener(_ => ok.onClick.Invoke());
        campo.ActivateInputField();
        while (escolhido == null) yield return null;
        Destroy(grupo.gameObject);
        _personagem.gameObject.SetActive(true);
        pronto?.Invoke(escolhido);
    }

    public void Fechar() => Destroy(gameObject);

    private void OnDestroy()
    {
        if (_retrato != null) Destroy(_retrato.gameObject);
        Aberto = FindObjectsByType<Dialogo>(FindObjectsSortMode.None).Length > 1;
    }
}
