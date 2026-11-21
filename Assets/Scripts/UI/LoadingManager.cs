using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;
using TMPro;

/// <summary>
/// Tela de carregamento do menu (logo no meio e a cena 3D rodando atrás). Enquanto a cena do mapa é carregada
/// de verdade em segundo plano, aparece uma barra fina no pé da tela com dicas em cima (estilo Pokémon GO).
/// O som do Digivice toca assim que a tela abre. Quando o mapa termina de carregar (e passou o tempo mínimo), o logo
/// entra, a tela escurece até ficar preta e o jogo entra sozinho na cena carregada (não precisa tocar).
/// </summary>
public class LoadingManager : MonoBehaviour
{
    [Tooltip("Barra antiga (fica escondida; a barra fina é montada por código).")]
    public Slider loadingBar;
    public GameObject playButton;

    [Header("Logo do Jogo")]
    public RectTransform gameLogo; // Arraste o logo no Inspector
    public float logoScaleDuration = 1f;
    public Vector3 logoStartScale = new Vector3(0.1f, 0.1f, 0.1f);
    public Vector3 logoEndScale = Vector3.one;

    [Header("Tempo mínimo na tela (para dar tempo de ler uma dica)")]
    public float minLoadTime = 4f;
    public float maxLoadTime = 4f;

    [Header("Cena carregada em segundo plano")]
    public string cenaParaCarregar = Cenas.Mapa;

    [Header("Barra fina e dicas (medidas na resolução de referência, a partir do centro)")]
    public float barraY = -1000f;
    public float barraLargura = 880f;
    public float barraAltura = 16f;
    public float tamanhoDica = 46f;
    public float tempoPorDica = 4f;

    private static AsyncOperation _preCarregamento;

    private CanvasGroup _grupo;
    private RectTransform _trilho, _cheia;
    private TMP_Text _dica;
    private int _indiceDica;

    /// <summary>
    /// Entra na cena que já foi carregada em segundo plano. Direto, sem a TelaCarregamento: o próprio menu
    /// já foi a tela de loading. Retorna false se não houver cena pré-carregada.
    /// </summary>
    public static bool AtivarCenaPreCarregada()
    {
        if (_preCarregamento == null) return false;
        _preCarregamento.allowSceneActivation = true;
        _preCarregamento = null;
        return true;
    }

    void Start()
    {
        if (loadingBar != null)
        {
            loadingBar.value = 0f;
            loadingBar.gameObject.SetActive(false);
        }
        if (playButton != null) playButton.SetActive(false); // não precisa mais tocar para entrar

        if (gameLogo != null)
        {
            // O som do Digivice (que estava no logo e tocava só quando ele aparecia) toca agora, na entrada da tela.
            var somLogo = gameLogo.GetComponent<AudioSource>();
            if (somLogo != null)
            {
                somLogo.playOnAwake = false;
                var clipe = somLogo.clip;
                if (clipe != null)
                {
                    var som = gameObject.AddComponent<AudioSource>();
                    som.playOnAwake = false;
                    som.volume = somLogo.volume;
                    som.outputAudioMixerGroup = somLogo.outputAudioMixerGroup;
                    som.PlayOneShot(clipe);
                }
            }
            gameLogo.localScale = logoStartScale;
            gameLogo.gameObject.SetActive(false);
        }

        MontarBarra();
        StartCoroutine(Carregar());
    }

    /// <summary>Barra fina + dica, dentro da área segura (não fica embaixo da barra de gestos).</summary>
    private CarregamentoDos _dos;

    private void MontarBarra()
    {
        if (TemaUI.Win95)
        {
            // Tema Windows 95: prompt do MS-DOS com o programa "rodando" e a caixa com o Agumon levando a carta.
            var tela = FigmaUI.Tela(transform, "CarregamentoDos", 960);
            _dos = CarregamentoDos.Montar(tela);
            _grupo = _dos.Grupo;
            _grupo.blocksRaycasts = true; // a caixa pode ser arrastada
            _trilho = _dos.BarraTrilho;
            _cheia = _dos.BarraCheia;
            _dica = _dos.Dica;
            _dica.text = TelaCarregamento.ProximaDica(ref _indiceDica);
            return;
        }
        var canvas = GetComponentInParent<Canvas>();
        var escala = canvas != null ? canvas.GetComponent<CanvasScaler>() : null;
        var area = (RectTransform)new GameObject("Carregamento", typeof(RectTransform)).transform;
        area.SetParent(canvas != null ? canvas.transform : transform, false);
        area.gameObject.AddComponent<AreaDeDesenho>().Tamanho = escala != null ? escala.referenceResolution : UIResponsiva.ReferenciaCenas;
        _grupo = area.gameObject.AddComponent<CanvasGroup>();
        _grupo.blocksRaycasts = false;

        _trilho = (RectTransform)new GameObject("Barra", typeof(RectTransform)).transform;
        _trilho.SetParent(area, false);
        _trilho.anchoredPosition = new Vector2(0f, barraY);
        _trilho.sizeDelta = new Vector2(barraLargura, barraAltura);
        _cheia = TelaCarregamento.BarraFina(_trilho);

        _dica = FigmaUI.Texto(area, TelaCarregamento.ProximaDica(ref _indiceDica), tamanhoDica, FigmaUI.Peso.Normal, TextAlignmentOptions.Bottom);
        _dica.textWrappingMode = TextWrappingModes.Normal;
        var rt = _dica.rectTransform;
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, barraY + 36f);
        rt.sizeDelta = new Vector2(960f, 200f);

        // O que está carregando agora (embaixo da barra, pequeno e discreto).
        _etapa = FigmaUI.Texto(area, "", tamanhoDica * 0.62f, FigmaUI.Peso.Normal, TextAlignmentOptions.Top);
        _etapa.color = new Color(1f, 1f, 1f, 0.7f);
        var re = _etapa.rectTransform;
        re.pivot = new Vector2(0.5f, 1f);
        re.anchoredPosition = new Vector2(0f, barraY - 22f);
        re.sizeDelta = new Vector2(960f, 60f);
    }

    /// <summary>Tempo mínimo na tela (só para dar para ler a dica); o resto é carregamento de verdade.</summary>
    private const float TempoMinimoNaTela = 2.5f;

    /// <summary>Windows 95: tempo do prompt na tela (o programa "roda" e o Digimon leva a carta até o globo).</summary>
    private const float DuracaoWin95 = 14f;

    // Etapas do carregamento e quanto cada uma vale na barra (soma 1).
    private const float PesoConta = 0.08f, PesoPerfil = 0.02f, PesoFichas = 0.45f, PesoTabelas = 0.1f, PesoCena = 0.35f;

    private float _progresso;   // progresso real (0 a 1), soma das etapas
    private float _mostrado;    // o que a barra mostra (anda suave atrás do real)
    private float _tempo, _tempoDica;
    private TMP_Text _etapa;

    IEnumerator Carregar()
    {
        var tempoMinimo = Mathf.Min(Random.Range(minLoadTime, maxLoadTime), TempoMinimoNaTela);
        if (TemaUI.Win95) tempoMinimo = Mathf.Max(tempoMinimo, DuracaoWin95); // dá tempo de ver o programa "rodando" e o Digimon levar a carta
        StartCoroutine(AnimarBarra());

        // 1) Conta: recupera a sessão e o save da nuvem (ou mostra o login) antes de decidir a primeira cena,
        //    porque o save da nuvem pode mudar se o jogo começa no Digitama ou no mapa.
        Etapa("Connecting to your account...");
        yield return ContaJogador.AntesDeEntrar();
        var base0 = PesoConta;
        _progresso = base0;

        // 2) Perfil do Tamer.
        Etapa("Loading your Tamer...");
        var perfil = PerfilJogador.Atual;
        yield return null;
        base0 += PesoPerfil;
        _progresso = base0;

        // 3) Fichas de todos os Digimon (com modelos), aos poucos para a tela não travar.
        var inicioFichas = base0;
        yield return CatalogoDigimon.CarregarAosPoucos((feitas, total) =>
        {
            Etapa($"Loading Digimon data... {feitas}/{total}");
            _progresso = inicioFichas + PesoFichas * feitas / Mathf.Max(1, total);
        });
        base0 += PesoFichas;
        _progresso = base0;

        // 4) Tabelas do jogo (uma por quadro): técnicas, status, digivolução, tamanhos, spawn, efeitos e interface.
        Etapa("Preparing techniques and digivolutions...");
        var parceiro = perfil.Parceiro != null ? perfil.Parceiro.Ficha : null;
        var tabelas = new System.Action[]
        {
            () => { if (parceiro != null) Tecnica.DaEspecie(parceiro); },
            () => { if (parceiro != null) Tecnica.AnimacaoDaEspecie(parceiro, "Attack"); },
            () => { if (parceiro != null) StatusEspecie.Tem(parceiro); },
            () => { if (parceiro != null) Digivolucao.DestinosOficiais(parceiro); },
            () => { if (parceiro != null) { DigimonVisual.TamanhoRegua(parceiro); DigimonVisual.Ajuste(parceiro); } },
            () => { var _ = ConfigSpawn.Atual; },
            () => { var _ = VfxBatalha.Atual; },
            () => { var _ = EstiloUI.Atual; },
        };
        for (var i = 0; i < tabelas.Length; i++)
        {
            try { tabelas[i](); }
            catch (System.Exception e) { Debug.LogWarning("[Carregamento] " + e.Message); }
            _progresso = base0 + PesoTabelas * (i + 1) / tabelas.Length;
            yield return null;
        }
        base0 += PesoTabelas;
        _progresso = base0;

        // 5) Primeira cena (mapa ou Digitama), carregada em segundo plano; entra quando a barra encher.
        Etapa("Entering the Digital World...");
        if (!string.IsNullOrEmpty(cenaParaCarregar) && _preCarregamento == null)
        {
            _preCarregamento = SceneManager.LoadSceneAsync(cenaParaCarregar == Cenas.Mapa ? Cenas.Inicio : cenaParaCarregar);
            if (_preCarregamento != null) _preCarregamento.allowSceneActivation = false;
        }
        while (_preCarregamento != null && _preCarregamento.progress < 0.9f)
        {
            // O carregamento do Unity para em 0.9 enquanto espera a ativação.
            _progresso = base0 + PesoCena * Mathf.Clamp01(_preCarregamento.progress / 0.9f);
            yield return null;
        }
        _progresso = 1f;
        Etapa("Ready!");

        // Espera a barra encher (e o tempo mínimo para ler a dica).
        while (_mostrado < 0.999f || _tempo < tempoMinimo) yield return null;

        // Barra e dica somem e o logo entra.
        // (Windows 95: o prompt fica na tela até escurecer, sem mostrar a cena do menu por trás.)
        if (!TemaUI.Win95)
        {
            for (var t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                _grupo.alpha = 1f - t / 0.3f;
                yield return null;
            }
            _grupo.gameObject.SetActive(false);
        }

        if (gameLogo != null && !TemaUI.Win95) // Windows 95: sem a tela do logo, vai direto do prompt para o jogo
        {
            gameLogo.gameObject.SetActive(true);
            yield return StartCoroutine(AnimateLogoScale());
        }

        // Entra sozinho: escurece até ficar preta e troca de cena.
        if (!TemaUI.Win95) yield return new WaitForSeconds(0.6f);
        yield return Escurecer(0.6f);
        if (!AtivarCenaPreCarregada()) TelaCarregamento.Ir(Cenas.Inicio);
    }

    /// <summary>Barra seguindo o progresso real (suave) e as dicas trocando, enquanto a tela estiver aberta.</summary>
    private IEnumerator AnimarBarra()
    {
        while (_grupo != null && _grupo.gameObject.activeSelf)
        {
            _tempo += Time.unscaledDeltaTime;
            _tempoDica += Time.unscaledDeltaTime;
            if (_tempoDica >= tempoPorDica)
            {
                _tempoDica = 0f;
                _dica.text = TelaCarregamento.ProximaDica(ref _indiceDica);
            }
            // Anda rápido até o real, mas sem pular (fica gostoso de ver mesmo quando uma etapa termina de uma vez).
            // Windows 95: a barra também acompanha o tempo mínimo (o Digimon anda até o globo sem parar no meio).
            var alvo = TemaUI.Win95 ? Mathf.Min(_progresso, _tempo / DuracaoWin95) : _progresso;
            _mostrado = Mathf.MoveTowards(_mostrado, alvo, Time.unscaledDeltaTime * 1.2f);
            TelaCarregamento.AtualizarBarraFina(_trilho, _cheia, _mostrado);
            if (_dos != null) _dos.Progresso(_mostrado);
            if (loadingBar != null) loadingBar.value = _mostrado;
            yield return null;
        }
    }

    /// <summary>Texto pequeno embaixo da barra dizendo o que está carregando agora.</summary>
    private void Etapa(string texto)
    {
        if (_etapa != null) _etapa.text = texto;
        if (_dos != null) _dos.Linha(texto);
    }

    /// <summary>Tela preta por cima de tudo, aparecendo aos poucos.</summary>
    private IEnumerator Escurecer(float duracao)
    {
        var go = new GameObject("TelaPreta", typeof(Canvas), typeof(Image));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var img = go.GetComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0f);
        img.raycastTarget = true;
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        for (float t = 0; t < duracao; t += Time.unscaledDeltaTime)
        {
            img.color = new Color(0f, 0f, 0f, t / duracao);
            yield return null;
        }
        img.color = Color.black;
    }

    IEnumerator AnimateLogoScale()
    {
        float elapsed = 0f;
        while (elapsed < logoScaleDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / logoScaleDuration);
            gameLogo.localScale = Vector3.Lerp(logoStartScale, logoEndScale, t);
            yield return null;
        }
    }
}
