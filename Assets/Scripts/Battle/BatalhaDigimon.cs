using System.Collections;
using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Batalha única do jogo (substitui as três versões antigas):
/// cria o parceiro do jogador e o Digimon selvagem a partir das fichas, faz a contagem,
/// deixa os dois lutarem com dano calculado pelos atributos e, no fim, dá XP, bits,
/// captura o Digimon (na vitória) e avança as missões.
///
/// Na Battle_Scene (arena 3D, sem AR — o padrão do jogo) ele se monta sozinho ao abrir a cena, com a HUD
/// (HudBatalha), a câmera atrás do parceiro e um botão "AR" para levar esta batalha para o AR antes de começar.
/// No AR, a arena chama IniciarEm(...).
/// </summary>
public class BatalhaDigimon : MonoBehaviour
{
    private Transform _pontoJogador, _pontoInimigo, _pai;
    private float _altura = 1f;
    private Encontro _encontro;
    private CriaturaArena _jogador, _inimigo;
    private HPBar _barraJogador, _barraInimigo;
    private BattleHud _hudJogador, _hudInimigo;
    private bool _terminou;
    private bool _semAR;          // arena 3D comum (Battle_Scene)
    private bool _lutaComecou;
    private GameObject _botaoAR;

    private Canvas _canvas;
    private TMP_Text _textoGrande;
    private GameObject _painelResultado;

    // ------------------------------------------------------------ Montagem automática

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregarCena;
        SceneManager.sceneLoaded += AoCarregarCena;
        AoCarregarCena(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void AoCarregarCena(Scene cena, LoadSceneMode modo)
    {
        if (cena.name != Cenas.Batalha || FindFirstObjectByType<BatalhaDigimon>() != null) return;
        var spawnJogador = GameObject.Find("SpawnPlayer");
        var spawnInimigo = GameObject.Find("SpawnEnemy");
        if (spawnJogador == null || spawnInimigo == null)
        {
            Debug.LogWarning("[Batalha] SpawnPlayer/SpawnEnemy não encontrados na Battle_Scene.");
            return;
        }

        // Os Digimons de exemplo que já estão na cena servem de referência de tamanho e saem de cena.
        var altura = 0f;
        var n = 0;
        foreach (var c in FindObjectsByType<CriaturaArena>(FindObjectsSortMode.None))
        {
            var h = DigimonVisual.Altura(c.gameObject);
            if (h > 0) { altura += h; n++; }
            c.gameObject.SetActive(false);
        }
        altura = n > 0 ? altura / n : 1.5f;

        IniciarEm(spawnJogador.transform, spawnInimigo.transform, altura, null)._semAR = true;
    }

    /// <summary>Começa a batalha usando estes pontos (usado pela arena do AR e pela Battle_Scene).</summary>
    public static BatalhaDigimon IniciarEm(Transform pontoJogador, Transform pontoInimigo, float altura, Transform pai)
    {
        var go = new GameObject("BatalhaDigimon");
        var b = go.AddComponent<BatalhaDigimon>();
        b._pontoJogador = pontoJogador;
        b._pontoInimigo = pontoInimigo;
        b._altura = altura;
        b._pai = pai;
        return b;
    }

    // ------------------------------------------------------------ Batalha

    private IEnumerator Start()
    {
        _encontro = Encontro.Atual ?? Encontro.Teste();
        if (_encontro.FichaParceiro == null || _encontro.FichaInimigo == null)
        {
            Debug.LogError("[Batalha] Falta a ficha do parceiro ou do inimigo em Resources/Digimons.");
            yield break;
        }

        MontarUI();
        if (_semAR) DesligarSistemaAntigo();
        else AcharHuds();

        CrescimentoDigimon.IniciarBatalha();
        var parceiro = _encontro.Parceiro != null ? new Digimon(_encontro.Parceiro) : new Digimon(_encontro.FichaParceiro, 5);
        var selvagem = EhPvp ? new Digimon(_encontro.Pvp.Digimon) : new Digimon(_encontro.FichaInimigo, Mathf.Max(1, _encontro.NivelInimigo));

        // Diferença de estágio (o maior fica com a altura da luta, o menor proporcionalmente menor).
        DigimonVisual.FracaoPorTamanho(_encontro.FichaParceiro, _encontro.FichaInimigo, out var fJogador, out var fInimigo);
        if (EhRaid) { fInimigo = 1.8f; fJogador = Mathf.Min(fJogador, 0.75f); } // chefe de raid gigante
        _jogador = DigimonVisual.Criar(_encontro.FichaParceiro, null, _pontoJogador, _altura * fJogador, _pai, _altura);
        _inimigo = DigimonVisual.Criar(_encontro.FichaInimigo, _encontro.ModeloInimigo, _pontoInimigo, _altura * fInimigo, _pai, _altura);
        if (_jogador == null || _inimigo == null)
        {
            Debug.LogError("[Batalha] Não consegui criar os modelos dos Digimons.");
            yield break;
        }

        // Um olhando para o outro.
        _jogador.transform.LookAt(new Vector3(_inimigo.transform.position.x, _jogador.transform.position.y, _inimigo.transform.position.z));
        _inimigo.transform.LookAt(new Vector3(_jogador.transform.position.x, _inimigo.transform.position.y, _jogador.transform.position.z));

        if (_hudJogador != null) _hudJogador.SetData(parceiro);
        if (_hudInimigo != null) _hudInimigo.SetData(selvagem);
        _jogador.Configurar(parceiro, _inimigo, _barraJogador);
        _jogador.doJogador = true;
        _inimigo.Configurar(selvagem, _jogador, _barraInimigo);
        Itens.AplicarNaBatalha(PerfilJogador.Atual, _jogador); // Bandage, disquetes e discos ativados na Bag
        if (EhRaid) _inimigo.DefinirVida(_encontro.Raid.HpMax, _encontro.RaidHp); // vida compartilhada do chefe
        if (EhPvp)
        {
            // PvP começa com os dois de vida cheia (e não gasta a vida do parceiro).
            _jogador.DefinirVida(_jogador.VidaMaxima, _jogador.VidaMaxima);
            _inimigo.DefinirVida(_inimigo.VidaMaxima, _inimigo.VidaMaxima);
        }
        _jogador.Derrotado += _ => Terminar(false);
        _inimigo.Derrotado += _ => Terminar(true);

        // Sem HUD na cena (arena 3D): monta a do Figma, com HP e MP.
        if (_hudJogador == null && _hudInimigo == null) HudBatalha.Criar(_canvas.transform, _jogador, _inimigo);
        if (_semAR)
        {
            EnquadrarCamera();
            if (!EhRaid && !EhPvp) MontarBotaoAR();
        }

        // Primeira batalha: o Jijimon explica como funciona (só uma vez).
        yield return Tutoriais.MostrarEEsperar("batalha");

        // Contagem regressiva (dá tempo de trocar para o AR).
        foreach (var t in new[] { "3", "2", "1", "FIGHT!" })
        {
            _textoGrande.text = t;
            yield return new WaitForSeconds(t == "FIGHT!" ? 0.6f : 0.8f);
        }
        _textoGrande.text = "";
        _lutaComecou = true;
        if (_botaoAR != null) _botaoAR.SetActive(false); // depois de começar não troca (não dá para fugir de uma luta perdida)
        _jogador.podeLutar = true;
        _inimigo.podeLutar = true;
        if (EhRaid) StartCoroutine(RelogioRaid());
        if (EhPvp) StartCoroutine(RelogioPvp());

        // Trava a arena do AR (não deixa mais mover/escalar).
        var arena = FindFirstObjectByType<NavMeshHowTo>();
        if (arena != null) arena.TravarArena();
    }

    private void AcharHuds()
    {
        // Usa a HUD da cena (BattleSystem.playerHud/enemyHud), se existir.
        var sistema = FindFirstObjectByType<BattleSystem>();
        if (sistema == null) return;
        _hudJogador = Campo<BattleHud>(sistema, "playerHud");
        _hudInimigo = Campo<BattleHud>(sistema, "enemyHud");
        _barraJogador = _hudJogador != null ? Campo<HPBar>(_hudJogador, "hpBar") : null;
        _barraInimigo = _hudInimigo != null ? Campo<HPBar>(_hudInimigo, "hpBar") : null;
    }

    /// <summary>
    /// Na arena 3D, a Battle_Scene ainda tem o BattleSystem antigo (por turnos), com HUD e botões "Battle"/"Back"
    /// preenchidos com dados de teste: desliga tudo isso e usa só a HudBatalha.
    /// </summary>
    private void DesligarSistemaAntigo()
    {
        foreach (var sistema in FindObjectsByType<BattleSystem>(FindObjectsSortMode.None))
        {
            sistema.enabled = false;
            foreach (var c in sistema.GetComponentsInChildren<Canvas>(true))
                if (c.isRootCanvas) c.gameObject.SetActive(false);
        }
        foreach (var hud in FindObjectsByType<BattleHud>(FindObjectsSortMode.None))
        {
            var raiz = hud.GetComponentInParent<Canvas>()?.rootCanvas;
            if (raiz != null && raiz != _canvas) raiz.gameObject.SetActive(false);
        }
    }

    private static T Campo<T>(object alvo, string nome) where T : class =>
        alvo.GetType().GetField(nome, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(alvo) as T;

    private void Terminar(bool venceu)
    {
        if (_terminou) return;
        _terminou = true;
        if (_jogador != null) _jogador.podeLutar = false;
        if (_inimigo != null) _inimigo.podeLutar = false;

        var vida = _jogador != null ? _jogador.VidaAtual / (float)Mathf.Max(1, _jogador.VidaMaxima) : 1f;
        if (EhRaid) { StartCoroutine(TerminarRaid(venceu, vida)); return; }
        if (EhPvp) { StartCoroutine(TerminarPvp(venceu)); return; }
        StartCoroutine(MostrarResultado(ResultadoBatalha.Aplicar(_encontro, venceu, vida)));
    }

    // ------------------------------------------------------------ Raid

    private bool EhRaid => _encontro != null && _encontro.Raid != null;
    private bool EhPvp => _encontro != null && _encontro.Pvp != null;

    /// <summary>PvP tem 3 minutos: se ninguém cair, ganha quem tiver mais vida (em %).</summary>
    private IEnumerator RelogioPvp()
    {
        var relogio = Texto(_canvas.transform, "RelogioPvp", 56, Color.white);
        var rt = relogio.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -330f);
        rt.sizeDelta = new Vector2(900f, 100f);
        var nomeOponente = _encontro.Pvp.Nome;
        var fim = Time.time + Pvp.TempoPartida;
        while (!_terminou)
        {
            var resta = Mathf.Max(0f, fim - Time.time);
            relogio.text = $"VS {nomeOponente}   {(int)resta / 60}:{(int)resta % 60:00}";
            if (resta <= 0f)
            {
                var minha = _jogador.VidaAtual / (float)Mathf.Max(1, _jogador.VidaMaxima);
                var dele = _inimigo.VidaAtual / (float)Mathf.Max(1, _inimigo.VidaMaxima);
                Terminar(minha >= dele);
                break;
            }
            yield return null;
        }
        relogio.text = "";
    }

    private IEnumerator TerminarPvp(bool venceu)
    {
        var texto = Pvp.Aplicar(venceu);
        yield return new WaitForSeconds(2.2f);
        _textoGrande.fontSize = 100;
        _textoGrande.text = (venceu ? "YOU WIN!" : "YOU LOSE") + $"\n<size=48>{texto}</size>";
        var b = UIPadrao.Botao(_canvas.transform, "Continue", () =>
        {
            Pvp.AbrirAoVoltar = true; // o mapa reabre a tela de PvP
            VoltarAoMapa();
        }, false, 48f);
        var brt = (RectTransform)b.transform;
        brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0f);
        brt.anchoredPosition = new Vector2(0f, 220f);
        brt.sizeDelta = new Vector2(520f, 140f);
    }

    /// <summary>Tempo da luta contra o chefe: quando acaba, o dano causado até ali conta.</summary>
    private IEnumerator RelogioRaid()
    {
        var relogio = Texto(_canvas.transform, "RelogioRaid", 64, Color.white);
        var rt = relogio.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -330f);
        rt.sizeDelta = new Vector2(700f, 100f);
        var fim = Time.time + Raids.TempoBatalha;
        while (!_terminou)
        {
            var resta = Mathf.Max(0f, fim - Time.time);
            relogio.text = $"RAID  {(int)resta / 60}:{(int)resta % 60:00}";
            relogio.color = resta < 15f ? new Color(1f, 0.4f, 0.4f) : Color.white;
            if (resta <= 0f) { Terminar(false); break; }
            yield return null;
        }
        relogio.text = "";
    }

    /// <summary>Fim da luta de raid: soma o dano na vida compartilhada e mostra o resultado.</summary>
    private IEnumerator TerminarRaid(bool venceu, float vida)
    {
        var raid = _encontro.Raid;
        var dano = Mathf.Max(0, _encontro.RaidHp - (venceu ? 0 : _inimigo != null ? _inimigo.VidaAtual : _encontro.RaidHp));
        var perfil = PerfilJogador.Atual;
        if (_encontro.Parceiro != null) _encontro.Parceiro.vida = Mathf.Clamp01(vida);
        perfil.Salvar();

        EstadoRaid estado = null;
        yield return Raids.RegistrarDano(raid, dano, e => estado = e);
        yield return new WaitForSeconds(2f);

        var derrotado = estado != null && estado.Derrotado;
        _textoGrande.fontSize = 90;
        _textoGrande.text = (derrotado ? "BOSS DEFEATED!" : venceu ? "BOSS DOWN!" : "TIME'S UP!") +
            $"\n<size=60>Damage: {dano}</size>" +
            (estado != null && !derrotado ? $"\n<size=50>Boss HP left: {estado.Hp}/{estado.HpMax}</size>" : "");
        var b = UIPadrao.Botao(_canvas.transform, "Continue", () =>
        {
            Raids.AbrirAoVoltar = raid; // o mapa reabre a tela da raid (para resgatar ou lutar de novo)
            VoltarAoMapa();
        }, false, 48f);
        var brt = (RectTransform)b.transform;
        brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0f);
        brt.anchoredPosition = new Vector2(0f, 220f);
        brt.sizeDelta = new Vector2(520f, 140f);
    }

    /// <summary>Tempo (s) entre o fim da luta e a tela de recompensa (dá para ver o derrotado sumir e o vencedor comemorar).</summary>
    private const float EsperaRecompensa = 3.2f;

    private IEnumerator MostrarResultado(ResultadoBatalha.Resumo r)
    {
        yield return new WaitForSeconds(EsperaRecompensa);
        PreencherResultado(r);
        _painelResultado.SetActive(true);
        // Entra com um "pulo" pequeno.
        var rt = (RectTransform)_painelResultado.transform;
        for (float k = 0; k < 0.22f; k += Time.unscaledDeltaTime)
        {
            var p = k / 0.22f;
            rt.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, 1f - (1f - p) * (1f - p));
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    /// <summary>Câmera atrás e um pouco acima do parceiro, olhando para o meio da luta (o inimigo de frente).</summary>
    private void EnquadrarCamera()
    {
        var cam = Camera.main;
        if (cam == null || _jogador == null || _inimigo == null) return;
        CameraArena.Seguir(cam, _jogador.transform, _inimigo.transform, _altura);
    }

    /// <summary>Botão "AR": leva esta mesma batalha para o AR (só antes de a luta começar).</summary>
    private void MontarBotaoAR()
    {
        var b = UIPadrao.Botao(_canvas.transform, "AR", () =>
        {
            if (_lutaComecou) return;
            TelaCarregamento.Ir(Cenas.BatalhaAR);
        }, false, 44f);
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(40f, -110f);
        rt.sizeDelta = new Vector2(220f, 110f);
        _botaoAR = b.gameObject;
    }

    public void VoltarAoMapa()
    {
        Encontro.Limpar();
        TelaCarregamento.Ir(Cenas.Mapa);
    }

    // ------------------------------------------------------------ Interface (criada por código)

    private void MontarUI()
    {
        var go = new GameObject("UI_Batalha", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        _canvas = go.GetComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 100;
        UIResponsiva.ConfigurarEscala(go.GetComponent<CanvasScaler>(), new Vector2(1080, 1920));

        _textoGrande = Texto(go.transform, "Contagem", 220, Color.white);
        Esticar((RectTransform)_textoGrande.transform, Vector2.zero, Vector2.one);

        MontarPainelRecompensa(go.transform);
        _painelResultado.SetActive(false);

        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.EventSystems.StandaloneInputModule));
    }

    private static TMP_Text Texto(Transform pai, string nome, float tamanho, Color cor)
    {
        var go = new GameObject(nome, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(pai, false);
        var t = go.GetComponent<TextMeshProUGUI>();
        if (EstiloUI.Atual.FonteNegrito != null) t.font = EstiloUI.Atual.FonteNegrito; // Lato, como no resto do jogo
        t.fontSize = tamanho;
        t.color = cor;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
    }

    // ------------------------------------------------------------ Tela de recompensa (padrão do Figma)
    // Painel azul com abas (Resources/UI/Recompensa): Tamer EXP, Digimon EXP e dinheiro em linhas com separadores,
    // os itens em quadros com cantoneiras e o botão OK. Medidas tiradas do Figma num painel de 395 de largura e
    // multiplicadas por F (o painel fica com 900 de largura na tela de 1080).

    private const float F = 900f / 395f;
    private TMP_Text _titulo, _scan, _valorTamer, _valorDigimon, _valorDinheiro, _rotuloItens;
    private RectTransform _areaItens;

    private static Sprite SpriteRecompensa(string nome) => Resources.Load<Sprite>("UI/Recompensa/" + nome);

    /// <summary>Retângulo com origem no canto de cima à esquerda do painel (medidas do Figma).</summary>
    private static RectTransform Ret(Transform pai, string nome, float x, float y, float w, float h)
    {
        var rt = new GameObject(nome, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(pai, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x * F, -y * F);
        rt.sizeDelta = new Vector2(w * F, h * F);
        return rt;
    }

    private static Image Img(RectTransform rt, Sprite sprite, bool proporcao = false)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = proporcao;
        img.raycastTarget = false;
        if (sprite == null) img.color = new Color(1f, 1f, 1f, 0.6f);
        return img;
    }

    private static TMP_Text Rotulo(Transform pai, string nome, float x, float y, float w, string texto, TextAlignmentOptions alinhamento)
    {
        var t = Texto(pai, nome, 20f * F, Color.white);
        var rt = (RectTransform)t.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x * F, -(y - 14f) * F);
        rt.sizeDelta = new Vector2(w * F, 28f * F);
        t.alignment = alinhamento;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.text = texto;
        return t;
    }

    private void MontarPainelRecompensa(Transform canvas)
    {
        // Painel centralizado (395 x 410 no Figma).
        var painel = new GameObject("Resultado", typeof(RectTransform)).GetComponent<RectTransform>();
        painel.SetParent(canvas, false);
        painel.anchorMin = painel.anchorMax = painel.pivot = new Vector2(0.5f, 0.5f);
        painel.sizeDelta = new Vector2(395f * F, 410f * F);
        painel.anchoredPosition = new Vector2(0f, -60f);
        _painelResultado = painel.gameObject;
        // Fundo que bloqueia toques na luta atrás.
        var veu = new GameObject("Veu", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        veu.SetParent(painel, false);
        veu.anchorMin = new Vector2(-2f, -2f);
        veu.anchorMax = new Vector2(3f, 3f);
        veu.offsetMin = veu.offsetMax = Vector2.zero;
        veu.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);

        Img(Ret(painel, "Painel", 0f, 0f, 395f, 410f), SpriteRecompensa("painel"));

        // Título e dados de Scan em cima do painel.
        _titulo = Texto(painel, "Titulo", 90f, Color.white);
        var trt = (RectTransform)_titulo.transform;
        trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 1f);
        trt.pivot = new Vector2(0.5f, 0f);
        trt.anchoredPosition = new Vector2(0f, 90f);
        trt.sizeDelta = new Vector2(1000f, 120f);
        _titulo.outlineWidth = 0.2f;
        _titulo.outlineColor = new Color32(0, 60, 110, 255);
        _scan = Texto(painel, "Scan", 40f, Color.white);
        var srt = (RectTransform)_scan.transform;
        srt.anchorMin = srt.anchorMax = new Vector2(0.5f, 1f);
        srt.pivot = new Vector2(0.5f, 0f);
        srt.anchoredPosition = new Vector2(0f, 20f);
        srt.sizeDelta = new Vector2(1000f, 70f);
        _scan.outlineWidth = 0.2f;
        _scan.outlineColor = new Color32(0, 60, 110, 255);

        // Linhas: rótulo à esquerda, valor à direita, separador embaixo.
        Rotulo(painel, "RotuloTamer", 40f, 77f, 220f, "Acquired Tamer EXP", TextAlignmentOptions.MidlineLeft);
        _valorTamer = Rotulo(painel, "ValorTamer", 200f, 77f, 148f, "", TextAlignmentOptions.MidlineRight);
        Img(Ret(painel, "Separador1", 63f, 96f, 265f, 2f), SpriteRecompensa("separador"));
        Rotulo(painel, "RotuloDigimon", 40f, 117f, 220f, "Partner Growth", TextAlignmentOptions.MidlineLeft);
        _valorDigimon = Rotulo(painel, "ValorDigimon", 200f, 117f, 148f, "", TextAlignmentOptions.MidlineRight);
        Img(Ret(painel, "Separador2", 63f, 137f, 265f, 2f), SpriteRecompensa("separador"));
        Rotulo(painel, "RotuloDinheiro", 40f, 159f, 220f, "Acquired Money", TextAlignmentOptions.MidlineLeft);
        _valorDinheiro = Rotulo(painel, "ValorDinheiro", 200f, 159f, 148f, "", TextAlignmentOptions.MidlineRight);
        Img(Ret(painel, "Separador3", 63f, 182f, 265f, 2f), SpriteRecompensa("separador"));
        _rotuloItens = Rotulo(painel, "RotuloItens", 40f, 206f, 220f, "Acquired Itens", TextAlignmentOptions.MidlineLeft);
        _areaItens = Ret(painel, "Itens", 0f, 0f, 395f, 410f);

        // Botão OK.
        var ok = Ret(painel, "OK", 123f, 325f, 148f, 50f);
        var okImg = Img(ok, SpriteRecompensa("botao_ok"), true);
        okImg.raycastTarget = true;
        ok.gameObject.AddComponent<Button>().onClick.AddListener(VoltarAoMapa);
        if (okImg.sprite == null) Rotulo(ok, "Rotulo", 0f, 25f, 148f, "OK", TextAlignmentOptions.Center);
    }

    /// <summary>Coloca os valores da batalha no painel.</summary>
    private void PreencherResultado(ResultadoBatalha.Resumo r)
    {
        _titulo.text = r.Venceu ? "VICTORY!" : "DEFEAT";
        _scan.text = r.Venceu ? "" : $"{r.NomeInimigo} fled."; // os dados de Scan aparecem numa tela própria ao voltar ao mapa (TelaScanBatalha)
        // Subir de nível não aparece aqui: o mapa avisa (Tamer: TelaLevelUp; parceiro: TelaNivelParceiro).
        _valorTamer.text = $"{r.XpJogador} EXP";
        _valorDigimon.text = r.GanhosCurtos; // status que subiram na luta
        _valorDigimon.enableAutoSizing = true;
        _valorDigimon.fontSizeMax = _valorDigimon.fontSize;
        _valorDigimon.fontSizeMin = _valorDigimon.fontSize * 0.5f;
        _valorDinheiro.text = $"{r.Bits} BIT";

        foreach (Transform filho in _areaItens) Destroy(filho.gameObject);
        // Itens iguais juntos (2x, 3x...).
        var contagem = new System.Collections.Generic.List<(string id, int n)>();
        foreach (var id in r.Itens)
        {
            var i = contagem.FindIndex(c => c.id == id);
            if (i >= 0) contagem[i] = (id, contagem[i].n + 1); else contagem.Add((id, 1));
        }
        // Os dados de Scan entram como mais um quadro: a imagem do Digimon enfrentado (como no Storage) e a porcentagem.
        var temScan = r.FichaInimigo != null;
        _rotuloItens.gameObject.SetActive(contagem.Count > 0 || temScan);
        var quadros = Mathf.Min(contagem.Count, temScan ? 3 : 4);
        if (temScan)
        {
            var x = 40f + quadros * 76f;
            var quadro = Ret(_areaItens, "Scan_" + r.NomeInimigo, x, 225f, 50f, 50f);
            // Fundo na cor do elemento do Digimon, igual às células do Storage.
            var fundoScan = quadro.gameObject.AddComponent<Image>();
            fundoScan.color = TelaStorage.CorDoAtributo(r.FichaInimigo);
            fundoScan.raycastTarget = false;
            if (SpritesDigimon.Tem(r.FichaInimigo))
            {
                // Sprite pixel art animada (como no Storage), com uma folguinha nas bordas do quadro.
                var sprite = new GameObject("Digimon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                sprite.rectTransform.SetParent(quadro, false);
                Esticar(sprite.rectTransform, new Vector2(0.08f, 0.04f), new Vector2(0.92f, 0.88f));
                sprite.raycastTarget = false;
                SpritesDigimon.Mostrar(sprite, r.FichaInimigo);
            }
            else
            {
                var foto = new GameObject("Digimon", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                foto.rectTransform.SetParent(quadro, false);
                Esticar(foto.rectTransform, Vector2.zero, Vector2.one);
                foto.texture = RetratoDigimon.Obter(r.FichaInimigo, 256);
                foto.raycastTarget = false;
            }
            Cantoneiras(x);
            var porcentagem = Rotulo(_areaItens, "Porcentagem", x + 52f, 252f, 60f, $"{r.ScanDepois}%", TextAlignmentOptions.MidlineLeft);
            if (r.ScanCompleto) porcentagem.color = new Color(1f, 0.88f, 0.4f);
        }
        for (var i = 0; i < quadros; i++)
        {
            var x = 40f + i * 76f;
            var quadro = Ret(_areaItens, "Item_" + contagem[i].id, x, 225f, 50f, 50f);
            TelaBag.IconeRecortado(quadro, contagem[i].id); // fundo na cor do tipo de item + ícone centralizado
            Cantoneiras(x);
            Rotulo(_areaItens, "Quantidade", x + 52f, 252f, 30f, contagem[i].n + "x", TextAlignmentOptions.MidlineLeft);
        }
    }

    /// <summary>Cantoneiras brancas um pouco para fora do quadro de um item (quadro em x, de 50 x 50).</summary>
    private void Cantoneiras(float x)
    {
        Img(Ret(_areaItens, "CantoEC", x - 3f, 222f, 17f, 15f), SpriteRecompensa("canto_esq_cima"));
        Img(Ret(_areaItens, "CantoDC", x + 36f, 222f, 17f, 15f), SpriteRecompensa("canto_dir_cima"));
        Img(Ret(_areaItens, "CantoEB", x - 3f, 263f, 17f, 15f), SpriteRecompensa("canto_esq_baixo"));
        Img(Ret(_areaItens, "CantoDB", x + 36f, 263f, 17f, 15f), SpriteRecompensa("canto_dir_baixo"));
    }

    private static void Esticar(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
