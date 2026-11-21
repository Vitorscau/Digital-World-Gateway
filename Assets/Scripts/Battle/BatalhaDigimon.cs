using System.Collections;
using System.Collections.Generic;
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

    public const string MusicaBatalha = "Musica/battle_theme";

    private IEnumerator Start()
    {
        _encontro = Encontro.Atual ?? Encontro.Teste();
        if (_encontro.FichaParceiro == null || _encontro.FichaInimigo == null)
        {
            Debug.LogError("[Batalha] Falta a ficha do parceiro ou do inimigo em Resources/Digimons.");
            yield break;
        }
        // Tema de batalha (Digimon Battle-theme remix).
        Sons.Musica(MusicaBatalha);

        MontarUI();
        if (_semAR) DesligarSistemaAntigo();
        else AcharHuds();

        CrescimentoDigimon.IniciarBatalha();
        var parceiro = _encontro.Parceiro != null ? new Digimon(_encontro.Parceiro) : new Digimon(_encontro.FichaParceiro, 5);
        var selvagem = EhPvp ? new Digimon(_encontro.Pvp.Digimon)
            : EhRaid ? new Digimon(_encontro.FichaInimigo, Mathf.Max(1, _encontro.NivelInimigo))
            : Digimon.Selvagem(_encontro.FichaInimigo, Mathf.Max(1, _encontro.NivelInimigo)); // no começo do jogo, mais fraco que o parceiro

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
        // Bandage, disquetes e discos ativados na Bag (no duelo não: o anfitrião não sabe os itens do amigo, e fica justo).
        // (Raid ao vivo: só o anfitrião, que simula; nos outros celulares o parceiro só repete.)
        if (!EhDuelo && !(RaidAoVivo && !_encontro.RaidAnfitriao)) Itens.AplicarNaBatalha(PerfilJogador.Atual, _jogador);
        if (EhRaid)
        {
            _inimigo.DefinirVida(_encontro.RaidHp, _encontro.RaidHp); // cada tentativa começa com o chefe cheio
            // Chefe grande e pesado: demora mais para atacar e anda mais devagar.
            _inimigo.MultIntervalo = 2.6f;
            _inimigo.MultVelocidade = 0.4f;
            _inimigo.Chefe = true; // não foge nem sai andando da arena
        }
        if (EhPvp)
        {
            // PvP começa com os dois de vida cheia (e não gasta a vida do parceiro).
            _jogador.DefinirVida(_jogador.VidaMaxima, _jogador.VidaMaxima);
            _inimigo.DefinirVida(_inimigo.VidaMaxima, _inimigo.VidaMaxima);
        }
        if (EhDuelo)
        {
            // Duelo ao vivo: o anfitrião simula a luta e grava; o convidado só repete (os dois Digimon em espelho).
            Duelos.Escutar(_encontro.Duelo, _encontro.Pvp.Uid);
            if (!_encontro.DueloAnfitriao)
            {
                _jogador.PrepararEspelho();
                _inimigo.PrepararEspelho();
                _reprodutor = ReprodutorDuelo.Criar(_encontro.Duelo, _inimigo, _jogador, _pontoJogador, _pontoInimigo);
                _reprodutor.AoTerminar = r => StartCoroutine(TerminarDuelo(-r, null)); // o resultado vem do ponto de vista do anfitrião
            }
        }
        if (EhRaid && _encontro.Aliados.Count > 0)
        {
            // Raid ao vivo: o anfitrião simula e grava; os outros montam o mesmo grupo e só repetem.
            if (RaidAoVivo && !_encontro.RaidAnfitriao) yield return PrepararConvidadoRaid();
            else CriarAliados();
            if (RaidAoVivo && _encontro.RaidAnfitriao) yield return AbrirLutaRaid();
        }
        // Em grupo, só perde quando todos caem. (Convidado do duelo: o fim vem do anfitrião.)
        _jogador.Derrotado += _ => { if (!EhConvidado && !_aliados.Exists(a => a != null && a.Vivo)) Terminar(false); };
        _inimigo.Derrotado += _ => { if (!EhConvidado) Terminar(true); };

        // Sem HUD na cena (arena 3D): monta a do Figma, com HP e MP.
        if (_hudJogador == null && _hudInimigo == null) HudBatalha.Criar(_canvas.transform, _jogador, _inimigo);
        if (_semAR)
        {
            EnquadrarCamera();
            if (!EhRaid && !EhPvp) MontarBotaoAR();
        }

        // Primeira batalha: o Jijimon explica como funciona (só uma vez).
        yield return Tutoriais.MostrarEEsperar("batalha");

        // Duelo: só começa quando os dois estão na arena. O convidado espera mais um pouco (folga para os dados).
        if (EhDuelo)
        {
            yield return EsperarAdversario();
            if (_terminou) yield break;
            if (EhConvidado)
            {
                _textoGrande.fontSize = 60;
                _textoGrande.text = "Connecting...";
                yield return new WaitForSecondsRealtime(DueloRede.Atraso);
                _textoGrande.fontSize = 220;
            }
        }
        // Raid ao vivo: o anfitrião espera o grupo chegar na arena; os outros esperam a luta dele começar.
        if (RaidAoVivo)
        {
            yield return EsperarGrupoRaid();
            if (_terminou) yield break;
        }

        // Contagem regressiva (dá tempo de trocar para o AR).
        foreach (var t in new[] { "3", "2", "1", "FIGHT!" })
        {
            _textoGrande.text = t;
            yield return new WaitForSeconds(t == "FIGHT!" ? 0.6f : 0.8f);
        }
        _textoGrande.text = "";
        _lutaComecou = true;
        if (_botaoAR != null) _botaoAR.SetActive(false); // depois de começar não troca (não dá para fugir de uma luta perdida)
        if (EhConvidado) _reprodutor.Comecar(); // convidado: a IA fica desligada, a luta vem do anfitrião
        else
        {
            _jogador.podeLutar = true;
            _inimigo.podeLutar = true;
        }
        if (EhDuelo && _encontro.DueloAnfitriao)
            DueloRede.ComecarGravacao(_encontro.Duelo, _jogador, _inimigo, _pontoJogador, _pontoInimigo);
        if (RaidAoVivo && _encontro.RaidAnfitriao)
        {
            DueloRede.ComecarGravacao(RaidRede.Quadros(_encontro.RaidLuta), _rede, _pontoJogador, _pontoInimigo);
            _gravandoRaid = true;
        }
        if (!EhConvidado) foreach (var a in _aliados) if (a != null) a.podeLutar = true;
        if (EhRaid) StartCoroutine(RelogioRaid());
        if (RaidAoVivo && EhConvidado) StartCoroutine(VigiarHostRaid());
        if (EhPvp) StartCoroutine(RelogioPvp());
        if (EhDuelo) StartCoroutine(VigiarDuelo());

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
        foreach (var a in _aliados) if (a != null) a.podeLutar = false;
        // Música baixa no fim (e um gemido na derrota).
        Sons.PararMusica(2.5f);
        if (!venceu) Sons.Tocar("Sons/Comum/sympathypains", 0.7f);

        var vida = _jogador != null ? _jogador.VidaAtual / (float)Mathf.Max(1, _jogador.VidaMaxima) : 1f;
        if (EhRaid) { StartCoroutine(TerminarRaid(venceu, vida)); return; }
        if (EhDuelo) { StartCoroutine(TerminarDuelo(venceu ? 1 : -1, null)); return; }
        if (EhPvp) { StartCoroutine(TerminarPvp(venceu)); return; }
        StartCoroutine(MostrarResultado(ResultadoBatalha.Aplicar(_encontro, venceu, vida)));
    }

    // ------------------------------------------------------------ Raid

    private readonly List<CriaturaArena> _aliados = new List<CriaturaArena>();
    private readonly List<string> _nomesAliados = new List<string>();
    private int _meuDano;
    private TMP_Text _textoAliados;

    /// <summary>
    /// Raid em grupo: os parceiros dos outros Tamers da sala entram na arena ao lado do seu (lutando sozinhos, pela IA)
    /// e o chefe vai trocando de alvo entre todos.
    /// </summary>
    private void CriarAliados()
    {
        var frente = _pontoInimigo.position - _pontoJogador.position;
        frente.y = 0f;
        frente = frente.sqrMagnitude > 1e-6f ? frente.normalized : _pontoJogador.forward;
        var lado = Vector3.Cross(Vector3.up, frente);
        for (var i = 0; i < _encontro.Aliados.Count; i++)
        {
            var m = _encontro.Aliados[i];
            var ficha = CatalogoDigimon.Buscar(m.Especie);
            if (ficha == null) continue;
            var fileira = i / 2 + 1;
            var sinal = i % 2 == 0 ? 1f : -1f;
            var pos = _pontoJogador.position + lado * sinal * fileira * _altura * 1.4f - frente * _altura * 0.35f * fileira;
            var ponto = new GameObject("PontoAliado" + i).transform;
            ponto.SetPositionAndRotation(pos, _pontoJogador.rotation);
            ponto.SetParent(_pontoJogador.parent, true);
            DigimonVisual.FracaoPorTamanho(ficha, _encontro.FichaInimigo, out var fa, out _);
            var c = DigimonVisual.Criar(ficha, null, ponto, _altura * Mathf.Min(fa, 0.7f), _pai, _altura);
            if (c == null) continue;
            c.transform.LookAt(new Vector3(_inimigo.transform.position.x, c.transform.position.y, _inimigo.transform.position.z));
            c.Configurar(new Digimon(m.ComoDigimon()), _inimigo, null);
            c.Derrotado += _ => { if (!EhConvidado && (_jogador == null || !_jogador.Vivo) && !_aliados.Exists(a => a != null && a.Vivo)) Terminar(false); };
            _aliados.Add(c);
            _uidsAliados.Add(m.Uid);
            _nomesAliados.Add(string.IsNullOrEmpty(m.Nome) ? "Tamer" : m.Nome);
        }
        if (_aliados.Count == 0) return;
        // O chefe ataca qualquer um do grupo que ainda estiver de pé.
        _inimigo.ProximoAlvo = () =>
        {
            var vivos = new List<CriaturaArena>();
            if (_jogador != null && _jogador.Vivo) vivos.Add(_jogador);
            foreach (var a in _aliados) if (a != null && a.Vivo) vivos.Add(a);
            return vivos.Count > 0 ? vivos[Random.Range(0, vivos.Count)] : null;
        };
        _jogador.CausouDano += d => _meuDano += d;
        if (!EhConvidado) StartCoroutine(ChefeTrocaDeAlvo()); // raid ao vivo: a troca de alvo vem do anfitrião
        _textoAliados = Texto(_canvas.transform, "Aliados", 34, Color.white);
        var rt = _textoAliados.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(30f, -430f);
        rt.sizeDelta = new Vector2(620f, 400f);
        _textoAliados.alignment = TextAlignmentOptions.TopLeft;
        _textoAliados.outlineWidth = 0.25f; // dá para ler em cima da arena
        _textoAliados.outlineColor = new Color(0f, 0f, 0f, 0.9f);
        StartCoroutine(AtualizarAliados());
    }

    /// <summary>De tempos em tempos o chefe escolhe outro alvo do grupo.</summary>
    private IEnumerator ChefeTrocaDeAlvo()
    {
        while (!_terminou)
        {
            yield return new WaitForSeconds(Random.Range(4f, 7f));
            if (_terminou || _inimigo == null || !_inimigo.Vivo || !_lutaComecou) continue;
            _inimigo.MudarAlvo(_inimigo.ProximoAlvo?.Invoke());
        }
    }

    /// <summary>Lista dos aliados com a vida de cada um (canto de cima à esquerda).</summary>
    private IEnumerator AtualizarAliados()
    {
        while (_textoAliados != null)
        {
            var sb = new System.Text.StringBuilder("<b>Raid party</b>\n");
            for (var i = 0; i < _aliados.Count; i++)
            {
                var a = _aliados[i];
                if (a == null) continue;
                var pct = Mathf.RoundToInt(100f * a.VidaAtual / Mathf.Max(1, a.VidaMaxima));
                var nome = a.Dados != null ? a.Dados.Base.Name.Trim() : "";
                sb.Append(a.Vivo ? "" : "<alpha=#77>").Append(_nomesAliados[i]).Append(" · ").Append(nome)
                  .Append(a.Vivo ? $"  {pct}%" : "  down").Append("<alpha=#FF>\n");
            }
            _textoAliados.text = sb.ToString();
            yield return new WaitForSeconds(0.3f);
        }
    }

    // ------------------------------------------------------------ Raid ao vivo (o anfitrião simula, os outros repetem)

    private readonly List<string> _uidsAliados = new List<string>();
    /// <summary>Os Digimon na ordem da gravação: 0 = chefe, depois o grupo (null = não existe neste celular).</summary>
    private readonly List<CriaturaArena> _rede = new List<CriaturaArena>();
    private int[] _danoRede;
    private bool _gravandoRaid, _convidadoRaid;
    private string _motivoRaid;

    /// <summary>Raid em grupo com a mesma luta em todos os celulares.</summary>
    private bool RaidAoVivo => EhRaid && !string.IsNullOrEmpty(_encontro.RaidLuta) && Rede.Online;

    /// <summary>Monta <see cref="_rede"/>: o chefe e o grupo na ordem da escalação.</summary>
    private void MontarRede(IEnumerable<string> uidsGrupo)
    {
        _rede.Clear();
        _rede.Add(_inimigo);
        foreach (var uid in uidsGrupo)
        {
            if (uid == Rede.Uid) { _rede.Add(_jogador); continue; }
            var i = _uidsAliados.IndexOf(uid);
            _rede.Add(i >= 0 ? _aliados[i] : null);
        }
    }

    /// <summary>Anfitrião: grava a escalação (eu primeiro, depois os outros) e conta o dano de cada um.</summary>
    private IEnumerator AbrirLutaRaid()
    {
        var grupo = new List<Raids.MembroSala> { Raids.EuNaSala() };
        grupo.AddRange(_encontro.Aliados);
        MontarRede(grupo.ConvertAll(m => m.Uid));
        string erro = null;
        yield return RaidRede.Abrir(_encontro.RaidLuta, _encontro.RaidHp, grupo, e => erro = e);
        if (erro != null)
        {
            _encontro.RaidLuta = null; // sem conexão: luta só aqui (os outros lutam cada um no seu)
            yield break;
        }
        _danoRede = new int[_rede.Count];
        for (var i = 0; i < _rede.Count; i++)
        {
            var k = i;
            if (_rede[i] != null && i > 0) _rede[i].CausouDano += d => _danoRede[k] += d;
        }
    }

    /// <summary>
    /// Os outros: lê a escalação do anfitrião, monta o mesmo grupo e deixa todos em modo espelho. Se o anfitrião
    /// não abrir a luta, cada um luta no próprio celular (com o grupo pela IA, como antes).
    /// </summary>
    private IEnumerator PrepararConvidadoRaid()
    {
        _textoGrande.fontSize = 60;
        _textoGrande.text = "Connecting to the raid...";
        RaidRede.Escalacao esc = null;
        yield return RaidRede.EsperarLuta(_encontro.RaidLuta, RaidRede.EsperaLuta, e => esc = e);
        _textoGrande.text = "";
        _textoGrande.fontSize = 220;
        if (esc == null || !esc.Grupo.Exists(m => m.Uid == Rede.Uid))
        {
            _encontro.RaidLuta = null;
            AvisoNaTela.Mostrar("Couldn't reach the raid host. Your party fights on this phone only.");
            CriarAliados();
            yield break;
        }
        _convidadoRaid = true;
        _encontro.Aliados.Clear();
        _encontro.Aliados.AddRange(esc.Grupo.FindAll(m => m.Uid != Rede.Uid));
        _encontro.RaidHp = esc.Hp;
        _inimigo.DefinirVida(esc.Hp, esc.Hp);
        CriarAliados();
        MontarRede(esc.Grupo.ConvertAll(m => m.Uid));
        foreach (var c in _rede) if (c != null) c.PrepararEspelho();
        // O chefe começa mirando o mesmo Digimon que no anfitrião (o parceiro dele).
        if (_rede.Count > 1 && _rede[1] != null) _inimigo.MudarAlvo(_rede[1]);
        _reprodutor = ReprodutorDuelo.Criar(RaidRede.Quadros(_encontro.RaidLuta), _rede, _pontoJogador, _pontoInimigo, false);
        _reprodutor.AoTerminar = FimRaidDoAnfitriao;
        RaidRede.Pronto(_encontro.RaidLuta);
    }

    /// <summary>Anfitrião: espera o grupo chegar. Os outros: esperam a luta do anfitrião começar.</summary>
    private IEnumerator EsperarGrupoRaid()
    {
        _textoGrande.fontSize = 60;
        if (_encontro.RaidAnfitriao)
        {
            _textoGrande.text = "Waiting for your party...";
            var uids = _encontro.Aliados.ConvertAll(m => m.Uid);
            yield return RaidRede.EsperarProntos(_encontro.RaidLuta, uids, RaidRede.EsperaGrupo,
                (n, total) => _textoGrande.text = $"Waiting for your party... {n}/{total}");
        }
        else if (EhConvidado)
        {
            _textoGrande.text = "Waiting for the host...";
            var t0 = Time.realtimeSinceStartup;
            while (!_reprodutor.TemDados && Time.realtimeSinceStartup - t0 < RaidRede.EsperaLuta) yield return null;
            if (!_reprodutor.TemDados)
            {
                _motivoRaid = "The raid host didn't start the fight.";
                Terminar(false);
            }
        }
        _textoGrande.text = "";
        _textoGrande.fontSize = 220;
    }

    /// <summary>Os outros: sem dados do anfitrião por muito tempo, a luta acaba (dá para tentar de novo).</summary>
    private IEnumerator VigiarHostRaid()
    {
        while (!_terminou)
        {
            if (_reprodutor.SemDados > RaidRede.LimiteSemDados)
            {
                _motivoRaid = "Lost connection to the raid host.";
                Terminar(false);
                yield break;
            }
            yield return new WaitForSecondsRealtime(0.5f);
        }
    }

    /// <summary>Os outros: o fim chegou do anfitrião ("F;resultado;dano de cada um").</summary>
    private void FimRaidDoAnfitriao(int resultado)
    {
        var c = _reprodutor.DadosFim;
        var i = _rede.IndexOf(_jogador);
        if (c != null && c.Length > 3 && i >= 0)
        {
            var danos = c[3].Split(',');
            if (i < danos.Length) int.TryParse(danos[i], out _meuDano);
        }
        _tempoAcabou = resultado == 0;
        Terminar(resultado > 0);
    }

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
        var inicioReal = Time.realtimeSinceStartup;
        while (!_terminou)
        {
            // Duelo: o relógio corre em tempo real (o mesmo da gravação); o convidado mostra o tempo que está tocando.
            var resta = EhConvidado ? Mathf.Max(0f, Pvp.TempoPartida - _reprodutor.Tempo)
                : EhDuelo ? Mathf.Max(0f, Pvp.TempoPartida - (Time.realtimeSinceStartup - inicioReal))
                : Mathf.Max(0f, fim - Time.time);
            relogio.text = $"{(EhDuelo ? "DUEL" : "VS")} {nomeOponente}   {(int)resta / 60}:{(int)resta % 60:00}";
            if (EhConvidado) { yield return null; continue; } // o fim vem do anfitrião
            if (resta <= 0f)
            {
                var minha = _jogador.VidaAtual / (float)Mathf.Max(1, _jogador.VidaMaxima);
                var dele = _inimigo.VidaAtual / (float)Mathf.Max(1, _inimigo.VidaMaxima);
                if (EhDuelo)
                {
                    // Anfitrião decide (vida igual = empate) e manda o fim para o amigo.
                    Terminar(minha > dele ? 1 : minha < dele ? -1 : 0, "Time up!");
                    break;
                }
                Terminar(minha >= dele);
                break;
            }
            yield return null;
        }
        relogio.text = "";
    }

    // ------------------------------------------------------------ Duelo ao vivo (amigos)

    private bool EhDuelo => _encontro != null && !string.IsNullOrEmpty(_encontro.Duelo);

    /// <summary>Convidado do duelo ou da raid ao vivo: não simula nada, só toca o que o anfitrião manda.</summary>
    private bool EhConvidado => (EhDuelo && !_encontro.DueloAnfitriao && _reprodutor != null) || _convidadoRaid;

    private ReprodutorDuelo _reprodutor;
    private bool _desistencia;

    /// <summary>Avisa que está pronto e espera o amigo chegar na arena (até 45 s).</summary>
    private IEnumerator EsperarAdversario()
    {
        var nome = _encontro.Pvp.Nome;
        var t0 = Time.realtimeSinceStartup;
        var proximo = 0f;
        while (!Duelos.ProntoDele)
        {
            if (Time.realtimeSinceStartup > proximo)
            {
                proximo = Time.realtimeSinceStartup + 2f;
                Duelos.Publicar(_encontro.Duelo, true);
            }
            _textoGrande.fontSize = 60;
            _textoGrande.text = $"Waiting for {nome}...";
            if (Time.realtimeSinceStartup - t0 > 45f)
            {
                _terminou = true;
                Duelos.Parar();
                _textoGrande.text = $"{nome} didn't connect.";
                BotaoContinuar();
                yield break;
            }
            yield return null;
        }
        Duelos.Publicar(_encontro.Duelo, true);
        _textoGrande.fontSize = 220; // volta ao tamanho da contagem
        _textoGrande.text = "";
    }

    /// <summary>
    /// Durante o duelo: manda o sinal de vida a cada 2 s e vê se o amigo sumiu (anfitrião: sem sinal do convidado;
    /// convidado: sem blocos novos do anfitrião). Sumiu por mais de <see cref="Duelos.LimiteSemResposta"/> s: vitória.
    /// </summary>
    private IEnumerator VigiarDuelo()
    {
        var proximoSinal = 0f;
        while (!_terminou)
        {
            if (Time.realtimeSinceStartup > proximoSinal)
            {
                proximoSinal = Time.realtimeSinceStartup + 2f;
                Duelos.Publicar(_encontro.Duelo, true);
            }
            var sumiu = EhConvidado
                ? _reprodutor.SemDados > Duelos.LimiteSemResposta
                : Duelos.RecebidoEm > 0f && Time.realtimeSinceStartup - Duelos.RecebidoEm > Duelos.LimiteSemResposta;
            if (sumiu)
            {
                _desistencia = true;
                if (EhConvidado) StartCoroutine(TerminarDuelo(1, null));
                else Terminar(1, null);
                yield break;
            }
            yield return new WaitForSecondsRealtime(0.25f);
        }
    }

    private void Update()
    {
        // Anfitrião (duelo ou raid ao vivo): grava e manda os quadros (até o fim ser mandado; no convidado não faz nada).
        if (EhDuelo || _gravandoRaid) DueloRede.Tick();
    }

    /// <summary>Fim do duelo no anfitrião (1 = venci, -1 = perdi, 0 = empate): para a luta e manda o fim para o amigo.</summary>
    private void Terminar(int resultado, string obs)
    {
        if (_terminou) return;
        _terminou = true;
        if (_jogador != null) _jogador.podeLutar = false;
        if (_inimigo != null) _inimigo.podeLutar = false;
        StartCoroutine(TerminarDuelo(resultado, obs));
    }

    /// <summary>Resultado do duelo (1 = venci, -1 = perdi, 0 = empate). Amistoso: sem pontos nem prêmios.</summary>
    private IEnumerator TerminarDuelo(int resultado, string obs)
    {
        _terminou = true;
        if (obs == "Time up!") { _textoGrande.fontSize = 60; _textoGrande.text = obs; }
        if (_encontro.DueloAnfitriao)
        {
            // Continua gravando um pouco (o golpe final, a queda) e só então manda o fim: o convidado vê tudo igual.
            yield return new WaitForSecondsRealtime(1.5f);
            DueloRede.Fim(resultado);
        }
        DueloRede.Parar();
        if (_reprodutor != null) _reprodutor.Parar();
        Duelos.Parar();
        var p = PerfilJogador.Atual;
        if (resultado > 0) p.duelosVencidos++;
        else if (resultado < 0) p.duelosPerdidos++;
        p.Salvar();
        if (_desistencia) obs = $"{_encontro.Pvp.Nome} left the duel";
        yield return new WaitForSeconds(_encontro.DueloAnfitriao ? 0.7f : 2.2f);
        _textoGrande.fontSize = 100;
        var titulo = resultado > 0 ? "YOU WIN!" : resultado < 0 ? "YOU LOSE" : "DRAW";
        _textoGrande.text = titulo + $"\n<size=48>Duel vs {_encontro.Pvp.Nome}" + (obs != null ? $"\n{obs}" : "") +
                            $"\nDuels: {p.duelosVencidos}W / {p.duelosPerdidos}L</size>";
        BotaoContinuar();
    }

    private void BotaoContinuar()
    {
        var b = UIPadrao.Botao(_canvas.transform, "Continue", () =>
        {
            Duelos.Parar();
            Duelos.AbrirAmigosAoVoltar = true; // o mapa reabre a tela de amigos
            VoltarAoMapa();
        }, false, 48f);
        var brt = (RectTransform)b.transform;
        brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0f);
        brt.anchoredPosition = new Vector2(0f, 220f);
        brt.sizeDelta = new Vector2(520f, 140f);
    }

    private void OnDestroy()
    {
        if (_gravandoRaid) DueloRede.Parar();
        if (!EhDuelo) return;
        Duelos.Parar();
        DueloRede.Parar();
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
            // Raid ao vivo (convidado): mostra o tempo da luta que está tocando; o fim vem do anfitrião.
            var resta = EhConvidado ? Mathf.Max(0f, Raids.TempoBatalha - _reprodutor.Tempo) : Mathf.Max(0f, fim - Time.time);
            relogio.text = $"RAID  {(int)resta / 60}:{(int)resta % 60:00}";
            relogio.color = resta < 15f ? new Color(1f, 0.4f, 0.4f) : Color.white;
            if (resta <= 0f && !EhConvidado) { _tempoAcabou = true; Terminar(false); break; }
            yield return null;
        }
        relogio.text = "";
    }

    private bool _tempoAcabou;

    /// <summary>
    /// Fim da luta de raid. Venceu: a recompensa entra na hora (o popup aparece no mapa). Perdeu ou acabou o tempo:
    /// volta para a tela da raid para tentar de novo (sem gastar outro passe).
    /// </summary>
    private IEnumerator TerminarRaid(bool venceu, float vida)
    {
        var raid = _encontro.Raid;
        if (_gravandoRaid)
        {
            // Anfitrião: grava mais um pouco (o golpe final, a queda) e manda o fim com o dano de cada um.
            yield return new WaitForSecondsRealtime(1.5f);
            DueloRede.Fim(venceu ? 1 : _tempoAcabou ? 0 : -1, _danoRede != null ? string.Join(",", _danoRede) : null);
            DueloRede.Parar();
            _gravandoRaid = false;
        }
        if (_reprodutor != null) _reprodutor.Parar();
        // Em grupo, conta só o dano do próprio parceiro.
        var dano = _aliados.Count > 0 ? _meuDano
            : Mathf.Max(0, _encontro.RaidHp - (venceu ? 0 : _inimigo != null ? _inimigo.VidaAtual : _encontro.RaidHp));
        var perfil = PerfilJogador.Atual;
        if (_encontro.Parceiro != null) _encontro.Parceiro.vida = Mathf.Clamp01(vida);
        if (venceu) Raids.Resgatar(raid); // já salva o perfil
        else perfil.Salvar();
        yield return new WaitForSeconds(2f);

        var hpResta = _inimigo != null ? _inimigo.VidaAtual : 0;
        _textoGrande.fontSize = 90;
        _textoGrande.text = venceu
            ? $"BOSS DEFEATED!\n<size=60>Damage: {dano}</size>\n<size=50>Rewards received!</size>"
            : (_motivoRaid != null ? $"DISCONNECTED\n<size=44>{_motivoRaid}</size>" : _tempoAcabou ? "TIME'S UP!" : "DEFEATED!") +
              $"\n<size=60>Damage: {dano}</size>\n<size=50>Boss HP left: {hpResta}/{_encontro.RaidHp}</size>" +
              (raid.Ativa ? "\n<size=44>Try again from the Raid tab (no pass needed)</size>" : "");
        var b = UIPadrao.Botao(_canvas.transform, "Continue", () =>
        {
            if (!venceu && raid.Ativa) Raids.AbrirAoVoltar = raid; // o mapa reabre a raid para tentar de novo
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
    private TMP_Text _tituloJanela; // tema Windows 95: "Victory!" / "Defeat" na barra de título

    private static Sprite SpriteRecompensa(string nome) =>
        TemaUI.Win95 && nome == "separador" ? Win95UI.Linha : Resources.Load<Sprite>("UI/Recompensa/" + nome);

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

        if (TemaUI.Win95)
        {
            // Janela com a barra de título ("Victory!" / "Defeat"); textos em preto no cinza.
            var janela = Ret(painel, "Painel", 0f, 0f, 395f, 410f);
            FigmaUI.Janela(janela, "Victory!", VoltarAoMapa, 58f); // X fecha (como o OK)
            foreach (var t in janela.GetComponentsInChildren<TMP_Text>(true))
                if (t.name == "TextoTitulo") _tituloJanela = t;
            painel.gameObject.AddComponent<ContrasteWin95>();
        }
        else Img(Ret(painel, "Painel", 0f, 0f, 395f, 410f), SpriteRecompensa("painel"));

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
        if (TemaUI.Win95)
        {
            // O título vai para a barra da janela; o aviso ("fugiu") fica dentro, acima do OK.
            _titulo.gameObject.SetActive(false);
            _scan.outlineWidth = 0f;
            _scan.fontSize = 34f;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.5f, 0f);
            srt.anchoredPosition = new Vector2(0f, 92f * F);
            srt.sizeDelta = new Vector2(360f * F, 50f);
        }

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
        if (TemaUI.Win95)
        {
            FigmaUI.BotaoWin95(Ret(painel, "OK", 118f, 335f, 160f, 46f), "OK", 40f, VoltarAoMapa);
            return;
        }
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
        if (_tituloJanela != null) _tituloJanela.text = r.Venceu ? "Victory!" : "Defeat";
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
            if (r.ScanCompleto) porcentagem.color = TemaUI.Win95 ? Win95UI.Azul : new Color(1f, 0.88f, 0.4f);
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
        if (TemaUI.Win95)
        {
            // Moldura afundada (inside_04) em volta do quadro, em vez das cantoneiras.
            var m = Ret(_areaItens, "Moldura", x - 3f, 222f, 56f, 56f);
            var img = m.gameObject.AddComponent<Image>();
            img.sprite = Win95UI.MolduraAfundada;
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            return;
        }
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
