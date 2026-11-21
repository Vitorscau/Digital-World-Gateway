using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Filtro de monitor antigo (CRT) por cima do jogo todo no tema Windows 95: linhas de varredura, bordas escurecidas
/// (vinheta), um leve tremor de brilho e uma faixa clara descendo devagar. Não recebe toques.
/// Liga e desliga em Settings (salvo em PlayerPrefs "crt").
/// </summary>
public class FiltroCRT : MonoBehaviour
{
    private const string Chave = "crt";
    private static FiltroCRT _atual;

    public static bool Ligado
    {
        get => PlayerPrefs.GetInt(Chave, 1) == 1;
        set
        {
            PlayerPrefs.SetInt(Chave, value ? 1 : 0);
            PlayerPrefs.Save();
            Aplicar();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar() => Aplicar();

    /// <summary>Cria ou remove o filtro conforme o tema e a opção.</summary>
    public static void Aplicar()
    {
        var querer = TemaUI.Win95 && Ligado;
        if (querer && _atual == null)
        {
            var go = new GameObject("FiltroCRT");
            DontDestroyOnLoad(go);
            _atual = go.AddComponent<FiltroCRT>();
        }
        else if (!querer && _atual != null)
        {
            Destroy(_atual.gameObject);
            _atual = null;
        }
    }

    private CanvasGroup _grupo;
    private RectTransform _faixa;

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 3000; // por cima de tudo
        var escala = gameObject.AddComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; // 1 pixel da textura = 1 pixel da tela
        _grupo = gameObject.AddComponent<CanvasGroup>();
        _grupo.blocksRaycasts = false;
        _grupo.interactable = false;

        // Máscara de pixels: quadradinhos de 4x4 pixels da tela, cada um com 3 faixas (vermelha, verde e azul) e um
        // contorno escuro em volta, como a grade de fósforo dos monitores antigos.
        var linhas = Camada("Grade");
        var l = linhas.gameObject.AddComponent<Image>();
        l.sprite = Gerar(4, 4, (x, y) =>
        {
            if (x == 3 || y == 0) return new Color(0f, 0f, 0.04f, 0.28f); // contorno do quadradinho
            return x == 0 ? new Color(1f, 0.2f, 0.2f, 0.06f) : x == 1 ? new Color(0.2f, 1f, 0.2f, 0.06f) : new Color(0.2f, 0.3f, 1f, 0.06f);
        });
        l.type = Image.Type.Tiled;
        l.raycastTarget = false;

        // Vinheta: as bordas e os cantos escurecem, como no vidro curvo do tubo.
        var vinheta = Camada("Vinheta");
        var v = vinheta.gameObject.AddComponent<Image>();
        v.sprite = Gerar(128, 128, (x, y) =>
        {
            var dx = (x + 0.5f) / 64f - 1f;
            var dy = (y + 0.5f) / 64f - 1f;
            var d = Mathf.Pow(Mathf.Abs(dx), 4f) + Mathf.Pow(Mathf.Abs(dy), 4f);
            return new Color(0f, 0f, 0f, Mathf.Clamp01(d * 0.55f));
        }, FilterMode.Bilinear);
        v.raycastTarget = false;

        // Faixa clara que desce devagar (o "rolamento" da imagem).
        _faixa = Camada("Faixa");
        _faixa.anchorMin = new Vector2(0f, 1f);
        _faixa.anchorMax = new Vector2(1f, 1f);
        _faixa.sizeDelta = new Vector2(0f, Screen.height * 0.12f);
        var f = _faixa.gameObject.AddComponent<Image>();
        f.sprite = Gerar(1, 32, (x, y) => new Color(1f, 1f, 1f, 0.045f * Mathf.Sin(y / 31f * Mathf.PI)), FilterMode.Bilinear);
        f.raycastTarget = false;
    }

    private void Update()
    {
        // Tremor de brilho bem leve.
        _grupo.alpha = 0.92f + 0.08f * Mathf.PerlinNoise(Time.unscaledTime * 6f, 0.3f);
        var altura = ((RectTransform)transform).rect.height;
        var t = Time.unscaledTime * 0.08f % 1f;
        _faixa.anchoredPosition = new Vector2(0f, -t * (altura + _faixa.sizeDelta.y) + _faixa.sizeDelta.y);
    }

    private RectTransform Camada(string nome)
    {
        var rt = new GameObject(nome, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    private static Sprite Gerar(int w, int h, System.Func<int, int, Color> cor, FilterMode filtro = FilterMode.Point)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = filtro, wrapMode = TextureWrapMode.Repeat };
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
            t.SetPixel(x, y, cor(x, y));
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }
}
