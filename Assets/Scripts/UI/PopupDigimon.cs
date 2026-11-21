using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tema Windows 95: janelinha pop-up "do Digimon" no lugar dos balões de fala, como uma mensagem de programa:
/// título "Agumon.exe", o Digimon (sprite animada) à esquerda, o texto e, nos pedidos, botões (Feed / Clean / Later).
/// Falas curtas fecham sozinhas; pedidos ficam até o Tamer responder (ou um tempo longo).
/// Cada <c>chave</c> tem no máximo uma janela aberta: uma fala nova com a mesma chave troca o texto da que já está aberta.
/// </summary>
public class PopupDigimon : MonoBehaviour
{
    private const float Largura = 760f;

    private static Canvas _canvas;
    private static readonly Dictionary<string, PopupDigimon> _abertas = new Dictionary<string, PopupDigimon>();
    private static int _cascata;

    private string _chave;
    private RectTransform _rt;
    private TMP_Text _texto;
    private Image _sprite;
    private Sprite[] _quadros;
    private float _fecharEm;
    private bool _temBotoes;
    private CanvasGroup _grupo;
    private Func<Vector3?> _alvo;

    /// <summary>Há algum pedido (janela com botões) aberto?</summary>
    public static bool AlgumPedidoAberto
    {
        get
        {
            foreach (var p in _abertas.Values) if (p != null && p._temBotoes) return true;
            return false;
        }
    }

    public static bool Aberta(string chave) => _abertas.TryGetValue(chave, out var p) && p != null;

    /// <summary>
    /// Abre (ou atualiza) a janela. <paramref name="duracao"/>: segundos até fechar sozinha.
    /// <paramref name="alvo"/>: ponto na tela (pixels) que a janela acompanha, acima dele (ex.: a cabeça do Digimon); null = centro, em cascata.
    /// </summary>
    public static PopupDigimon Mostrar(string chave, DigimonBase ficha, string texto, float duracao,
        Func<Vector3?> alvo = null, params (string rotulo, Action acao)[] botoes)
    {
        if (_abertas.TryGetValue(chave, out var aberta) && aberta != null)
        {
            var querBotoes = botoes != null && botoes.Length > 0;
            if (aberta._temBotoes == querBotoes)
            {
                aberta._texto.text = texto;
                aberta._fecharEm = Mathf.Max(aberta._fecharEm, Time.unscaledTime + duracao);
                return aberta;
            }
            aberta.Fechar(); // muda de fala para pedido (ou o contrário): monta de novo
        }
        Garantir();
        var go = new GameObject("Popup_" + chave, typeof(RectTransform));
        var p = go.AddComponent<PopupDigimon>();
        p._chave = chave;
        p._alvo = alvo;
        p.Montar(ficha, texto, botoes);
        p._fecharEm = Time.unscaledTime + duracao;
        _abertas[chave] = p;
        return p;
    }

    public static void Fechar(string chave)
    {
        if (_abertas.TryGetValue(chave, out var p) && p != null) p.Fechar();
    }

    private static void Garantir()
    {
        if (_canvas != null) return;
        _canvas = FigmaUI.Canvas(null, "PopupsDigimon", 460); // acima da HUD e do cuidado, abaixo do aviso (500)
        SceneManager.MoveGameObjectToScene(_canvas.gameObject, SceneManager.GetActiveScene()); // some ao trocar de cena
    }

    private void Montar(DigimonBase ficha, string texto, (string rotulo, Action acao)[] botoes)
    {
        var temBotoes = botoes != null && botoes.Length > 0;
        _temBotoes = temBotoes;
        var altura = temBotoes ? 330f : 230f;
        var raiz = (RectTransform)_canvas.transform;
        _rt = (RectTransform)transform;
        _rt.SetParent(raiz, false);
        _rt.anchorMin = _rt.anchorMax = new Vector2(0.5f, 0.5f);
        _rt.pivot = new Vector2(0.5f, 0f);
        _rt.sizeDelta = new Vector2(Largura, altura);
        if (_alvo == null)
        {
            // Como as mensagens do Windows: uma em cima da outra, um pouco deslocadas.
            var k = _cascata++ % 4;
            _rt.anchoredPosition = new Vector2(-60f + k * 40f, -60f - k * 40f);
        }

        var nome = ficha != null ? ficha.Name.Trim() : "Digimon";
        var miolo = FigmaUI.Janela(_rt, nome + ".exe", Fechar, 46f);
        gameObject.AddComponent<ContrasteWin95>();

        // O Digimon (sprite do V-Pet) à esquerda, andando no lugar.
        const float lado = 120f;
        var s = FigmaUI.Local(miolo, "Digimon", 26f, 22f, lado, lado);
        _sprite = FigmaUI.Imagem(s, null);
        _sprite.preserveAspect = true;
        _quadros = ficha != null ? SpritesDigimon.Quadros(ficha) : null;
        if (_quadros != null && _quadros.Length > 0) _sprite.sprite = _quadros[0];
        else _sprite.sprite = Win95UI.Icone("aviso");

        _texto = FigmaUI.TextoLocal(miolo, 26f + lado + 26f, 18f, Largura - lado - 100f, 130f, texto, 36f, FigmaUI.Peso.Normal,
            TextAlignmentOptions.MidlineLeft, false);
        _texto.textWrappingMode = TextWrappingModes.Normal;
        _texto.enableAutoSizing = true;
        _texto.fontSizeMin = 22f;
        _texto.fontSizeMax = 36f;

        if (temBotoes)
        {
            const float w = 210f, h = 78f, folga = 24f;
            var total = botoes.Length * w + (botoes.Length - 1) * folga;
            for (var i = 0; i < botoes.Length; i++)
            {
                var (rotulo, acao) = botoes[i];
                var b = FigmaUI.Local(miolo, "Botao_" + rotulo, 0, 0, w, h);
                b.anchorMin = b.anchorMax = new Vector2(0.5f, 0f);
                b.pivot = new Vector2(0f, 0f);
                b.anchoredPosition = new Vector2(-total / 2f + i * (w + folga), 22f);
                FigmaUI.BotaoWin95(b, rotulo, 32f, () =>
                {
                    Fechar();
                    acao?.Invoke();
                });
            }
        }
        StartCoroutine(Entrar());
    }

    private IEnumerator Entrar()
    {
        for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 0.18f)
        {
            _rt.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        _rt.localScale = Vector3.one;
    }

    private void Update()
    {
        if (Time.unscaledTime >= _fecharEm) { Fechar(); return; }
        // Some (sem fechar) enquanto outra tela, um diálogo, o loading ou a área de trabalho estão por cima.
        var escondida = TelaFigma.Aberta != null || Dialogo.Aberto || TelaCarregamento.Carregando || Win95Shell.AreaDeTrabalhoAberta;
        if (_grupo == null) _grupo = gameObject.AddComponent<CanvasGroup>();
        _grupo.alpha = escondida ? 0f : 1f;
        _grupo.blocksRaycasts = !escondida;
        if (escondida && !_temBotoes) _fecharEm += Time.unscaledDeltaTime; // a fala espera a tela fechar
        if (_quadros != null && _quadros.Length > 1)
            _sprite.sprite = _quadros[Mathf.FloorToInt(Time.unscaledTime / 0.3f) % Mathf.Min(2, _quadros.Length)];

        // Acompanha o ponto da tela (acima da cabeça do Digimon), sem sair da tela nem cobrir o painel de cima.
        if (_alvo == null) return;
        var tela = _alvo();
        if (tela == null) return;
        var raiz = (RectTransform)_canvas.transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(raiz, tela.Value, null, out var local)) return;
        var meiaL = raiz.rect.width / 2f - Largura / 2f - 10f;
        var limiteY = raiz.rect.height / 2f - raiz.rect.height * 0.25f - _rt.sizeDelta.y; // abaixo do painel de cima
        local.x = Mathf.Clamp(local.x, -meiaL, meiaL);
        local.y = Mathf.Clamp(local.y + 30f, -raiz.rect.height / 2f + 300f, limiteY);
        _rt.anchoredPosition = local;
    }

    public void Fechar()
    {
        if (this == null) return;
        if (_chave != null && _abertas.TryGetValue(_chave, out var p) && p == this) _abertas.Remove(_chave);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (_chave != null && _abertas.TryGetValue(_chave, out var p) && p == this) _abertas.Remove(_chave);
        if (_abertas.Count == 0) _cascata = 0;
    }
}
