using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tema Windows 95 (maquetes do Figma "Digimon World Gateway 95 UI"): o jogo fica dentro de uma janela "Digital World Gateway"
/// (barra de título, menu File / Edit / View / Help, barra de status) com a barra de tarefas embaixo (Menu e abas
/// das telas abertas). As telas, a HUD do mapa e os diálogos ficam dentro da janela: as margens dela
/// (<see cref="TopoPx"/> e <see cref="BaixoPx"/>) são descontadas da área segura (<see cref="UIResponsiva"/>).
/// </summary>
public class Win95Shell : MonoBehaviour
{
    // Alturas nas medidas das maquetes (tela de 1029 de largura).
    private const float AlturaTitulo = 42f;
    private const float AlturaMenu = 46f;
    private const float AlturaStatus = 34f;
    private const float AlturaTarefas = 115f; // bem maior que a maquete (66) para ler e tocar melhor no celular
    private static float Borda => 3f * Win95UI.Pixel;

    /// <summary>Margem de cima da janela (abaixo da área segura), em pixels da tela.</summary>
    public static float TopoPx { get; private set; }

    /// <summary>Margem de baixo (barra de status + barra de tarefas), acima da área segura, em pixels da tela.</summary>
    public static float BaixoPx { get; private set; }

    /// <summary>Muda quando as margens mudam (quem se encaixa na área segura recalcula).</summary>
    public static int Versao { get; private set; }

    public static bool Ativo => _atual != null;
    private static Win95Shell _atual;

    private static readonly string[] CenasComJanela = { Cenas.Mapa, Cenas.Cuidado, Cenas.Digitama, Cenas.MenuPrincipal };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
        AoCarregar(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void AoCarregar(Scene cena, LoadSceneMode modo)
    {
        if (modo != LoadSceneMode.Single) return;
        if (!TemaUI.Win95 || Array.IndexOf(CenasComJanela, cena.name) < 0)
        {
            DefinirMargens(0f, 0f);
            return;
        }
        if (_atual != null) return;
        var go = new GameObject("Win95Shell");
        SceneManager.MoveGameObjectToScene(go, cena);
        go.AddComponent<Win95Shell>();
    }

    private static void DefinirMargens(float topo, float baixo)
    {
        if (Mathf.Abs(topo - TopoPx) < 0.5f && Mathf.Abs(baixo - BaixoPx) < 0.5f) return;
        TopoPx = topo;
        BaixoPx = baixo;
        Versao++;
    }

    /// <summary>Tira da área (em pixels da tela) a parte coberta pela janela e pela barra de tarefas.</summary>
    public static Rect Recortar(Rect area)
    {
        if (!Ativo) return area;
        area.yMax -= TopoPx;
        area.yMin += BaixoPx;
        return area;
    }

    // ------------------------------------------------------------ Montagem

    private Canvas _canvas;
    private RectTransform _fundoTopo, _fundoBaixo, _ladoEsq, _ladoDir;

    /// <summary>Faixa cinza extra nas laterais (telas de celular com bordas curvas cortam a borda fina da janela).</summary>
    private const float MargemLado = 16f;
    private RectTransform _raiz, _notch, _moldura, _titulo, _menu, _status, _tarefas, _abas;
    private TMP_Text _textoTitulo, _textoStatus, _relogio, _creditos;
    private GameObject _menuAberto;
    private Vector2Int _tela;
    private Rect _seguro;
    private string _tituloMostrado;
    private TelaFigma _telaAbas;
    private float _proximoStatus;


    private void Awake()
    {
        _atual = this;
        _canvas = FigmaUI.Canvas(transform, "Canvas", 900);
        _raiz = (RectTransform)_canvas.transform;

        _notch = Faixa("Notch", Color.black);
        // Fundo cinza contínuo atrás das barras de cima e de baixo (sem frestas mostrando o mapa entre elas).
        _fundoTopo = Faixa("FundoTopo", Win95UI.Cinza);
        _fundoBaixo = Faixa("FundoBaixo", Win95UI.Cinza);
        _ladoEsq = Faixa("LadoEsq", Win95UI.Cinza);
        _ladoDir = Faixa("LadoDir", Win95UI.Cinza);

        // Moldura da janela (só a borda em relevo: o jogo aparece no meio).
        _moldura = Faixa("Moldura", Color.white);
        var m = _moldura.GetComponent<Image>();
        m.sprite = Win95UI.Elevado;
        m.type = Image.Type.Sliced;
        m.fillCenter = false;

        MontarTitulo();
        MontarMenu();
        MontarStatus();
        MontarTarefas();
    }

    private void OnDestroy()
    {
        if (Niantic.Lightship.Maps.LightshipMapManager.MostrarCreditos == (Func<string, bool>)MostrarCreditos)
            Niantic.Lightship.Maps.LightshipMapManager.MostrarCreditos = null;
        if (_atual == this)
        {
            _atual = null;
            DefinirMargens(0f, 0f);
        }
    }

    private RectTransform Faixa(string nome, Color cor)
    {
        var rt = FigmaUI.Local(_raiz, nome, 0, 0, 1, 1);
        FigmaUI.Imagem(rt, Win95UI.Liso, cor);
        return rt;
    }

    private static Sprite Icone => Win95UI.Icone("digivice") ?? EstiloUI.Atual.IconeDigivice; // botão Start
    private static Sprite IconeJanela => Win95UI.Icone("c95_mapa"); // janela "Digital World Gateway"

    private void MontarTitulo()
    {
        _titulo = FigmaUI.BarraTitulo(_raiz, "Digital World Gateway", null, AlturaTitulo);
        _textoTitulo = _titulo.Find("TextoTitulo").GetComponent<TMP_Text>();
        _textoTitulo.rectTransform.offsetMin = new Vector2(AlturaTitulo + 6f, 0f);
        _textoTitulo.rectTransform.offsetMax = new Vector2(-(AlturaTitulo * 3.4f + 16f), 0f);
        var icone = FigmaUI.Local(_titulo, "Icone", 6f, 4f, AlturaTitulo - 8f, AlturaTitulo - 8f);
        FigmaUI.Imagem(icone, IconeJanela ?? Icone).preserveAspect = true;

        // Minimizar, maximizar (enfeite) e fechar (fecha a tela aberta).
        var lado = AlturaTitulo - 2f * Win95UI.Pixel - 4f;
        var botoes = new (string rotulo, Action acao)[] { ("_", null), ("□", null), ("x", FecharTela) };
        for (var i = 0; i < botoes.Length; i++)
        {
            var b = FigmaUI.Local(_titulo, "Botao" + i, 0, 0, lado * 1.15f, lado);
            b.anchorMin = b.anchorMax = new Vector2(1f, 0.5f);
            b.pivot = new Vector2(1f, 0.5f);
            // Fechar encostado na direita; minimizar e maximizar juntos, com 2 px de folga antes do fechar.
            var x = -16f + (i == 2 ? -Win95UI.Pixel : -Win95UI.Pixel - (2 - i) * lado * 1.15f - 2f * Win95UI.Pixel); // 16 de folga da borda direita
            b.anchoredPosition = new Vector2(x, 0f);
            var acao = botoes[i].acao;
            FigmaUI.BotaoWin95(b, botoes[i].rotulo, lado * 0.8f, () => acao?.Invoke());
        }
    }

    private void MontarMenu()
    {
        _menu = Faixa("Menu", Win95UI.Cinza);
        var itens = new (string nome, Func<List<(string, Action)>> opcoes)[]
        {
            ("<u>F</u>ile", OpcoesArquivo),
            ("<u>E</u>dit", OpcoesEditar),
            ("<u>V</u>iew", OpcoesVer),
            ("<u>H</u>elp", OpcoesAjuda),
        };
        var x = 10f;
        foreach (var (nome, opcoes) in itens)
        {
            var w = 30f + (nome.Length - 7) * 18f;
            var rt = FigmaUI.Local(_menu, "Item", x, 0, w, AlturaMenu);
            var t = FigmaUI.Texto(rt, nome, 28f, FigmaUI.Peso.Normal, TextAlignmentOptions.Center, false);
            FigmaUI.Esticar(t.rectTransform);
            var pos = x;
            FigmaUI.BotaoEm(rt, () => AbrirMenu(opcoes(), new Vector2(pos, -1f), false, rt));
            x += w + 8f;
        }
    }

    private void MontarStatus()
    {
        _status = Faixa("Status", Win95UI.Cinza);
        var esq = FigmaUI.Local(_status, "Campo1", 2f, 2f, 1, AlturaStatus - 4f);
        esq.anchorMin = Vector2.zero;
        esq.anchorMax = new Vector2(0.36f, 1f);
        esq.offsetMax = new Vector2(-2f, -2f);
        esq.offsetMin = new Vector2(2f, 2f);
        FigmaUI.Imagem(esq, Win95UI.AfundadoFino);
        _textoStatus = FigmaUI.Texto(esq, "0 object(s)", 22f, FigmaUI.Peso.Normal, TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(_textoStatus.rectTransform);
        _textoStatus.rectTransform.offsetMin = new Vector2(8f, 0f);
        var dir = FigmaUI.Local(_status, "Campo2", 0, 0, 1, 1);
        dir.anchorMin = new Vector2(0.36f, 0f);
        dir.anchorMax = Vector2.one;
        dir.offsetMin = new Vector2(2f, 2f);
        dir.offsetMax = new Vector2(-2f, -2f);
        FigmaUI.Imagem(dir, Win95UI.AfundadoFino);
        // Créditos do mapa (obrigatórios) no campo da direita, em vez de por cima da barra de tarefas.
        _creditos = FigmaUI.Texto(dir, "", 20f, FigmaUI.Peso.Normal, TextAlignmentOptions.MidlineLeft, false);
        FigmaUI.Esticar(_creditos.rectTransform);
        _creditos.rectTransform.offsetMin = new Vector2(8f, 0f);
        _creditos.rectTransform.offsetMax = new Vector2(-6f, 0f);
        _creditos.enableAutoSizing = true;
        _creditos.fontSizeMin = 10f;
        _creditos.fontSizeMax = 20f;
        Niantic.Lightship.Maps.LightshipMapManager.MostrarCreditos = MostrarCreditos;
    }

    private bool MostrarCreditos(string texto)
    {
        if (this == null || _creditos == null) return false;
        if (_creditos.text != texto) _creditos.text = texto;
        return true;
    }

    private void MontarTarefas()
    {
        _tarefas = Faixa("Tarefas", Win95UI.Cinza);
        var linha = FigmaUI.Local(_tarefas, "Luz", 0, 0, 1, Win95UI.Pixel);
        linha.anchorMax = new Vector2(1f, 1f);
        linha.offsetMax = new Vector2(0f, linha.offsetMax.y);
        FigmaUI.Imagem(linha, Win95UI.Liso, Win95UI.Branco);

        // Menu: um botão com o mesmo visual das abas (sem ícone). No mapa abre a área de trabalho com os ícones do
        // jogo; nas outras cenas, o menu com "About".
        _botaoMenu = FigmaUI.Local(_tarefas, "Menu", 22f, 8f, LarguraMenu, AlturaTarefas - 14f);
        var menu = _botaoMenu;
        FigmaUI.BotaoWin95(menu, "", 1f, () =>
        {
            if (ComMenus) AlternarAreaDeTrabalho(); // mapa e Care: área de trabalho com todos os menus
            else AbrirMenu(OpcoesIniciar(), Vector2.zero, true, menu);
        });
        var ts = FigmaUI.Texto(menu, "Menu", 40f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Center, false);
        FigmaUI.Esticar(ts.rectTransform);

        // Relógio no canto direito (área afundada, como a bandeja do Windows 95).
        var bandeja = FigmaUI.Local(_tarefas, "Relogio", 0f, 8f, LarguraRelogio, AlturaTarefas - 14f);
        bandeja.anchorMin = bandeja.anchorMax = new Vector2(1f, 1f);
        bandeja.pivot = new Vector2(1f, 1f);
        bandeja.anchoredPosition = new Vector2(-22f, -8f);
        FigmaUI.Imagem(bandeja, Win95UI.AfundadoCinza);
        // Duas linhas, como ícones da bandeja do Windows 95:
        //   em cima: notificações (liga/desliga) e os BIT do Tamer;
        //   embaixo: alto-falante (liga/desliga o som) e o relógio.
        var alturaBandeja = AlturaTarefas - 14f;
        var meia = alturaBandeja / 2f;
        var lado = meia - 10f;

        var aviso = FigmaUI.Local(bandeja, "Notificacoes", 14f, (meia - lado) / 2f + 2f, lado, lado);
        _iconeAvisos = FigmaUI.Imagem(aviso, Win95UI.Icone("aviso"));
        _iconeAvisos.preserveAspect = true;
        _iconeAvisos.raycastTarget = true;
        FigmaUI.BotaoEm(aviso, AlternarNotificacoes).transition = Selectable.Transition.None;
        _bits = FigmaUI.Texto(bandeja, "", 30f, FigmaUI.Peso.Normal, TextAlignmentOptions.Center, false);
        Linha(_bits.rectTransform, 0f, meia, 14f + lado);

        var som = FigmaUI.Local(bandeja, "Som", 14f, meia + (meia - lado) / 2f - 2f, lado, lado);
        _iconeSom = FigmaUI.Imagem(som, Win95UI.Icone(PerfilJogador.Atual.somLigado ? "som" : "som_mudo"));
        _iconeSom.preserveAspect = true;
        _iconeSom.raycastTarget = true;
        FigmaUI.BotaoEm(som, AlternarSom).transition = Selectable.Transition.None;
        _relogio = FigmaUI.Texto(bandeja, HoraAgora(), 34f, FigmaUI.Peso.Normal, TextAlignmentOptions.Center, false);
        Linha(_relogio.rectTransform, meia, meia, 14f + lado);
        AtualizarBandeja();

        // Abas das janelas abertas: quadradas, só com o ícone, entre o Menu e o relógio.
        _abas = FigmaUI.Local(_tarefas, "Abas", 22f + LarguraMenu + FolgaAbas, 8f, 1, AlturaTarefas - 14f);
        _abas.anchorMax = new Vector2(1f, 1f);
        _abas.offsetMax = new Vector2(-22f - LarguraRelogio - FolgaAbas, -8f);
        AtualizarAbas(true);
    }

    private static string HoraAgora() => DateTime.Now.ToString("HH:mm");

    private Image _iconeSom, _iconeAvisos;
    private TMP_Text _bits;

    /// <summary>Texto ocupando uma linha da bandeja (de <paramref name="y"/>, com <paramref name="altura"/>), à direita do ícone.</summary>
    private static void Linha(RectTransform rt, float y, float altura, float esquerda)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(esquerda, -y - altura);
        rt.offsetMax = new Vector2(-6f, -y);
    }

    /// <summary>Liga/desliga o som pela bandeja (o mesmo de Settings).</summary>
    private void AlternarSom()
    {
        var p = PerfilJogador.Atual;
        p.somLigado = !p.somLigado;
        p.Salvar();
        TelaSettings.AplicarSom();
        AtualizarBandeja();
    }

    /// <summary>Liga/desliga as notificações pela bandeja (o mesmo de Settings).</summary>
    private void AlternarNotificacoes()
    {
        TelaSettings.TrocarNotificacoes();
        AtualizarBandeja();
        AvisoNaTela.Mostrar(PerfilJogador.Atual.notificacoes ? "Notifications on" : "Notifications off");
    }

    /// <summary>Ícones (som e notificações), BIT e relógio da bandeja.</summary>
    private void AtualizarBandeja()
    {
        var p = PerfilJogador.Atual;
        if (_iconeSom != null) _iconeSom.sprite = Win95UI.Icone(p.somLigado ? "som" : "som_mudo");
        if (_iconeAvisos != null) _iconeAvisos.color = p.notificacoes ? Color.white : new Color(1f, 1f, 1f, 0.3f); // apagado = desligado
        if (_bits != null) _bits.text = $"{p.bits} BIT";
        if (_relogio != null) _relogio.text = HoraAgora();
    }

    private float _larguraAbas;
    private string _raidAbas;
    private RectTransform _botaoMenu;
    private const float LarguraMenu = 190f, FolgaAbas = 16f, LarguraRelogio = 250f;

    /// <summary>
    /// Abas da barra de tarefas: a janela do jogo, os atalhos fixos (no mapa: Bag e Storage, sempre à mão, como
    /// programas abertos) e a tela aberta, se for outra. A aba da tela que está na frente fica afundada.
    /// </summary>
    private void AtualizarAbas(bool forcar = false)
    {
        var aberta = TelaFigma.Aberta;
        var largura = _abas.rect.width;
        var raid = NoMapa ? Raids.DaAba : null;
        if (!forcar && ReferenceEquals(aberta, _telaAbas) && Mathf.Abs(largura - _larguraAbas) < 1f && raid?.Id == _raidAbas) return; // ReferenceEquals: uma tela destruída ainda conta como diferente de null
        _telaAbas = aberta;
        _larguraAbas = largura;
        _raidAbas = raid?.Id;
        foreach (Transform f in _abas) Destroy(f.gameObject);
        var abas = new List<(string nome, string icone, bool ativa, Action acao)>();
        var fixa = false;
        if (NoCuidado)
        {
            // Care: o mapa (volta para ele), o próprio Care e os atalhos Items, Shop e Storage.
            abas.Add(("Digital World Gateway", "c95_mapa", false, VoltarAoMapa));
            abas.Add(("Digimon Care", "c95_cuidado", aberta == null && !_desktop, FecharTela)); // com o Menu aberto, volta para o Care
            var bag = aberta is TelaBag;
            var loja = aberta is TelaLoja;
            var storage = aberta is TelaStorage;
            abas.Add(("Items", "c95_itens", bag, Abrir<TelaBag>()));
            abas.Add(("Shop", "c95_loja", loja, Abrir<TelaLoja>()));
            abas.Add(("Storage", "pasta", storage, Abrir<TelaStorage>()));
            fixa = bag || loja || storage;
        }
        else abas.Add(("Digital World Gateway", "c95_mapa", aberta == null && !_desktop, FecharTela)); // com o Menu aberto, a aba do mapa volta para o mapa
        if (NoMapa)
        {
            var bag = aberta is TelaBag;
            var storage = aberta is TelaStorage;
            abas.Add(("Items", "c95_itens", bag, Abrir<TelaBag>()));
            abas.Add(("Storage", "pasta", storage, Abrir<TelaStorage>()));
            fixa = bag || storage;
            // A raid em que entrou (ou de onde foi à Bag/loja) fica como aba: dá para ir e voltar.
            if (raid != null)
            {
                var naRaid = aberta is TelaRaid tr && tr.Raid?.Id == raid.Id;
                abas.Add(("Raid", "aviso", naRaid, () => { if (!Dialogo.Aberto) TelaRaid.Abrir(raid, Raids.PontoVisitado); }));
                fixa |= naRaid;
            }
        }
        if (aberta != null && !fixa) abas.Add((NomeDaTela(aberta), IconeDaTela(aberta), true, null));

        // Abas quadradas, só com o ícone (encolhem se não couberem).
        const float folga = FolgaAbas;
        var w = AlturaTarefas - 14f;
        if (largura > 10f) w = Mathf.Min(w, (largura - folga * (abas.Count - 1)) / abas.Count);
        var lado = w * 0.72f;
        for (var i = 0; i < abas.Count; i++)
        {
            var (nome, icone, ativa, acao) = abas[i];
            var rt = FigmaUI.Local(_abas, "Aba_" + nome, i * (w + folga), (AlturaTarefas - 14f - w) / 2f, w, w);
            var b = FigmaUI.BotaoWin95(rt, "", 1f, () =>
            {
                FecharAreaDeTrabalho(); // o Start aberto fecha, como nos ícones da área de trabalho
                acao?.Invoke();
            });
            if (ativa) rt.GetComponent<Image>().sprite = Win95UI.Pressionado;
            var afunda = ativa ? 3f : 0f; // afundada: o ícone desce um pouco, como no botão apertado
            var ic = FigmaUI.Local(rt, "Icone", (w - lado) / 2f + afunda, (w - lado) / 2f + afunda, lado, lado);
            FigmaUI.Imagem(ic, Win95UI.Icone(icone ?? "janela")).preserveAspect = true;
            b.interactable = !ativa;
        }
    }

    // ------------------------------------------------------------ Layout

    private void LateUpdate()
    {
        var tela = new Vector2Int(Screen.width, Screen.height);
        if (tela != _tela || Screen.safeArea != _seguro) Layout();
        // Os créditos do mapa ficam na barra de status (religa se outra janela de cena anterior desligou).
        if (Niantic.Lightship.Maps.LightshipMapManager.MostrarCreditos == null)
            Niantic.Lightship.Maps.LightshipMapManager.MostrarCreditos = MostrarCreditos;

        var titulo = TelaFigma.Aberta != null ? NomeDaTela(TelaFigma.Aberta) : NoCuidado ? "Digimon Care" : "Digital World Gateway";
        if (titulo != _tituloMostrado)
        {
            _tituloMostrado = titulo;
            _textoTitulo.text = titulo;
        }
        AtualizarAbas();
        ModoDesktop(AreaDeTrabalhoAberta);
        // Menu afundado enquanto a área de trabalho (ou o menu) está aberta, como uma aba ativa.
        if (_botaoMenu != null)
        {
            var img = _botaoMenu.GetComponent<Image>();
            var sprite = AreaDeTrabalhoAberta ? Win95UI.Pressionado : Win95UI.Elevado;
            if (img != null && img.sprite != sprite) img.sprite = sprite;
        }
        if (Time.unscaledTime >= _proximoStatus)
        {
            _proximoStatus = Time.unscaledTime + 1f;
            _textoStatus.text = $"{ContarObjetos()} object(s)";
            AtualizarBandeja(); // hora, BIT e o que mudou em Settings
        }
    }

    private bool _desktop;

    /// <summary>
    /// Com o Menu (área de trabalho) aberto, a janela some: sem barra de título, sem File/Edit, sem bordas e sem
    /// barra de status. Fica só a barra de tarefas, como um desktop do Windows.
    /// </summary>
    private void ModoDesktop(bool desktop)
    {
        if (desktop == _desktop) return;
        _desktop = desktop;
        foreach (var rt in new[] { _fundoTopo, _ladoEsq, _ladoDir, _moldura, _titulo, _menu, _status })
            if (rt != null) rt.gameObject.SetActive(!desktop);
        _tela = default; // refaz o layout (o fundo de baixo fica só atrás da barra de tarefas)
        AtualizarAbas(true); // a aba do mapa fica clicável com o Menu aberto
    }

    private void Layout()
    {
        var sf = _canvas.scaleFactor;
        if (sf <= 0f || _raiz.rect.height < 1f) return;
        _tela = new Vector2Int(Screen.width, Screen.height);
        _seguro = Screen.safeArea;
        var notch = (Screen.height - Screen.safeArea.yMax) / sf;
        var gestos = Screen.safeArea.yMin / sf;

        Colocar(_notch, 0f, 0f, notch, true);
        Colocar(_fundoTopo, 0f, notch, Borda + AlturaTitulo + AlturaMenu + 2f * Win95UI.Pixel + 2f, true);
        Colocar(_fundoBaixo, 0f, 0f, gestos + AlturaTarefas + (_desktop ? 0f : Borda + AlturaStatus + Win95UI.Pixel + 2f), false);
        var topoTitulo = notch + Borda;
        Colocar(_titulo, Borda + MargemLado, topoTitulo, AlturaTitulo, true);
        Colocar(_menu, Borda + MargemLado, topoTitulo + AlturaTitulo + Win95UI.Pixel, AlturaMenu, true);
        Colocar(_tarefas, 0f, 0f, AlturaTarefas + gestos, false); // desce até a borda (atrás da barra de gestos)
        Colocar(_status, Borda + MargemLado, gestos + AlturaTarefas + Borda, AlturaStatus, false);

        // Faixas cinza nas laterais, entre o notch e a barra de tarefas.
        foreach (var (lado, esq) in new[] { (_ladoEsq, true), (_ladoDir, false) })
        {
            lado.anchorMin = new Vector2(esq ? 0f : 1f, 0f);
            lado.anchorMax = new Vector2(esq ? 0f : 1f, 1f);
            lado.pivot = new Vector2(esq ? 0f : 1f, 0.5f);
            lado.offsetMin = new Vector2(esq ? 0f : -MargemLado, gestos + AlturaTarefas);
            lado.offsetMax = new Vector2(esq ? MargemLado : 0f, -notch);
        }

        // Moldura: do notch até a barra de tarefas, um pouco para dentro das laterais.
        _moldura.anchorMin = Vector2.zero;
        _moldura.anchorMax = Vector2.one;
        _moldura.offsetMin = new Vector2(MargemLado, gestos + AlturaTarefas);
        _moldura.offsetMax = new Vector2(-MargemLado, -notch);

        var topo = Borda + AlturaTitulo + Win95UI.Pixel + AlturaMenu + Win95UI.Pixel;
        var baixo = AlturaTarefas + Borda + AlturaStatus + Win95UI.Pixel;
        DefinirMargens(topo * sf, baixo * sf);
    }

    /// <summary>Faixa de largura inteira (menos <paramref name="lados"/>), a <paramref name="distancia"/> do topo ou da base.</summary>
    private static void Colocar(RectTransform rt, float lados, float distancia, float altura, bool topo)
    {
        rt.anchorMin = new Vector2(0f, topo ? 1f : 0f);
        rt.anchorMax = new Vector2(1f, topo ? 1f : 0f);
        rt.pivot = new Vector2(0.5f, topo ? 1f : 0f);
        rt.sizeDelta = new Vector2(-2f * lados, altura);
        rt.anchoredPosition = new Vector2(0f, topo ? -distancia : distancia);
    }

    private static int ContarObjetos()
    {
        var n = FindObjectsByType<PontoDados>(FindObjectsSortMode.None).Length;
        n += FindObjectsByType<WildDigimon>(FindObjectsSortMode.None).Length;
        return n;
    }

    // ------------------------------------------------------------ Menus

    // ------------------------------------------------------------ Área de trabalho (Start)

    private GameObject _areaDeTrabalho;

    /// <summary>A área de trabalho (Start, no mapa) está aberta.</summary>
    public static bool AreaDeTrabalhoAberta => _atual != null && _atual._areaDeTrabalho != null;

    /// <summary>Ícones da área de trabalho: nome, ícone (Resources/UI/Win95) e o que abre.</summary>
    private List<(string nome, string icone, Action abrir)> IconesDaArea() => new List<(string, string, Action)>
    {
        ("My Profile", "c95_perfil", Abrir<TelaPerfil>()),
        ("Digivice", "digivice", Abrir<TelaParceiro>()),
        CareOuMapa(),
        ("Missions", "c95_missoes", Missoes),
        ("Items", "c95_itens", Abrir<TelaBag>()),
        ("Shop", "c95_loja", Abrir<TelaLoja>()),
        ("Storage", "pasta", Abrir<TelaStorage>()),
        ("Eggs", "ovo", Abrir<TelaOvos>()),
        ("Scan Data", "c95_scan", Abrir<TelaScanLista>()),
        (Amigos.PedidosPendentes > 0 ? $"Friends ({Amigos.PedidosPendentes})" : "Friends", "c95_amigos", Abrir<TelaAmigos>()), // (N) = pedidos esperando
        ("Coliseum", "coliseum", Abrir<TelaPvp>()),
        ("NFC Duel", "c95_amigos", () => { if (!Dialogo.Aberto) TelaDuelo.Nfc(); }),
        ("Achievements", "c95_conquistas", Abrir<TelaConquistas>()),
        ("Control Panel", "c95_painel", Abrir<TelaSettings>()),
        ("About", "c95_sobre", () => Mensagem("About Digimon World Gateway", "Digimon World Gateway 95\nA Digital World on your map.", "computador")),
    };

    /// <summary>Abre ou fecha a área de trabalho (verde-azulada, com os ícones e os nomes em branco embaixo).</summary>
    private void AlternarAreaDeTrabalho()
    {
        if (_areaDeTrabalho != null)
        {
            FecharAreaDeTrabalho();
            return;
        }
        FecharMenu();
        if (TelaFigma.Aberta != null) TelaFigma.Aberta.Fechar();
        _areaDeTrabalho = new GameObject("AreaDeTrabalho");
        var area = FigmaUI.Tela(_areaDeTrabalho.transform, "Canvas", 195);
        var fundo = FigmaUI.Ret(area, "Fundo", 0, 0, 1, 1);
        FigmaUI.TelaCheia(fundo);
        FigmaUI.Imagem(fundo, null, Win95UI.Desktop).raycastTarget = true; // bloqueia o mapa

        const float colunas = 4, largura = 240f, altura = 250f, topo = 70f;
        var esquerda = (FigmaUI.Largura - colunas * largura) / 2f;
        var lado = 32f * Win95UI.Pixel * 1.15f;
        var icones = IconesDaArea();
        // A Lixeira fica sozinha no canto de baixo à direita (cheia quando tem Digimon soltos).
        var lixeiraCheia = PerfilJogador.Atual != null && PerfilJogador.Atual.lixeira.Count > 0;
        icones.Add(("Recycle Bin", lixeiraCheia ? "lixeiracheia" : "lixeira", Abrir<TelaLixeira>()));
        for (var i = 0; i < icones.Count; i++)
        {
            var (nome, icone, abrir) = icones[i];
            var x = esquerda + (i % (int)colunas) * largura;
            var y = topo + (i / (int)colunas) * altura;
            if (i == icones.Count - 1) { x = esquerda + (colunas - 1) * largura; y = FigmaUI.Altura - altura - 20f; }
            var celula = FigmaUI.Ret(area, "Icone_" + nome, x, y, largura, altura);
            var img = FigmaUI.Local(celula, "Imagem", (largura - lado) / 2f, 20f, lado, lado);
            FigmaUI.Imagem(img, Win95UI.Icone(icone)).preserveAspect = true;
            var rotulo = FigmaUI.Texto(celula, nome, 30f, FigmaUI.Peso.Normal, TextAlignmentOptions.Top, false);
            rotulo.color = Color.white;
            rotulo.textWrappingMode = TextWrappingModes.Normal;
            var rr = rotulo.rectTransform;
            rr.anchorMin = rr.anchorMax = new Vector2(0f, 1f);
            rr.pivot = new Vector2(0f, 1f);
            rr.anchoredPosition = new Vector2(10f, -(32f + lado));
            rr.sizeDelta = new Vector2(largura - 20f, 90f);
            var acao = abrir;
            var b = FigmaUI.BotaoEm(celula, () =>
            {
                FecharAreaDeTrabalho();
                acao?.Invoke();
            });
            // Ao apertar, o ícone escurece um pouco (área do toque transparente).
            b.transition = Selectable.Transition.None;
            celula.GetComponent<Image>().color = new Color(0, 0, 0, 0);
        }
    }

    private void FecharAreaDeTrabalho()
    {
        if (_areaDeTrabalho != null) Destroy(_areaDeTrabalho);
        _areaDeTrabalho = null;
    }

    private void FecharTela()
    {
        FecharAreaDeTrabalho();
        if (TelaFigma.Aberta != null) TelaFigma.Aberta.Fechar();
    }

    private static readonly Dictionary<Type, string> Nomes = new Dictionary<Type, string>
    {
        { typeof(TelaBag), "Items" }, { typeof(TelaStorage), "Storage" }, { typeof(TelaPerfil), "Profile" }, { typeof(TelaParceiro), "Digivice" }, { typeof(TelaDigimon), "Digimon" }, { typeof(TelaMissoes), "Missions" }, { typeof(TelaLoja), "Shop" },
        { typeof(TelaSettings), "Settings" }, { typeof(TelaDigidex), "Digidex" }, { typeof(TelaConquistas), "Achievements" },
        { typeof(TelaAmigos), "Friends" }, { typeof(TelaPvp), "Coliseum" }, { typeof(TelaOvos), "Eggs" }, { typeof(TelaDNA), "DNA Digivolution" }, { typeof(TelaLixeira), "Recycle Bin" },
        { typeof(TelaRaid), "Raid" }, { typeof(TelaDigivolucao), "Digivolution" }, { typeof(TelaLevelUp), "Level Up" },
        { typeof(TelaRecompensa), "Reward" }, { typeof(TelaRecompensaDiaria), "Daily Reward" }, { typeof(TelaConviteRaid), "Raid Invite" },
        { typeof(TelaChocarOvo), "Hatching" }, { typeof(TelaDigidexEntrada), "Digidex" }, { typeof(TelaScanLista), "Scan" }, { typeof(TelaScan), "Scan" }, { typeof(TelaDadosCriptografados), "Encrypted Data" },
    };

    private static readonly Dictionary<Type, string> Icones = new Dictionary<Type, string>
    {
        { typeof(TelaBag), "c95_itens" }, { typeof(TelaStorage), "pasta" }, { typeof(TelaPerfil), "c95_perfil" }, { typeof(TelaParceiro), "digivice" }, { typeof(TelaDigimon), "pasta" }, { typeof(TelaMissoes), "c95_missoes" }, { typeof(TelaLoja), "c95_loja" },
        { typeof(TelaSettings), "c95_painel" }, { typeof(TelaDigidex), "digivice" }, { typeof(TelaConquistas), "c95_conquistas" },
        { typeof(TelaAmigos), "c95_amigos" }, { typeof(TelaPvp), "coliseum" }, { typeof(TelaOvos), "ovo" }, { typeof(TelaDNA), "digivice" }, { typeof(TelaLixeira), "lixeira" },
        { typeof(TelaRaid), "aviso" }, { typeof(TelaDigivolucao), "digivice" }, { typeof(TelaLevelUp), "trofeu" },
        { typeof(TelaRecompensa), "trofeu" }, { typeof(TelaRecompensaDiaria), "trofeu" }, { typeof(TelaConviteRaid), "aviso" },
        { typeof(TelaChocarOvo), "ovo" }, { typeof(TelaDigidexEntrada), "digivice" }, { typeof(TelaScanLista), "c95_scan" }, { typeof(TelaScan), "c95_scan" }, { typeof(TelaDadosCriptografados), "cd" },
    };

    /// <summary>Ícone da aba de uma tela aberta (o mesmo da área de trabalho quando existe).</summary>
    private static string IconeDaTela(TelaFigma t) => Icones.TryGetValue(t.GetType(), out var i) ? i : "janela";

    private static string NomeDaTela(TelaFigma t)
    {
        if (!string.IsNullOrEmpty(t.Titulo)) return t.Titulo;
        if (Nomes.TryGetValue(t.GetType(), out var n)) return n;
        var nome = t.GetType().Name;
        return nome.StartsWith("Tela") ? nome.Substring(4) : nome;
    }

    private static bool NoMapa => SceneManager.GetActiveScene().name == Cenas.Mapa;
    private static bool NoCuidado => SceneManager.GetActiveScene().name == Cenas.Cuidado;
    /// <summary>Cenas com todos os menus do jogo (área de trabalho, File/Edit/View e as abas): o mapa e o Care.</summary>
    private static bool ComMenus => NoMapa || NoCuidado;

    /// <summary>Do Care (ou outra cena) de volta para o mapa.</summary>
    public static void VoltarAoMapa()
    {
        if (Dialogo.Aberto || TelaCarregamento.Carregando || NoMapa) return;
        if (TelaFigma.Aberta != null) TelaFigma.Aberta.Fechar();
        PerfilJogador.Atual?.Salvar();
        TelaCarregamento.Ir(Cenas.Mapa);
    }

    /// <summary>Atalho da área de trabalho e dos menus: no mapa vai para o Care; no Care volta para o mapa.</summary>
    private static (string nome, string icone, Action acao) CareOuMapa() =>
        NoCuidado ? ("World Map", "c95_mapa", VoltarAoMapa) : ("Digimon Care", "c95_cuidado", AbrirCuidado);

    private static Action Abrir<T>() where T : TelaFigma => () =>
    {
        if (Dialogo.Aberto) return;
        TelaFigma.Abrir<T>();
    };

    /// <summary>Abre a área de cuidado do parceiro (no tema antigo era o toque no retrato da barra do parceiro).</summary>
    public static void AbrirCuidado()
    {
        if (Dialogo.Aberto || TelaCarregamento.Carregando) return;
        if (TelaFigma.Aberta != null) TelaFigma.Aberta.Fechar();
        TelaCarregamento.Ir(Cenas.Cuidado);
    }

    private static void Missoes()
    {
        if (Dialogo.Aberto) return;
        TelaFigma.Abrir<TelaMissoes>();
    }

    private List<(string, Action)> OpcoesIniciar()
    {
        if (!ComMenus) return OpcoesAjuda();
        return new List<(string, Action)>
        {
            ("Digivice", Abrir<TelaParceiro>()), ("Profile", Abrir<TelaPerfil>()), (NoCuidado ? "Map" : "Care", CareOuMapa().acao), ("Missions", Missoes),
            ("Items", Abrir<TelaBag>()), ("Shop", Abrir<TelaLoja>()), ("Storage", Abrir<TelaStorage>()), ("Eggs", Abrir<TelaOvos>()),
            ("Friends", Abrir<TelaAmigos>()), ("NFC Duel", () => { if (!Dialogo.Aberto) TelaDuelo.Nfc(); }), ("Coliseum", Abrir<TelaPvp>()), ("Achievements", Abrir<TelaConquistas>()),
            (null, null), ("Settings", Abrir<TelaSettings>()),
        };
    }

    private List<(string, Action)> OpcoesArquivo() => ComMenus
        ? new List<(string, Action)> { ("Items", Abrir<TelaBag>()), ("Shop", Abrir<TelaLoja>()), ("Storage", Abrir<TelaStorage>()), ("Eggs", Abrir<TelaOvos>()), (null, null), ("Settings", Abrir<TelaSettings>()) }
        : OpcoesAjuda();

    private List<(string, Action)> OpcoesEditar() => ComMenus
        ? new List<(string, Action)> { ("Digivice", Abrir<TelaParceiro>()), ("Profile", Abrir<TelaPerfil>()), (NoCuidado ? "Map" : "Care", CareOuMapa().acao), ("Friends", Abrir<TelaAmigos>()) }
        : OpcoesAjuda();

    private List<(string, Action)> OpcoesVer() => ComMenus
        ? new List<(string, Action)> { ("Missions", Missoes), ("Achievements", Abrir<TelaConquistas>()), ("Coliseum", Abrir<TelaPvp>()) }
        : OpcoesAjuda();

    private List<(string, Action)> OpcoesAjuda() => new List<(string, Action)>
    {
        ("About Digimon World Gateway", () => Mensagem("About Digimon World Gateway", "Digimon World Gateway 95\nA Digital World on your map.", "computador")),
    };

    /// <summary>
    /// Menu suspenso do Windows 95: painel em relevo com as opções (null = separador). <paramref name="iniciar"/>:
    /// abre para cima a partir da barra de tarefas, com a faixa azul lateral do menu Iniciar.
    /// </summary>
    private void AbrirMenu(List<(string rotulo, Action acao)> opcoes, Vector2 pos, bool iniciar, RectTransform origem)
    {
        FecharMenu();
        var veu = FigmaUI.Local(_raiz, "MenuVeu", 0, 0, 1, 1);
        FigmaUI.Esticar(veu);
        _menuAberto = veu.gameObject;
        FigmaUI.BotaoEm(veu, FecharMenu); // toque fora fecha

        const float alturaItem = 64f, separador = 14f;
        var faixa = iniciar ? 52f : 0f;
        var w = iniciar ? 520f : 440f;
        var h = 2f * Borda;
        foreach (var (r, _) in opcoes) h += r == null ? separador : alturaItem;
        var painel = FigmaUI.Local(veu, "Menu", 0, 0, w, h);
        FigmaUI.Imagem(painel, Win95UI.Elevado).raycastTarget = true;

        // Posição: abaixo do item do menu ou acima do botão Start.
        var cantos = new Vector3[4];
        origem.GetWorldCorners(cantos);
        var canto = iniciar ? cantos[1] : cantos[0]; // Start: canto de cima à esquerda; menu: canto de baixo à esquerda
        RectTransformUtility.ScreenPointToLocalPointInRectangle(veu, canto, null, out var local);
        painel.anchorMin = painel.anchorMax = veu.pivot; // a posição calculada é relativa ao pivô do véu
        painel.pivot = new Vector2(0f, iniciar ? 0f : 1f);
        painel.anchoredPosition = local;

        if (iniciar)
        {
            var lado = FigmaUI.Local(painel, "Faixa", Borda, Borda, faixa, h - 2f * Borda);
            FigmaUI.Imagem(lado, Win95UI.Liso, Win95UI.CinzaEscuro);
            var t = FigmaUI.Texto(lado, "<b>Digimon</b>95", 34f, FigmaUI.Peso.Negrito, TextAlignmentOptions.MidlineLeft, false);
            t.color = Win95UI.Cinza;
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            t.rectTransform.pivot = new Vector2(0f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(h, faixa);
            t.rectTransform.localEulerAngles = new Vector3(0, 0, 90f);
            t.rectTransform.anchoredPosition = new Vector2(0f, 12f);
        }

        var y = Borda;
        foreach (var (rotulo, acao) in opcoes)
        {
            if (rotulo == null)
            {
                var sep = FigmaUI.Local(painel, "Separador", Borda + faixa + 4f, y + separador / 2f - Win95UI.Pixel, w - 2f * Borda - faixa - 8f, 2f * Win95UI.Pixel);
                FigmaUI.Imagem(sep, Win95UI.Linha);
                y += separador;
                continue;
            }
            var item = FigmaUI.Local(painel, "Opcao", Borda + faixa, y, w - 2f * Borda - faixa, alturaItem);
            var fundo = FigmaUI.Imagem(item, Win95UI.Liso, new Color(0, 0, 0, 0));
            var texto = FigmaUI.Texto(item, rotulo, 28f, FigmaUI.Peso.Normal, TextAlignmentOptions.MidlineLeft, false);
            FigmaUI.Esticar(texto.rectTransform);
            texto.rectTransform.offsetMin = new Vector2(iniciar ? 24f : 40f, 0f);
            var b = FigmaUI.BotaoEm(item, () => { FecharMenu(); acao?.Invoke(); });
            // Item destacado (azul com texto branco) enquanto o dedo está em cima, como no Windows 95.
            b.transition = Selectable.Transition.ColorTint;
            var cores = b.colors;
            cores.normalColor = new Color(0, 0, 0, 0);
            cores.highlightedColor = Win95UI.Azul;
            cores.pressedColor = Win95UI.Azul;
            cores.selectedColor = new Color(0, 0, 0, 0);
            cores.colorMultiplier = 1f;
            b.colors = cores;
            fundo.color = Color.white;
            y += alturaItem;
        }
    }

    private void FecharMenu()
    {
        if (_menuAberto != null) Destroy(_menuAberto);
        _menuAberto = null;
    }

    /// <summary>
    /// Caixa de mensagem do Windows 95 (barra de título, ícone, texto e OK), no meio da janela e por cima das telas.
    /// <paramref name="icone"/>: nome em Resources/UI/Win95 ("aviso", "erro", "computador"...) ou null.
    /// </summary>
    public static GameObject Mensagem(string titulo, string texto, string icone = null, Action aoFechar = null, string botao = "OK") =>
        Pergunta(titulo, texto, icone, aoFechar, (botao, null));

    /// <summary>
    /// Caixa de mensagem com vários botões lado a lado (ex.: "Accept" / "Later"). Qualquer botão fecha a janela e
    /// depois roda a ação dele; o "x" só fecha. <paramref name="aoFechar"/> roda sempre que ela fecha.
    /// </summary>
    public static GameObject Pergunta(string titulo, string texto, string icone, Action aoFechar, params (string rotulo, Action acao)[] botoes)
    {
        var go = new GameObject("Mensagem_" + titulo);
        Sons.MensagemWin95(icone, botoes != null && botoes.Length > 1); // "ding", "chord" ou exclamação
        var area = FigmaUI.Tela(go.transform, "Canvas", 850);
        var veu = FigmaUI.Ret(area, "Veu", 0, 0, 1, 1);
        FigmaUI.TelaCheia(veu);
        FigmaUI.Imagem(veu, Win95UI.Liso, new Color(0, 0, 0, 0.001f)).raycastTarget = true; // bloqueia o resto

        // Altura pelo texto: a janela fica só do tamanho que precisa (texto curto = janela baixa).
        const float w = 900f;
        var temIcone = Win95UI.Icone(icone) != null;
        var esquerdaTexto = temIcone ? 40f + 32f * Win95UI.Pixel + 36f : 40f;
        var medida = FigmaUI.Texto(area, texto, 36f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft, false);
        medida.textWrappingMode = TextWrappingModes.Normal;
        var alturaTexto = medida.GetPreferredValues(texto, w - esquerdaTexto - 52f, 0f).y;
        DestroyImmediate(medida.gameObject);
        var minimoIcone = temIcone ? 32f * Win95UI.Pixel - 6f : 0f; // o ícone não pode passar dos botões
        var h = Mathf.Clamp(Mathf.Max(alturaTexto, minimoIcone) + 270f, 330f, 760f);
        var janela = FigmaUI.Ret(area, "Janela", (FigmaUI.Largura - w) / 2f, (FigmaUI.Altura - h) / 2f, w, h);
        void Fechar()
        {
            Destroy(go);
            aoFechar?.Invoke();
        }
        var conteudo = FigmaUI.Janela(janela, titulo, Fechar);
        if (temIcone)
        {
            var ic = FigmaUI.Local(conteudo, "Icone", 40f, 50f, 32f * Win95UI.Pixel, 32f * Win95UI.Pixel);
            FigmaUI.Imagem(ic, Win95UI.Icone(icone)).preserveAspect = true;
        }
        var t = FigmaUI.Texto(conteudo, texto, 36f, FigmaUI.Peso.Normal, temIcone ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.Top, false);
        FigmaUI.Esticar(t.rectTransform);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.rectTransform.offsetMin = new Vector2(esquerdaTexto, 150f);
        t.rectTransform.offsetMax = new Vector2(-40f, -56f);
        t.enableAutoSizing = true;
        t.fontSizeMin = 20f;
        t.fontSizeMax = 36f;
        const float bw = 260f, folga = 30f;
        var total = botoes.Length * bw + (botoes.Length - 1) * folga;
        for (var i = 0; i < botoes.Length; i++)
        {
            var (rotulo, acao) = botoes[i];
            var b = FigmaUI.Local(conteudo, "Botao_" + rotulo, 0, 0, bw, 96f);
            b.anchorMin = b.anchorMax = new Vector2(0.5f, 0f);
            b.pivot = new Vector2(0f, 0f);
            b.anchoredPosition = new Vector2(-total / 2f + i * (bw + folga), 36f);
            FigmaUI.BotaoWin95(b, rotulo, 36f, () =>
            {
                Fechar();
                acao?.Invoke();
            });
        }
        return go;
    }
}
