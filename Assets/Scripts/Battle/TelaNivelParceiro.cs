using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Aviso de que os status do parceiro subiram (estilo Next Order), mostrado ao voltar ao mapa depois de uma vitória (a tela de recompensa
/// só mostra um resumo). Mesmo padrão da tela de recompensa: painel azul com abas, separadores, cantoneiras e o botão
/// OK do Figma (Resources/UI/Recompensa). Mostra o parceiro e cada status antes → depois, com a barra enchendo.
/// O nível do Tamer continua na tela "Level Up" (TelaLevelUp). Os dados vêm de ResultadoBatalha.NivelPendente.
/// </summary>
public class TelaNivelParceiro : MonoBehaviour
{
    // Medidas do Figma num painel de 395 de largura, multiplicadas por F (900 de largura na tela de 1080).
    private const float F = 900f / 395f;
    private const float Atraso = 0.8f; // espera o mapa aparecer (a tela de carregamento sumir)

    private ResultadoBatalha.Resumo _r;
    private RectTransform _painel, _cheio;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
    }

    private static void AoCarregar(Scene cena, LoadSceneMode modo)
    {
        if (cena.name != Cenas.Mapa || ResultadoBatalha.NivelPendente == null) return;
        var r = ResultadoBatalha.NivelPendente;
        ResultadoBatalha.NivelPendente = null;
        new GameObject("TelaNivelParceiro").AddComponent<TelaNivelParceiro>()._r = r;
    }

    private IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(Atraso);
        Montar();
        // Painel entrando com um pulo pequeno e a barra enchendo.
        for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 0.25f)
        {
            _painel.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        _painel.localScale = Vector3.one;
        for (float k = 0; k < 1f; k += Time.unscaledDeltaTime / 0.9f)
        {
            Encher(Mathf.SmoothStep(0f, 1f, k));
            yield return null;
        }
        Encher(1f);
    }

    private void Montar()
    {
        var go = new GameObject("UI_NivelParceiro", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        UIResponsiva.ConfigurarEscala(go.GetComponent<CanvasScaler>(), new Vector2(1080, 1920));
        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));

        // Véu escuro que bloqueia o mapa atrás.
        var veu = new GameObject("Veu", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        veu.SetParent(go.transform, false);
        veu.anchorMin = Vector2.zero;
        veu.anchorMax = Vector2.one;
        veu.offsetMin = veu.offsetMax = Vector2.zero;
        veu.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);

        _painel = new GameObject("Painel", typeof(RectTransform)).GetComponent<RectTransform>();
        _painel.SetParent(go.transform, false);
        _painel.anchorMin = _painel.anchorMax = _painel.pivot = new Vector2(0.5f, 0.5f);
        _painel.sizeDelta = new Vector2(395f * F, 410f * F);
        _painel.anchoredPosition = new Vector2(0f, -40f);
        if (TemaUI.Win95)
        {
            FigmaUI.Janela(Ret(_painel, "Fundo", 0f, 0f, 395f, 410f), "Status Up!", () => Destroy(gameObject), 58f);
            _painel.gameObject.AddComponent<ContrasteWin95>();
        }
        else Img(Ret(_painel, "Fundo", 0f, 0f, 395f, 410f), Sprite("painel"));

        // Título em cima do painel.
        var titulo = Texto(_painel, "STATUS UP!", 90f);
        var trt = titulo.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
        trt.pivot = new Vector2(0.5f, 0f);
        trt.anchoredPosition = new Vector2(0f, 40f);
        trt.sizeDelta = new Vector2(1000f, 120f);
        titulo.outlineWidth = 0.2f;
        titulo.outlineColor = new Color32(0, 60, 110, 255);
        if (TemaUI.Win95) titulo.gameObject.SetActive(false); // o título fica na barra da janela

        // Retrato do parceiro, com cantoneiras.
        const float rx = 137f, ry = 40f, rl = 120f;
        var retrato = Ret(_painel, "Retrato", rx, ry, rl, rl).gameObject.AddComponent<RawImage>();
        retrato.raycastTarget = false;
        retrato.texture = _r.FichaParceiro != null ? RetratoDigimon.Obter(_r.FichaParceiro, 256) : null;
        if (retrato.texture == null) retrato.color = new Color(1f, 1f, 1f, 0.15f);
        if (TemaUI.Win95)
        {
            var moldura = Img(Ret(_painel, "Moldura", rx - 3f, ry - 3f, rl + 6f, rl + 6f), Win95UI.MolduraAfundada);
            moldura.type = Image.Type.Sliced;
        }
        else
        {
            Img(Ret(_painel, "CantoEC", rx - 4f, ry - 4f, 17f, 15f), Sprite("canto_esq_cima"));
            Img(Ret(_painel, "CantoDC", rx + rl - 13f, ry - 4f, 17f, 15f), Sprite("canto_dir_cima"));
            Img(Ret(_painel, "CantoEB", rx - 4f, ry + rl - 11f, 17f, 15f), Sprite("canto_esq_baixo"));
            Img(Ret(_painel, "CantoDB", rx + rl - 13f, ry + rl - 11f, 17f, 15f), Sprite("canto_dir_baixo"));
        }

        // Linhas: nome e os status que subiram (antes → depois).
        Linha("Digimon", _r.NomeParceiro, 184f);
        Img(Ret(_painel, "Separador1", 63f, 203f, 265f, 2f), TemaUI.Win95 ? Win95UI.Linha : Sprite("separador"));
        var partes = new System.Collections.Generic.List<string>();
        foreach (var (sigla, antes, depois) in _r.ListaGanhos) partes.Add($"{sigla} {antes} → <color={(TemaUI.Win95 ? "#000080" : "#FFE066")}>{depois}</color>");
        var ganhos = Texto(_painel, string.Join("   ", partes), 19f * F);
        Posicionar(ganhos.rectTransform, 30f, 218f, 335f);
        ganhos.rectTransform.sizeDelta = new Vector2(335f * F, 26f * F);
        ganhos.enableAutoSizing = true;
        ganhos.fontSizeMax = 19f * F;
        ganhos.fontSizeMin = 11f * F;

        // Barra (fundo escuro + parte cheia amarela).
        var fundo = Ret(_painel, "BarraFundo", 40f, TemaUI.Win95 ? 242f : 246f, 315f, TemaUI.Win95 ? 16f : 12f);
        if (TemaUI.Win95)
        {
            // Barra de progresso do Windows 95: campo afundado e blocos azuis.
            var campo = fundo.gameObject.AddComponent<Image>();
            campo.sprite = Win95UI.AfundadoFino;
            campo.type = Image.Type.Sliced;
            var m = 2f * Win95UI.Pixel;
            var trilho = new GameObject("Trilho", typeof(RectTransform)).GetComponent<RectTransform>();
            trilho.SetParent(fundo, false);
            trilho.anchorMin = Vector2.zero;
            trilho.anchorMax = Vector2.one;
            trilho.offsetMin = new Vector2(m, m);
            trilho.offsetMax = new Vector2(-m, -m);
            _cheio = new GameObject("Cheio", typeof(RectTransform)).GetComponent<RectTransform>();
            _cheio.SetParent(trilho, false);
            _cheio.anchorMin = Vector2.zero;
            _cheio.anchorMax = new Vector2(0f, 1f);
            _cheio.offsetMin = _cheio.offsetMax = Vector2.zero;
            FigmaUI.BlocosNaBarra(_cheio, 16f * F - 2f * m);
        }
        else
        {
            fundo.gameObject.AddComponent<Image>().color = new Color(0f, 0.25f, 0.42f, 1f);
            _cheio = new GameObject("Cheio", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            _cheio.SetParent(fundo, false);
            _cheio.anchorMin = Vector2.zero;
            _cheio.anchorMax = new Vector2(0f, 1f);
            _cheio.offsetMin = _cheio.offsetMax = Vector2.zero;
            _cheio.GetComponent<Image>().color = new Color(1f, 0.88f, 0.4f);
        }
        Encher(0f);

        var aviso = Texto(_painel, $"{_r.NomeParceiro} grew stronger in battle!", 17f * F);
        var art = aviso.rectTransform;
        art.anchorMin = art.anchorMax = art.pivot = new Vector2(0f, 1f);
        art.anchoredPosition = new Vector2(30f * F, -264f * F);
        art.sizeDelta = new Vector2(335f * F, 56f * F);
        aviso.textWrappingMode = TextWrappingModes.Normal;

        // OK.
        if (TemaUI.Win95)
        {
            FigmaUI.BotaoWin95(Ret(_painel, "OK", 118f, 335f, 160f, 46f), "OK", 40f, () => Destroy(gameObject));
            return;
        }
        var ok = Ret(_painel, "OK", 123f, 330f, 148f, 50f);
        var okImg = Img(ok, Sprite("botao_ok"));
        okImg.preserveAspect = true;
        okImg.raycastTarget = true;
        ok.gameObject.AddComponent<Button>().onClick.AddListener(() => Destroy(gameObject));
    }

    private void Encher(float fracao)
    {
        if (_cheio == null) return;
        _cheio.anchorMax = new Vector2(Mathf.Clamp01(fracao), 1f);
        _cheio.gameObject.SetActive(fracao > 0.01f);
    }

    private void Linha(string rotulo, string valor, float y)
    {
        var a = Texto(_painel, rotulo, 20f * F);
        Posicionar(a.rectTransform, 40f, y, 160f);
        a.alignment = TextAlignmentOptions.MidlineLeft;
        var b = Texto(_painel, valor, 20f * F);
        Posicionar(b.rectTransform, 160f, y, 195f);
        b.alignment = TextAlignmentOptions.MidlineRight;
    }

    private static void Posicionar(RectTransform rt, float x, float y, float w)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x * F, -(y - 14f) * F);
        rt.sizeDelta = new Vector2(w * F, 28f * F);
    }

    private static Sprite Sprite(string nome) => Resources.Load<Sprite>("UI/Recompensa/" + nome);

    private static RectTransform Ret(Transform pai, string nome, float x, float y, float w, float h)
    {
        var rt = new GameObject(nome, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(pai, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x * F, -y * F);
        rt.sizeDelta = new Vector2(w * F, h * F);
        return rt;
    }

    private static Image Img(RectTransform rt, Sprite sprite)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text Texto(Transform pai, string texto, float tamanho)
    {
        var go = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(pai, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (EstiloUI.Atual != null && EstiloUI.Atual.FonteNegrito != null) t.font = EstiloUI.Atual.FonteNegrito;
        t.text = texto;
        t.fontSize = tamanho;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.raycastTarget = false;
        return t;
    }
}
