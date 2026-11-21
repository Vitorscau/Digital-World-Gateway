using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tema Windows 95: janelinha quadrada no canto de baixo à esquerda do mapa com o parceiro em 3D (animado, com o fundo
/// digital). "_" minimiza (fica só a barra de título), "□" volta, "x" fecha até a próxima vez que o mapa abrir.
/// Tocar no Digimon abre a área de cuidado (como o retrato da barra do parceiro no tema antigo). Some enquanto uma tela, o diálogo ou a área de trabalho estão abertos.
/// </summary>
public class JanelaParceiroMapa : MonoBehaviour
{
    private const float Lado = 400f, AlturaTitulo = 44f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
        AoCarregar(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void AoCarregar(Scene cena, LoadSceneMode modo)
    {
        if (modo != LoadSceneMode.Single || cena.name != Cenas.Mapa || !TemaUI.Win95) return;
        if (FindAnyObjectByType<JanelaParceiroMapa>() != null) return;
        var go = new GameObject("JanelaParceiroMapa");
        SceneManager.MoveGameObjectToScene(go, cena);
        go.AddComponent<JanelaParceiroMapa>();
    }

    private Canvas _canvas;
    private RectTransform _janela, _tela;
    private RawImage _foto;
    private RetratoVivo _vivo;
    private string _parceiroId;
    private bool _minimizada, _fechada;
    private float _proximaChecagem, _proximoPedido = 20f, _proximoTempo;
    private readonly System.Collections.Generic.Dictionary<string, float> _ultimoPedido = new System.Collections.Generic.Dictionary<string, float>();
    private const float IntervaloPedido = 180f; // o mesmo pedido volta no máximo a cada 3 minutos

    private void Awake()
    {
        _canvas = FigmaUI.Canvas(transform, "Canvas", 899); // logo abaixo da moldura da janela principal (900)
        var raiz = (RectTransform)_canvas.transform;

        _janela = FigmaUI.Local(raiz, "JanelaParceiro", 0, 0, Lado, Lado + AlturaTitulo);
        _janela.anchorMin = _janela.anchorMax = _janela.pivot = Vector2.zero;
        FigmaUI.Imagem(_janela, Win95UI.Elevado);
        var borda = 3f * Win95UI.Pixel;
        var barra = FigmaUI.BarraTitulo(_janela, "Partner", null, AlturaTitulo - borda);
        barra.anchorMin = new Vector2(0f, 1f);
        barra.anchorMax = new Vector2(1f, 1f);
        barra.pivot = new Vector2(0.5f, 1f);
        barra.offsetMin = new Vector2(borda, -AlturaTitulo);
        barra.offsetMax = new Vector2(-borda, -borda);
        var titulo = barra.Find("TextoTitulo") as RectTransform;
        if (titulo != null) titulo.offsetMax = new Vector2(-(AlturaTitulo * 2.6f), 0f);

        // Botões: minimizar, voltar e fechar.
        var lado = AlturaTitulo - borda - 2f * Win95UI.Pixel - 4f;
        var rotulos = new[] { "_", "□", "x" };
        System.Action[] acoes = { () => Minimizar(true), () => Minimizar(false), () => { _fechada = true; _janela.gameObject.SetActive(false); } };
        for (var i = 0; i < 3; i++)
        {
            var b = FigmaUI.Local(barra, "Botao" + i, 0, 0, lado * 1.15f, lado);
            b.anchorMin = b.anchorMax = new Vector2(1f, 0.5f);
            b.pivot = new Vector2(1f, 0.5f);
            b.anchoredPosition = new Vector2(i == 2 ? -Win95UI.Pixel : -Win95UI.Pixel - (2 - i) * lado * 1.15f - 2f * Win95UI.Pixel, 0f);
            var acao = acoes[i];
            FigmaUI.BotaoWin95(b, rotulos[i], lado * 0.8f, () => acao());
        }

        // Tela: fundo digital e o parceiro 3D por cima; tocar abre o cuidado.
        _tela = FigmaUI.Local(_janela, "Tela", 0, 0, 1, 1);
        FigmaUI.Esticar(_tela);
        _tela.offsetMin = new Vector2(borda + 2f, borda + 2f);
        _tela.offsetMax = new Vector2(-(borda + 2f), -(AlturaTitulo + 2f));
        _tela.gameObject.AddComponent<RectMask2D>();
        ChocagemWin95.FundoDigital(_tela, false);
        var f = FigmaUI.Local(_tela, "Foto", 0, 0, 1, 1);
        FigmaUI.Esticar(f);
        _foto = f.gameObject.AddComponent<RawImage>();
        _foto.raycastTarget = false;
        // Toque numa camada transparente por cima (o RawImage não pode dividir o objeto com uma Image).
        var toque = FigmaUI.Local(_tela, "Toque", 0, 0, 1, 1);
        FigmaUI.Esticar(toque);
        FigmaUI.BotaoEm(toque, Win95Shell.AbrirCuidado).transition = Selectable.Transition.None;
    }

    private void Minimizar(bool sim)
    {
        _minimizada = sim;
        _tela.gameObject.SetActive(!sim);
        _janela.sizeDelta = new Vector2(Lado, sim ? AlturaTitulo + 3f * Win95UI.Pixel : Lado + AlturaTitulo);
    }

    private void Update()
    {
        // Encima da barra de status da janela principal, encostada na borda esquerda.
        var sf = _canvas.scaleFactor > 0f ? _canvas.scaleFactor : 1f;
        _janela.anchoredPosition = new Vector2(30f, Win95Shell.BaixoPx / sf + 14f);

        var escondida = _fechada || TelaFigma.Aberta != null || Dialogo.Aberto || TelaCarregamento.Carregando || Win95Shell.AreaDeTrabalhoAberta;
        if (_janela.gameObject.activeSelf == escondida) _janela.gameObject.SetActive(!escondida);
        if (escondida) return;

        Pedidos();

        // Troca o modelo quando o parceiro muda (digivolveu ou trocou no Storage).
        if (Time.unscaledTime < _proximaChecagem) return;
        _proximaChecagem = Time.unscaledTime + 1f;
        var p = PerfilJogador.Atual;
        var parceiro = p != null ? p.Parceiro : null;
        var id = parceiro != null ? parceiro.id + "/" + parceiro.especie : "";
        if (id == _parceiroId) return;
        _parceiroId = id;
        if (_vivo != null) Destroy(_vivo.gameObject);
        var ficha = parceiro != null ? parceiro.Ficha : null;
        _vivo = RetratoVivo.Criar(ficha, 512, true);
        _foto.texture = _vivo != null ? _vivo.Textura : null;
        _foto.color = _vivo != null ? Color.white : Color.clear;
        foreach (var tt in _janela.GetComponentsInChildren<TMPro.TMP_Text>(true))
            if (tt.name == "TextoTitulo") tt.text = ficha != null ? ficha.Name.Trim() : "Partner";
    }

    /// <summary>
    /// O parceiro "manda" uma janelinha pedindo o que precisa (fome, sujeira, ferido, triste), com o botão para ir ao
    /// cuidado. No lugar do balão de necessidade da barra do parceiro (que não aparece no Windows 95).
    /// </summary>
    private void Pedidos()
    {
        var agora = Time.unscaledTime;
        if (agora < _proximoPedido || PopupDigimon.AlgumPedidoAberto) return;
        _proximoPedido = agora + 15f;
        var d = PerfilJogador.Atual != null ? PerfilJogador.Atual.Parceiro : null;
        if (d == null || d.Ficha == null) return;
        if (agora >= _proximoTempo)
        {
            _proximoTempo = agora + 60f;
            CuidadoDigimon.Atualizar(d); // fome e sujeira andam com o tempo
        }
        string chave = null, texto = null;
        if (d.fome < 30f) { chave = "fome"; texto = "I'm hungry! Can we go eat something?"; }
        else if (d.cocos > 0) { chave = "sujo"; texto = $"My place is dirty... ({d.cocos} poop{(d.cocos == 1 ? "" : "s")})\nCan you clean it up?"; }
        else if (d.ferido) { chave = "ferido"; texto = "I'm hurt... Can you patch me up with a Bandage?"; }
        else if (d.humor < 30f) { chave = "triste"; texto = "I'm feeling lonely... Will you play with me?"; }
        if (chave == null) return;
        if (_ultimoPedido.TryGetValue(chave, out var ultimo) && agora - ultimo < IntervaloPedido) return;
        _ultimoPedido[chave] = agora;
        PopupDigimon.Mostrar("pedido", d.Ficha, texto, 45f, AcimaDaJanela, ("Care", Win95Shell.AbrirCuidado), ("Later", null));
    }

    /// <summary>A janelinha sai de cima da janela do parceiro.</summary>
    private Vector3? AcimaDaJanela()
    {
        if (_janela == null || !_janela.gameObject.activeInHierarchy) return null;
        var c = new Vector3[4];
        _janela.GetWorldCorners(c);
        return new Vector3(Mathf.Max(c[1].x + Screen.width * 0.35f, Screen.width * 0.5f), c[1].y + 20f, 0f);
    }

    private void OnDestroy()
    {
        if (_vivo != null) Destroy(_vivo.gameObject);
    }
}
