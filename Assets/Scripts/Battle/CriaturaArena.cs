using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// Um Digimon lutando sozinho na arena, no estilo Digimon World Championship: o jogador só assiste.
///
/// - Status: HP, MP, Offense, Defense, Speed e Brains (veja <see cref="Digimon"/>).
/// - Uma barra de ação enche com o tempo (mais rápido quem tem mais Speed). Cheia, ele usa uma técnica.
/// - Técnicas físicas são de perto; mágicas são disparos de longe que gastam MP (o MP volta devagar).
/// - Brains decide a qualidade das escolhas: técnica com vantagem de tipo, poupar MP, acabar com o inimigo,
///   ficar na distância certa e se defender quando vê um golpe vindo. Um Digimon pouco esperto age meio ao acaso.
/// - A personalidade dá o estilo: Fighter parte para cima, Defender se defende mais, Brainy prefere magia de longe,
///   Nimble desvia e circula, Durable aguenta golpes sem cambalear, Lively age mais vezes, Builder usa suporte,
///   Searcher acerta mais críticos.
/// - Táticas (quanto mais Brains, mais usa): espera o inimigo baixar a guarda, aproveita quando ele cambaleia,
///   finaliza com a técnica mais barata que resolve, guarda MP para o golpe final, recua quando está mal,
///   esquiva disparos para o lado e dá um passo para trás contra golpes de perto. Os disparos vão em linha reta
///   (mirando onde o alvo vai estar), então dá para escapar deles andando.
/// - Também com Brains: revê o plano enquanto a barra enche; com golpe de perto, espera fora do alcance e só entra
///   pronto; sai do alcance quando o inimigo vai bater e ele não pode responder; ziguezagueia quando um disparo vem;
///   entra na brecha logo depois do ataque do inimigo; contra-ataca depois de defender ou desviar; desvia para
///   dentro da arena (não para a parede).
///
/// Com Configurar(...), usa a ficha do Digimon. Sem ficha, luta com os valores do Inspector.
/// </summary>
public partial class CriaturaArena : MonoBehaviour
{
    [Header("Configurações Básicas")]
    public float velocidadeMovimento = 3f;
    [Tooltip("Distância de um golpe corpo a corpo (unidades do modelo).")]
    public float distanciaParada = 1f;

    [Header("Componentes")]
    public Renderer rendererCriatura;
    public Animator animator;
    public Rigidbody rb;

    [Header("Modelo Visual")]
    public Transform modeloVisual;

    [Header("Animações (triggers do Animator)")]
    public string nomeAnimacaoAtaque = "Attack";
    public string nomeAnimacaoEspecial = "Special";
    [Range(0f, 1f)] public float chanceDeEspecial = 0.2f;
    [Tooltip("Tempo médio entre ações, com Speed igual ao do inimigo.")]
    public float tempoEntreAtaques = 1.6f;

    [Header("Vida (sem ficha)")]
    public int vidaMaxima = 57;
    private int vidaAtual;

    [Header("HUD")]
    public string digimonName = "Digimon";
    public int level = 1;
    public string hpBarName = "Health_Bar_Player";
    private HPBar hpBar;

    [Header("Combate")]
    public CriaturaArena inimigo;

    [HideInInspector] public bool podeLutar = false;
    /// <summary>É o parceiro do jogador (dano em vermelho; no selvagem, amarelo).</summary>
    [HideInInspector] public bool doJogador;

    /// <summary>Ficha e nível deste Digimon na batalha (null = valores fixos do Inspector).</summary>
    public Digimon Dados { get; private set; }
    public int VidaAtual => vidaAtual;
    public int VidaMaxima => vidaMaxima;
    public int MPAtual => Mathf.FloorToInt(_mp);
    public int MPMaximo => _mpMax;
    public bool Vivo => vidaAtual > 0;

    /// <summary>Disparado quando este Digimon é derrotado.</summary>
    public event Action<CriaturaArena> Derrotado;
    /// <summary>Disparado quando recebe dano (quem recebeu, quanto).</summary>
    public event Action<CriaturaArena, int> RecebeuDano;
    /// <summary>Disparado quando usa uma técnica com nome (quem usou, técnica).</summary>
    public event Action<CriaturaArena, Tecnica> UsouTecnica;
    /// <summary>Disparado quando este Digimon acerta um golpe (dano causado). Raid: cada Tamer registra só o do próprio parceiro.</summary>
    public event Action<int> CausouDano;
    /// <summary>
    /// Luta em grupo (raid): quando o alvo atual cai, quem atacar em seguida (null = acabou, comemora).
    /// </summary>
    public Func<CriaturaArena> ProximoAlvo;
    /// <summary>Ritmo próprio (chefe de raid: age mais devagar e anda mais devagar). 1 = normal.</summary>
    public float MultIntervalo = 1f, MultVelocidade = 1f;
    /// <summary>
    /// Chefe de raid: não foge, não recua depois de atacar e não fica se afastando (é grande e lento; o alcance dele,
    /// medido pelo tamanho, é enorme e o levava para fora da arena).
    /// </summary>
    [HideInInspector] public bool Chefe;

    /// <summary>Troca o alvo (raid: o chefe vai de um aliado para outro).</summary>
    public void MudarAlvo(CriaturaArena novo)
    {
        if (novo == null || novo == inimigo || !novo.Vivo) return;
        inimigo = novo;
        _plano = null;
        DueloRede.Alvo(this, novo); // raid ao vivo: os outros celulares trocam o alvo junto
    }

    /// <summary>O alvo caiu: em grupo, passa para o próximo; sozinho, comemora.</summary>
    private void AlvoCaiu()
    {
        var proximo = ProximoAlvo?.Invoke();
        if (proximo != null && proximo.Vivo) MudarAlvo(proximo);
        else Vencer();
    }

    private enum Estado { Livre, Agindo, Defendendo, Esquivando, Atordoado, Caido }

    private Estado _estado = Estado.Livre;
    private bool configurado;
    private bool temIsMoving;
    private readonly HashSet<string> _triggers = new HashSet<string>();

    private List<Tecnica> _repertorio;
    private Tecnica _plano;
    private float _mp;
    private int _mpMax = 10;
    private float _barraAcao;
    private float _tempoSemAlcance;
    private float _bonusAtaque => BuffAtaque; // Attack Charge (CriaturaArena.Buffs.cs)
    private float _fimFirmeza; // não cambaleia até esse tempo
    private float _fimDefesa;
    private int _ladoCirculo = 1;
    private float _trocaLado;
    private Vector3 _centroArena;
    private float _raioArena;
    private bool _arenaDefinida;
    private bool estaMovendo;
    private float _altura = 1f;
    private readonly List<GameObject> _disparos = new List<GameObject>();
    private Tecnica _ultima;          // última técnica usada (evita repetir sempre a mesma)
    private float _esperandoGuarda;   // há quanto tempo segura o golpe esperando a guarda do inimigo cair
    private float _fugirAte;          // inimigo assustado com um golpe forte: foge até esse tempo
    private float _inicioFuga;
    private bool Fugindo => Time.time < _fugirAte;
    private bool _noAr;               // arremessado por um golpe forte (voando, quicando ou caído)
    private int _estadoBase;          // estado inicial do Animator (idle), para levantar depois de cair
    private float _chaoY;             // altura do chão da arena (onde ele cai depois de voar)
    private float _recuarAte;         // depois de atacar: recua e circula até esse tempo, depois volta a atacar
    private float _empurradoAte;      // sendo empurrado por um golpe: o empurrão manda no movimento
    private bool _andandoDeCostas;    // o Mover está levando ele para longe do inimigo (vira de costas)
    private Vector3 _direcaoAndando;
    private Vector3 _posAnterior;
    private Vector3 _velocidade;      // para quem atira mirar onde ele vai estar
    private float _reavaliarEm;       // próxima vez que o esperto revê a técnica planejada (a luta mudou)

    // ------------------------------------------------------------ Preparação

    void Awake()
    {
        if (rendererCriatura == null) rendererCriatura = GetComponentInChildren<Renderer>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb != null) rb.constraints = RigidbodyConstraints.FreezeRotation;
        // Cipós que esticam na animação (Palmon): sem herdar a escala osso a osso (senão saem gigantes e tortos).
        EscalaSemHerdar.Preparar(gameObject, "J_Lstuta", "J_Rstuta");
        LerParametrosAnimator();
        vidaAtual = vidaMaxima;
    }

    /// <summary>Prepara a criatura com a ficha do Digimon. Chame antes da luta começar.</summary>
    public void Configurar(Digimon dados, CriaturaArena oponente, HPBar barra)
    {
        Dados = dados;
        inimigo = oponente;
        hpBar = barra;
        configurado = true;
        if (dados != null)
        {
            vidaMaxima = dados.MaxHp;
            digimonName = dados.Base.Name.Trim();
            level = dados.Level;
            _mpMax = Mathf.Max(1, dados.MaxMp);
            _repertorio = Tecnica.Repertorio(dados);
        }
        vidaAtual = vidaMaxima;
        _mp = _mpMax;
        if (hpBar != null)
        {
            hpBar.Initialize(digimonName, level, vidaMaxima);
            hpBar.SetHP(vidaAtual);
        }
        LerParametrosAnimator();
        _altura = AlturaModelo();
        if (animator != null && animator.isActiveAndEnabled) _estadoBase = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
    }

    /// <summary>Define a vida máxima e a atual (chefe de raid: vida compartilhada).</summary>
    public void DefinirVida(int maxima, int atual)
    {
        vidaMaxima = Mathf.Max(1, maxima);
        vidaAtual = Mathf.Clamp(atual, 1, vidaMaxima);
        if (hpBar != null)
        {
            hpBar.SetMaxHP(vidaMaxima);
            hpBar.SetHP(vidaAtual);
        }
    }

    /// <summary>Aumenta a vida máxima e atual (ex.: Bandage usada antes da batalha).</summary>
    public void AumentarVida(float fator)
    {
        vidaMaxima = Mathf.RoundToInt(vidaMaxima * fator);
        vidaAtual = vidaMaxima;
        if (hpBar != null)
        {
            hpBar.SetMaxHP(vidaMaxima);
            hpBar.SetHP(vidaAtual);
        }
    }

    void Start()
    {
        if (configurado) return; // já preparado por Configurar(...)

        vidaAtual = vidaMaxima;
        var barObject = GameObject.Find(hpBarName);
        if (barObject != null)
        {
            hpBar = barObject.GetComponent<HPBar>();
            if (hpBar != null)
            {
                hpBar.Initialize(digimonName, level, vidaMaxima);
                hpBar.SetHP(vidaAtual);
            }
        }
        if (inimigo == null) Debug.LogWarning($"{gameObject.name} não tem inimigo atribuído!");
        _altura = AlturaModelo();
    }

    private void LerParametrosAnimator()
    {
        temIsMoving = false;
        _triggers.Clear();
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (var p in animator.parameters)
        {
            if (p.name == "isMoving") temIsMoving = true;
            if (p.type == AnimatorControllerParameterType.Trigger) _triggers.Add(p.name);
        }
    }

    private void Animar(string trigger)
    {
        if (animator != null && animator.isActiveAndEnabled && _triggers.Contains(trigger)) animator.SetTrigger(trigger);
    }

    // ------------------------------------------------------------ Atalhos de status

    private float Escala => Mathf.Max(0.0001f, transform.lossyScale.x);
    /// <summary>Alcance de um golpe de perto, em unidades do mundo.</summary>
    private float Perto => distanciaParada * Escala;
    private float Esperteza => Dados != null ? Dados.Esperteza : 0.5f;
    /// <summary>Esperteza com técnicas de longe (sobe com o treino de INT).</summary>
    private float EspertezaLonge => Dados != null ? Dados.EspertezaLonge : 0.5f;
    /// <summary>Esperteza no corpo a corpo (sobe com o treino de ATK).</summary>
    private float EspertezaPerto => Dados != null ? Dados.EspertezaPerto : 0.5f;
    /// <summary>A esperteza que vale para esta técnica: de longe (INT) ou de perto (ATK).</summary>
    private float EspertezaCom(Tecnica t) => t != null && t.ADistancia ? EspertezaLonge : EspertezaPerto;
    private DigimonPersonalities Personalidade => Dados != null ? Dados.Personalidade : DigimonPersonalities.Fighter;
    private bool InimigoVivo => inimigo != null && inimigo.Vivo;

    private float Velocidade()
    {
        var rel = Dados != null && inimigo != null && inimigo.Dados != null
            ? CalculoDano.Relativo(Dados.Speed, inimigo.Dados.Speed) : 0.5f;
        var v = velocidadeMovimento * Escala * Mathf.Lerp(0.75f, 1.35f, rel) * _velocidadeItem * BuffVelocidade * FatorParalisia;
        if (Personalidade == DigimonPersonalities.Nimble) v *= 1.15f;
        return v * MultVelocidade;
    }

    /// <summary>Segundos entre uma ação e outra: quem tem mais Speed age mais vezes.</summary>
    private float IntervaloAcao()
    {
        var t = tempoEntreAtaques;
        if (Dados != null && inimigo != null && inimigo.Dados != null)
            t *= Mathf.Clamp((inimigo.Dados.Speed + 10f) / (Dados.Speed + 10f), 0.6f, 1.6f);
        if (Personalidade == DigimonPersonalities.Lively) t *= 0.85f;
        return t * MultIntervalo / Mathf.Max(0.1f, _velocidadeItem * BuffVelocidade); // Hi Speed Disk / Speed Charge: age mais vezes
    }

    // ------------------------------------------------------------ Laço principal

    void Update()
    {
        if (animator != null && temIsMoving) animator.SetBool("isMoving", (Espelho ? MovendoRemoto : estaMovendo) && _estado == Estado.Livre);
        if (Espelho && _estado == Estado.Defendendo && Time.time > _fimDefesa) _estado = Estado.Livre; // a IA não roda no convidado
        if (!podeLutar || !Vivo) return;
        AtualizarStatus(); // veneno tira vida; efeitos vencidos acabam
        if (!Vivo) return;

        // MP volta devagar (mais rápido para quem é esperto).
        _mp = Mathf.Min(_mpMax, _mp + _mpMax * (0.02f + 0.02f * Esperteza) * Time.deltaTime);
        if (_estado == Estado.Defendendo && Time.time > _fimDefesa) _estado = Estado.Livre;
        if (_estado == Estado.Livre && InimigoVivo) _barraAcao += Time.deltaTime / IntervaloAcao() * RitmoBarraStatus;
    }

    void FixedUpdate()
    {
        estaMovendo = false;
        if (!podeLutar || !Vivo || !InimigoVivo)
        {
            if (rb != null && !rb.isKinematic) rb.linearVelocity = Vector3.zero;
            return;
        }
        if (!_arenaDefinida) { DefinirArena(); _posAnterior = transform.position; }
        _velocidade = (transform.position - _posAnterior) / Time.fixedDeltaTime;
        _posAnterior = transform.position;
        if (_noAr || Time.time < _empurradoAte) return; // voando/caído/sendo empurrado: não anda por conta própria
        if (Imobilizado) return; // dormindo ou preso no cristal
        if (_estado == Estado.Livre && Fugindo)
        {
            Fugir();
            return;
        }
        // Andando para trás (recuando): vira de costas e olha para onde vai; senão, encara o inimigo.
        var deCostas = _andandoDeCostas && _estado == Estado.Livre;
        _andandoDeCostas = false; // o Mover deste quadro decide de novo
        if (!_girandoNoTornado) Olhar(deCostas ? transform.position + _direcaoAndando : inimigo.transform.position); // girando no tornado: não vira
        if (_estado != Estado.Livre) return;

        // Inimigo cambaleando: um Digimon esperto não espera a barra encher toda para aproveitar.
        if (inimigo._estado == Estado.Atordoado && _barraAcao >= 0.8f - 0.2f * EspertezaPerto && EspertezaPerto > 0.45f)
            _barraAcao = 1f;

        // Brecha: o inimigo acabou de atacar e está recuando com a barra vazia. O esperto corta o próprio recuo e entra.
        var brecha = inimigo._estado == Estado.Livre && Time.time < inimigo._recuarAte && inimigo._barraAcao < 0.3f;
        if (brecha && Esperteza > 0.5f && _barraAcao >= 0.95f - 0.3f * Esperteza)
        {
            _barraAcao = 1f;
            _recuarAte = 0f;
        }

        if (_plano == null || (_plano.CustoMP > _mp) || (Silenciado && !_plano.Basica)) _plano = EscolherTecnica();
        // A luta muda (vida, MP, guarda, distância): o esperto revê o plano de tempos em tempos, antes de se comprometer.
        else if (Time.time > _reavaliarEm && Esperteza > 0.4f && _barraAcao < 0.85f) _plano = EscolherTecnica();
        var distancia = DistanciaAte(inimigo);
        var alvo = AjustarDistancia(DistanciaDesejada(_plano));

        // Acabou de atacar: recua para uma distância segura e circula; só depois volta a atacar.
        if (Time.time < _recuarAte && !Chefe)
        {
            Mover(distancia, Mathf.Max(alvo, Perto * 3f));
            return;
        }

        // Barra cheia e no alcance: age.
        if (_barraAcao >= 1f)
        {
            // Inimigo em guarda: o esperto segura a técnica grande e circula até a guarda cair (no máximo um pouco).
            if (inimigo._estado == Estado.Defendendo && !_plano.Basica && _plano.Tipo != TipoTecnica.Suporte &&
                _esperandoGuarda < 0.4f + 1.2f * EspertezaCom(_plano) && EspertezaCom(_plano) > 0.35f)
            {
                _esperandoGuarda += Time.fixedDeltaTime;
                Mover(distancia, Mathf.Max(alvo, Perto * 1.6f));
                return;
            }
            _esperandoGuarda = 0f;
            var chicote = !_plano.Basica && _plano.Estilo == EstiloTecnica.Chicote;
            var noAlcance = chicote ? distancia <= AlcanceChicote(_plano) * 1.2f
                : _plano.ADistancia || _plano.Tipo == TipoTecnica.Suporte
                ? distancia <= Perto * 6f
                : distancia <= Perto * 1.15f;
            if (noAlcance)
            {
                StartCoroutine(Agir(_plano));
                return;
            }
            // Demorando para chegar: um Digimon esperto troca por algo que alcance.
            _tempoSemAlcance += Time.fixedDeltaTime;
            if (_tempoSemAlcance > 1.2f + (1f - Esperteza) * 2f)
            {
                _tempoSemAlcance = 0f;
                _plano = EscolherTecnica(preferirDistancia: true);
            }
        }

        Mover(distancia, alvo);
    }

    /// <summary>
    /// Foge do inimigo depois de levar um golpe forte: corre para longe em zigue-zague e, na borda da arena,
    /// corre ao longo dela. Se a barra encher e tiver uma técnica de longe, ataca de costas para a parede.
    /// </summary>
    private void Fugir()
    {
        var distancia = DistanciaAte(inimigo);
        // Só contra-ataca depois de correr um pouco e abrir distância (senão a fuga nem aparece).
        if (_barraAcao >= 1f && Time.time - _inicioFuga > 0.9f && distancia >= Perto * 2.5f)
        {
            if (_plano == null || _plano.CustoMP > _mp || !_plano.ADistancia) _plano = EscolherTecnica(preferirDistancia: true);
            if (_plano.ADistancia && distancia <= Perto * 6f)
            {
                _fugirAte = 0f;
                Olhar(inimigo.transform.position);
                StartCoroutine(Agir(_plano));
                return;
            }
        }
        if (Time.time > _trocaLado)
        {
            _ladoCirculo = Random.value < 0.5f ? -1 : 1;
            _trocaLado = Time.time + Random.Range(0.5f, 1.1f); // zigue-zague mais curto na fuga
        }
        var deLa = transform.position - inimigo.transform.position;
        deLa.y = 0;
        deLa = deLa.sqrMagnitude > 1e-8f ? deLa.normalized : -transform.forward;
        var lateral = Vector3.Cross(Vector3.up, deLa) * _ladoCirculo;
        var movimento = deLa + lateral * 0.5f;
        var doCentro = transform.position - _centroArena;
        doCentro.y = 0;
        if (doCentro.magnitude > _raioArena * 0.85f) movimento = lateral + deLa * 0.15f; // encurralado: corre pela borda
        var passo = movimento.normalized * Velocidade() * 1.3f * Time.fixedDeltaTime;
        Olhar(transform.position + movimento);
        MoverPara(transform.position + passo);
        estaMovendo = true;
    }

    /// <summary>Inimigo levou um golpe forte: talvez fuja por um tempo (depende da personalidade e da vida).</summary>
    private void TalvezFugir(float peso)
    {
        if (doJogador || Chefe || !Vivo) return;
        var chance = 0.65f + 0.3f * peso;
        switch (Personalidade)
        {
            case DigimonPersonalities.Fighter: chance *= 0.6f; break; // brigão foge menos, mas ainda foge
            case DigimonPersonalities.Durable: chance *= 0.7f; break;
            case DigimonPersonalities.Nimble:
            case DigimonPersonalities.Brainy: chance *= 1.25f; break;
        }
        if (vidaAtual < vidaMaxima * 0.35f) chance += 0.25f;
        if (Random.value > chance) return;
        if (!Fugindo) _inicioFuga = Time.time;
        _fugirAte =Mathf.Max(_fugirAte, Time.time + Random.Range(1.2f, 2.2f) * Mathf.Lerp(1f, 1.5f, peso));
        _plano = null;
    }

    private void DefinirArena()
    {
        _arenaDefinida = true;
        _chaoY = transform.position.y;
        _centroArena = (transform.position + inimigo.transform.position) * 0.5f;
        _raioArena = Mathf.Max(DistanciaAte(inimigo) * 0.9f, Perto * 5f); // espaço para voar longe nos golpes fortes
        // Chefe: o alcance dele (pelo tamanho) é enorme, e Perto * 5 deixava ele andar para fora da arena.
        if (Chefe) _raioArena = DistanciaAte(inimigo) * 0.9f;
    }

    private float DistanciaAte(CriaturaArena outro)
    {
        var d = outro.transform.position - transform.position;
        d.y = 0;
        return d.magnitude;
    }

    private void Olhar(Vector3 ponto)
    {
        var d = ponto - transform.position;
        d.y = 0;
        if (d.sqrMagnitude < 1e-8f) return;
        var alvoRot = Quaternion.LookRotation(d);
        var nova = Quaternion.RotateTowards(transform.rotation, alvoRot, 540f * Time.fixedDeltaTime);
        if (rb != null && rb.isKinematic) rb.MoveRotation(nova); else transform.rotation = nova;
    }

    private float DistanciaDesejada(Tecnica t)
    {
        if (t != null && !t.Basica && t.Estilo == EstiloTecnica.Chicote) return AlcanceChicote(t) * 0.85f; // fica na distância das unhas
        if (t == null || !t.ADistancia && t.Tipo != TipoTecnica.Suporte) return Perto * 0.85f;
        var d = Perto * 2.8f;
        if (Personalidade == DigimonPersonalities.Brainy) d *= 1.2f;
        // Com pouca vida, quem não é Fighter mantém mais distância.
        if (vidaAtual < vidaMaxima * 0.3f && Personalidade != DigimonPersonalities.Fighter) d *= 1.25f;
        return d;
    }

    /// <summary>A barra do inimigo está quase cheia e ele vai bater de perto (o esperto lê a postura).</summary>
    private bool InimigoProntoDePerto => inimigo._barraAcao >= 0.7f && inimigo._plano != null && !inimigo._plano.ADistancia &&
                                         inimigo._plano.Tipo != TipoTecnica.Suporte;

    /// <summary>A barra do inimigo está quase cheia e ele vai disparar de longe.</summary>
    private bool InimigoProntoDeLonge => inimigo._barraAcao >= 0.7f && inimigo._plano != null && inimigo._plano.ADistancia;

    /// <summary>
    /// Espaçamento: com golpe de perto planejado e a barra ainda enchendo, o esperto espera fora do alcance (em vez de
    /// grudar no inimigo e apanhar de graça) e só entra quando está pronto. Se o inimigo vai bater de perto e ele ainda
    /// não pode responder, sai do alcance. Fighter não tem paciência para isso: fica colado.
    /// </summary>
    private float AjustarDistancia(float desejada)
    {
        if (Chefe || Esperteza < 0.45f || Personalidade == DigimonPersonalities.Fighter || inimigo == null) return desejada;
        var meuGolpeDePerto = _plano != null && !_plano.ADistancia && _plano.Tipo != TipoTecnica.Suporte;
        if (meuGolpeDePerto && _barraAcao < 0.8f) desejada = Mathf.Max(desejada, Perto * Mathf.Lerp(1.4f, 2f, Esperteza));
        if (InimigoProntoDePerto && _barraAcao < 0.6f) desejada = Mathf.Max(desejada, Perto * 2.2f);
        return desejada;
    }

    /// <summary>Chega na distância da técnica planejada e, perto dela, anda em volta do inimigo.</summary>
    private void Mover(float distancia, float desejada)
    {
        var paraInimigo = inimigo.transform.position - transform.position;
        paraInimigo.y = 0;
        var dir = paraInimigo.sqrMagnitude > 1e-8f ? paraInimigo.normalized : transform.forward;
        var lateral = Vector3.Cross(Vector3.up, dir) * _ladoCirculo;

        // Disparo a caminho: o esperto muda de direção (o disparo mira onde ele vai estar) e não para de andar de lado.
        var fugindoDaMira = Esperteza > 0.4f && InimigoProntoDeLonge;
        if (Time.time > _trocaLado)
        {
            _ladoCirculo = Random.value < 0.5f ? -1 : 1;
            _trocaLado = Time.time + (fugindoDaMira ? Random.Range(0.4f, 0.9f) : Random.Range(1f, 2.5f));
        }

        var erro = distancia - desejada;
        var movimento = Vector3.zero;
        if (Mathf.Abs(erro) > Perto * 0.25f) movimento += dir * Mathf.Sign(erro);
        // Circular: mais para quem é ágil ou esperto, e quando já está na distância certa.
        var circulo = Personalidade == DigimonPersonalities.Nimble ? 0.8f : 0.25f + 0.35f * EspertezaPerto;
        if (fugindoDaMira) circulo += 0.5f * Esperteza;
        if (Mathf.Abs(erro) < Perto * 0.8f || fugindoDaMira) movimento += lateral * circulo;
        if (movimento.sqrMagnitude < 0.01f) return;
        // Se afastando do inimigo: no próximo quadro ele vira de costas (FixedUpdate).
        if (Vector3.Dot(movimento.normalized, dir) < -0.35f)
        {
            _andandoDeCostas = true;
            _direcaoAndando = movimento.normalized;
        }

        // Indo dar um golpe de perto: quem treinou ATK avança mais decidido (até ~17% mais rápido).
        var investida = _plano != null && !_plano.ADistancia && _plano.Tipo != TipoTecnica.Suporte && erro > Perto * 0.25f && _barraAcao >= 0.85f
            ? 1f + 0.25f * Mathf.Max(0f, EspertezaPerto - 0.3f) : 1f;
        var passo = movimento.normalized * Velocidade() * investida * Mathf.Min(1f, movimento.magnitude) * Time.fixedDeltaTime;
        var destino = transform.position + passo;
        // Não sai da arena.
        var doCentro = destino - _centroArena;
        doCentro.y = 0;
        if (doCentro.magnitude > _raioArena) destino = _centroArena + doCentro.normalized * _raioArena + Vector3.up * (destino.y - _centroArena.y);
        if (rb != null && rb.isKinematic) rb.MovePosition(destino);
        else transform.position = destino;
        estaMovendo = true;
    }

    // ------------------------------------------------------------ Escolha da técnica (a "IA")

    /// <summary>
    /// Dá uma nota para cada opção e escolhe. Com a Esperteza (Brains) alta, quase sempre a melhor;
    /// com ela baixa, muitas vezes uma qualquer.
    /// </summary>
    private Tecnica EscolherTecnica(bool preferirDistancia = false)
    {
        _reavaliarEm = Time.time + Mathf.Lerp(1.8f, 0.8f, Esperteza);
        if (_repertorio == null || _repertorio.Count == 0) _repertorio = new List<Tecnica> { Tecnica.Basico(DigimonAttribute.Null) };
        if (Dados == null || inimigo == null || inimigo.Dados == null)
        {
            // Sem ficha: comportamento antigo (às vezes o especial).
            return Random.value < chanceDeEspecial && _repertorio.Count > 1 ? _repertorio[1] : _repertorio[0];
        }

        var opcoes = new List<(Tecnica t, float nota)>();
        var basico = CalculoDano.Estimar(Dados, inimigo.Dados, _repertorio[0], _bonusAtaque);
        var mpFracao = _mp / _mpMax;
        var minhaVida = vidaAtual / (float)Mathf.Max(1, vidaMaxima);
        var distancia = DistanciaAte(inimigo);
        var inimigoEmGuarda = inimigo._estado == Estado.Defendendo;

        // Finalizar: entre as técnicas que já derrubam o inimigo, a mais barata (poupa MP).
        Tecnica finalizadora = null;
        foreach (var t in _repertorio)
        {
            if (t.CustoMP > _mp || t.Tipo == TipoTecnica.Suporte || (Silenciado && !t.Basica)) continue;
            var garantido = CalculoDano.Estimar(Dados, inimigo.Dados, t, _bonusAtaque) * 0.9f; // pior caso da sorte
            if (garantido < inimigo.vidaAtual) continue;
            if (finalizadora == null || t.CustoMP < finalizadora.CustoMP ||
                (t.CustoMP == finalizadora.CustoMP && !t.ADistancia && distancia <= Perto * 1.5f))
                finalizadora = t;
        }
        if (finalizadora != null && Random.value < 0.5f + 0.5f * EspertezaCom(finalizadora)) return finalizadora;

        // Técnica forte que vale guardar MP para usar depois (o golpe final).
        var melhorCaro = 0;
        foreach (var t in _repertorio)
            if (t.CustoMP > melhorCaro && t.Tipo != TipoTecnica.Suporte &&
                CalculoDano.Estimar(Dados, inimigo.Dados, t, _bonusAtaque) >= inimigo.vidaAtual * 0.5f)
                melhorCaro = t.CustoMP;

        foreach (var t in _repertorio)
        {
            if (t.CustoMP > _mp || (Silenciado && !t.Basica)) continue;
            float nota;
            if (t.Tipo == TipoTecnica.Suporte && !t.Fortalece)
            {
                // Cura (Heal) com pouca vida; purificar (Meditator) quando está com algum efeito.
                nota = NotaSuporteCura(t, basico, minhaVida);
            }
            else if (t.Tipo == TipoTecnica.Suporte)
            {
                // Buffs e debuffs: valem quando a luta ainda vai demorar e o efeito ainda não está ativo.
                nota = NotaBuff(t, basico, minhaVida);
            }
            else
            {
                // Dano esperado: o que acerta de fato (o inimigo pode desviar) e o que passa da guarda.
                nota = CalculoDano.Estimar(Dados, inimigo.Dados, t, _bonusAtaque);
                nota *= 1f - CalculoDano.ChanceDesvio(Dados, inimigo.Dados, t) * EspertezaCom(t);
                if (inimigoEmGuarda) nota *= t.Basica ? 0.7f : 0.4f;
                // Golpe de perto com o inimigo longe: demora para chegar (e ele pode fugir).
                if (!t.ADistancia)
                    nota *= Mathf.Lerp(1f, 0.6f, Mathf.Clamp01((distancia - Perto * 1.2f) / (Perto * 5f)) * Esperteza);
                // Poupa MP enquanto ele está baixo (a não ser que esteja perdendo).
                if (t.CustoMP > 0 && mpFracao < 0.4f && minhaVida > 0.35f) nota *= 0.6f;
                // Não gasta o MP que vai faltar para o golpe final.
                if (t.CustoMP > 0 && melhorCaro > 0 && t.CustoMP < melhorCaro && _mp - t.CustoMP < melhorCaro)
                    nota *= 1f - 0.35f * Esperteza;
                // Com pouca vida, quem não é Fighter prefere atacar de longe.
                if (minhaVida < 0.3f && t.ADistancia && Personalidade != DigimonPersonalities.Fighter) nota *= 1.25f;
                if (Personalidade == DigimonPersonalities.Fighter && !t.ADistancia) nota *= 1.25f;
                if (Personalidade == DigimonPersonalities.Brainy && t.ADistancia) nota *= 1.25f;
                if (preferirDistancia && t.ADistancia) nota *= 1.5f;
                // Causa um efeito que o inimigo ainda não tem: vale mais (o esperto usa melhor).
                if (t.Efeito != EfeitoStatus.Nenhum && !inimigo.TemStatus(t.Efeito))
                    nota += basico * t.ChanceEfeito * (0.8f + EspertezaCom(t));
            }
            // Variedade: repetir sempre a mesma técnica fica previsível.
            if (t == _ultima && !t.Basica) nota *= 0.85f;
            if (nota > 0f) opcoes.Add((t, nota));
        }
        if (opcoes.Count == 0) return _repertorio[0];

        opcoes.Sort((a, b) => b.nota.CompareTo(a.nota));
        if (Random.value < EspertezaCom(opcoes[0].t)) return opcoes[0].t;
        // Escolha "sem pensar": sorteio pelas notas, às vezes totalmente aleatório.
        if (Random.value < 0.4f) return opcoes[Random.Range(0, opcoes.Count)].t;
        var soma = 0f;
        foreach (var o in opcoes) soma += o.nota;
        var r = Random.value * soma;
        foreach (var o in opcoes)
        {
            r -= o.nota;
            if (r <= 0f) return o.t;
        }
        return opcoes[0].t;
    }

    // ------------------------------------------------------------ Ação

    private IEnumerator Agir(Tecnica t)
    {
        _estado = Estado.Agindo;
        _barraAcao = 0f;
        _tempoSemAlcance = 0f;
        _plano = null;
        _ultima = t;
        // Duelo: o anfitrião sorteia se perde a vez (paralisia/confusão) e grava; o convidado repete o mesmo.
        var perda = Espelho ? _perdaForcada : PerdaPorStatus();
        if (Espelho) { if (perda != 0) MostrarPerda(perda); }
        else DueloRede.Agir(this, t, perda);
        if (perda != 0)
        {
            yield return new WaitForSeconds(0.4f);
            if (_estado == Estado.Agindo) _estado = Estado.Livre;
            ComecarRecuo();
            yield break;
        }
        _mp -= t.CustoMP;

        if (!t.Basica)
        {
            TextoDeBatalha.Mostrar(Topo(), t.Nome, TextoDeBatalha.CorTecnica, 46f, 60f);
            UsouTecnica?.Invoke(this, t);
        }
        Sons.Tecnica(Dados?.Base, t); // grito + efeito (escolhidos na Vitrine, ou os da espécie)
        // Técnica com animação própria (coluna Animacao do tecnicas.txt, ex.: Howling Blaster = special01).
        // Ataque especial (Magic): special01 no primeiro, special02 no segundo (de quem tiver); senão, o padrão (attack02).
        // (Metralhadora, forma=balas: a animação começa só depois da cena do especial, no próprio efeito, para os
        //  braços irem para a frente junto com as balas. CriaturaArena.Armas.cs.)
        if (!AnimaNoEfeito(t) && !TocarEstado(t.Animacao) && !(t.Tipo == TipoTecnica.Magica && !t.Basica && TocarEstado(AnimacaoEspecial(t))))
            Animar(t.Tipo == TipoTecnica.Fisica ? nomeAnimacaoAtaque : nomeAnimacaoEspecial);
        if (t.Tipo != TipoTecnica.Suporte && inimigo != null) inimigo.VerGolpeVindo(this, t);

        var cor = t.Cor ?? CorDoElemento(t.Basica && Dados != null ? Dados.Base.Atribute : t.Atributo);
        if (!t.Basica && t.Tipo != TipoTecnica.Suporte)
        {
            // Especial: o tempo para (menos para ele), a energia junta em volta e o golpe sai em câmera lenta.
            // (Se outra cena acabou de acontecer, só o aviso, para a luta não parar toda hora.)
            if (FeelBatalha.PodeCena) yield return new WaitForSecondsRealtime(FeelBatalha.Especial(this, inimigo, cor, Forca(t) > 0.5f));
            else FeelBatalha.Aviso(this, cor, Forca(t) > 0.5f);
            if (!Vivo || _estado != Estado.Agindo) yield break;
        }

        // Ataque especial com estilo próprio (Terra Force, Blue Blaster, Super Shocker...): CriaturaArena.Estilos.cs.
        if (!t.Basica && t.Estilo != EstiloTecnica.Padrao && t.Estilo != EstiloTecnica.Aura && t.Tipo != TipoTecnica.Suporte)
        {
            yield return ExecutarEstilo(t, cor);
            if (TerminaDePerto(t) && Vivo && _estado == Estado.Agindo) yield return Recuo(_duracaoRecuo);
            _duracaoRecuo = 0.25f;
            yield return new WaitForSeconds(0.2f);
            if (_estado == Estado.Agindo) _estado = Estado.Livre;
            ComecarRecuo();
            yield break;
        }

        GameObject carga = null;
        if (t.ADistancia)
        {
            // Energia juntando na frente do Digimon antes do disparo (maior quanto mais forte a técnica).
            carga = EfeitosBatalha.Carga(transform, PontoDisparoLocal(), _altura * (0.22f + 0.18f * Forca(t)) * FxTam(t), cor, 0.45f * FxMultCarga(t));
            yield return FxCarga(t, 0.45f);
        }
        else if (t.Tipo == TipoTecnica.Fisica) yield return Investida(0.3f, t.Basica ? 0.5f : 0.75f);
        else yield return new WaitForSeconds(0.3f);
        if (carga != null) Destroy(carga);
        if (_estado != Estado.Agindo || !Vivo) yield break; // levou um golpe e cambaleou

        switch (t.Tipo)
        {
            case TipoTecnica.Suporte when !t.Fortalece:
                if (!Espelho) // no convidado do duelo, a cura e a purificação chegam como eventos
                {
                    if (t.Cura > 0f) Curar(t.Cura);
                    if (t.Purifica) Purificar();
                }
                EfeitosBatalha.Aura(transform, _altura, cor);
                break;
            case TipoTecnica.Suporte:
                // Buff, debuff ou Safety Guard (CriaturaArena.Buffs.cs).
                AplicarSuporte(t, cor);
                break;
            case TipoTecnica.Magica:
                if (InimigoVivo) StartCoroutine(Disparo(t, inimigo));
                break;
            case TipoTecnica.Fisica when t.ADistancia:
                // Física de longe (ex.: pedra arremessada, chute de energia): sai como disparo, mas o dano é físico.
                if (InimigoVivo) StartCoroutine(Disparo(t, inimigo));
                break;
            default:
                if (Espelho) break; // convidado: acerto ou "Miss" chegam do anfitrião
                if (InimigoVivo && DistanciaAte(inimigo) <= Perto * 1.5f * FxArea(t)) inimigo.ReceberGolpe(this, t);
                else
                {
                    TextoDeBatalha.Mostrar(Topo(), "Miss", TextoDeBatalha.CorDefesa, 44f);
                    DueloRede.Errou(this);
                }
                break;
        }
        // Depois de um golpe de perto, volta um pouco (como um pulo para trás).
        var dePerto = t.Tipo == TipoTecnica.Fisica && !t.ADistancia;
        if (dePerto && Vivo) yield return Recuo(0.25f);
        yield return new WaitForSeconds(dePerto ? 0.15f : 0.35f);
        if (_estado == Estado.Agindo) _estado = Estado.Livre;
        ComecarRecuo();
    }

    /// <summary>
    /// Ritmo de luta: ataca, recua até uma distância segura (andando em volta) e só então volta para atacar.
    /// O tempo recuado varia com a personalidade (Fighter volta logo; Brainy/Defender esperam mais).
    /// </summary>
    private void ComecarRecuo()
    {
        if (!Vivo) return;
        var tempo = Random.Range(0.6f, 1.1f);
        switch (Personalidade)
        {
            case DigimonPersonalities.Fighter: tempo *= 0.65f; break;
            case DigimonPersonalities.Brainy:
            case DigimonPersonalities.Defender: tempo *= 1.3f; break;
        }
        _recuarAte = Time.time + tempo;
    }

    /// <summary>0 = técnica fraca, 1 = técnica muito forte (pelo Poder).</summary>
    private static float Forca(Tecnica t) => t == null ? 0f : Mathf.Clamp01((t.Poder - 30f) / 100f);

    /// <summary>Ponto de onde sai o disparo (na frente do peito), no espaço do Digimon.</summary>
    private Vector3 PontoDisparoLocal() => new Vector3(0f, _altura * 0.55f, _altura * 0.35f);

    /// <summary>Avança rápido até encostar no inimigo enquanto prepara o golpe (com poeira nos pés).</summary>
    private IEnumerator Investida(float duracao, float forcaDoAvanco)
    {
        if (!InimigoVivo) { yield return new WaitForSeconds(duracao); yield break; }
        var falta = DistanciaAte(inimigo) - Perto * 0.7f;
        var passo = falta > 0f ? falta * forcaDoAvanco : 0f;
        if (passo > Perto * 0.1f) EfeitosBatalha.Poeira(transform.position, _altura * 0.6f);
        var dir = inimigo.transform.position - transform.position;
        dir.y = 0;
        dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : transform.forward;
        // Recua um pouquinho (pegando impulso) e avança.
        for (float k = 0; k < duracao && Vivo && _estado == Estado.Agindo; k += Time.deltaTime)
        {
            var p = k / duracao;
            var velocidade = p < 0.3f ? -0.4f : 1.4f; // impulso para trás, depois o bote
            // (levou um golpe no meio do bote: o empurrão ganha)
            if (Time.time >= _empurradoAte) MoverPara(transform.position + dir * passo * velocidade * Time.deltaTime / duracao);
            yield return null;
        }
    }

    /// <summary>Pulo para trás depois do golpe de perto.</summary>
    private IEnumerator Recuo(float duracao)
    {
        if (!InimigoVivo) yield break;
        var dir = transform.position - inimigo.transform.position;
        dir.y = 0;
        dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : -transform.forward;
        for (float k = 0; k < duracao && Vivo && _estado == Estado.Agindo; k += Time.deltaTime)
        {
            MoverPara(transform.position + dir * Perto * 1.1f * Time.deltaTime / duracao); // pulo para trás
            yield return null;
        }
    }

    /// <summary>
    /// Chance de aguentar firme um golpe (não ser arremessado e quase não ser empurrado): DEF contra o ATK de quem bateu
    /// nos golpes de perto, SPI contra o INT nas técnicas de longe. Metade = 20%; iguais = 50%; o dobro ou mais = 80%.
    /// Crítico do adversário ignora o firme.
    /// </summary>
    private float ChanceFirme(CriaturaArena atacante, Tecnica t)
    {
        if (Dados == null) return 0f;
        var deLonge = t != null && (t.ADistancia || t.Tipo == TipoTecnica.Magica);
        float meu = deLonge ? Dados.Spirit : Dados.Defense;
        float dele = atacante != null && atacante.Dados != null ? (deLonge ? atacante.Dados.Brains : atacante.Dados.Offense) : meu;
        var razao = meu / Mathf.Max(1f, dele);
        // 0 → 0%, 0,5 → 20%, 1 → 50%, 2 → 80% (linear entre esses pontos; teto de 80%).
        if (razao <= 0.5f) return 0.4f * razao;
        if (razao <= 1f) return Mathf.Lerp(0.2f, 0.5f, (razao - 0.5f) / 0.5f);
        return Mathf.Lerp(0.5f, 0.8f, Mathf.Clamp01(razao - 1f));
    }

    /// <summary>Empurrão ao levar um golpe (mais forte no crítico e nos golpes que tiram muito).</summary>
    private IEnumerator Empurrao(CriaturaArena atacante, float forca)
    {
        var dir = atacante != null ? transform.position - atacante.transform.position : -transform.forward;
        dir.y = 0;
        dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : -transform.forward;
        var duracao = Mathf.Lerp(0.18f, 0.34f, Mathf.Clamp01(forca / 2f)); // empurrão forte arrasta por mais tempo
        _empurradoAte = Time.time + duracao;
        if (forca > 0.6f) EfeitosBatalha.Poeira(transform.position, _altura * 0.5f);
        for (float k = 0; k < duracao && Vivo; k += Time.deltaTime)
        {
            var p = 1f - k / duracao; // começa rápido e freia
            MoverPara(transform.position + dir * Perto * forca * 2f * p * Time.deltaTime / duracao);
            yield return null;
        }
        if (forca > 0.6f && Vivo) EfeitosBatalha.Poeira(transform.position, _altura * 0.6f); // arrasta no chão ao parar
    }

    /// <summary>
    /// Golpe forte: o Digimon voa para trás num arco, cai de costas, quica duas vezes, fica caído um instante e
    /// levanta (no estilo dos jogos de luta de Digimon). Se o golpe derrubou (ko), só voa e quica; a animação
    /// "Down" e o sumiço vêm do Morrer.
    /// </summary>
    private IEnumerator Arremesso(CriaturaArena atacante, float forca, float peso, bool ko)
    {
        _noAr = true;
        // Com animação de queda ("Down"), ele cai com ela; sem ela, o corpo tomba girando (abaixo).
        // (só vale com a de levantar: sem ela, o "down" de alguns, como o DemiVeemon, é um pulinho que termina de pé)
        var temQueda = animator != null && _triggers.Contains("Down") && DuracaoLevantar() > 0f;
        if (!ko)
        {
            StopCoroutine(nameof(Cambalear));
            _estado = Estado.Atordoado;
            _barraAcao *= 0.4f;
            _fugirAte = 0f;
            Animar(temQueda ? "Down" : "Damage");
        }
        var dir = atacante != null ? transform.position - atacante.transform.position : -transform.forward;
        dir.y = 0;
        dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : -transform.forward;
        var chao = _arenaDefinida ? _chaoY : transform.position.y; // (se já estava no ar, cai até o chão de verdade)
        var distancia = Perto * Mathf.Clamp(forca * 2f, 2.5f, 6f);
        var alturaVoo = _altura * Mathf.Clamp(0.45f + 0.3f * forca, 0.6f, 1.5f);

        // Sem animação de queda: o corpo (modelo) tomba de costas enquanto voa; o "suporte" continua de pé
        // (a física e a mira usam ele). Com a animação, o corpo não gira.
        var corpo = !temQueda && animator != null && animator.transform != transform && animator.transform.IsChildOf(transform) ? animator.transform : null;
        var giroInicial = corpo != null ? corpo.localRotation : Quaternion.identity;
        const float deitado = -80f;

        // Voo principal e dois quiques, cada um mais baixo e mais curto.
        float[] parte = { 0.62f, 0.26f, 0.12f };
        float[] altura = { 1f, 0.32f, 0.1f };
        float[] duracao = { 0.55f, 0.3f, 0.18f };
        var escalaTempo = Mathf.Lerp(0.85f, 1.25f, Mathf.Clamp01(forca / 3f));
        EfeitosBatalha.Poeira(transform.position, _altura * 0.5f);
        for (var fase = 0; fase < parte.Length; fase++)
        {
            var dur = duracao[fase] * escalaTempo;
            for (float k = 0; k < dur; k += Time.deltaTime)
            {
                var p = Mathf.Clamp01(k / dur);
                var pos = transform.position + dir * distancia * parte[fase] * Time.deltaTime / dur;
                pos.y = chao + alturaVoo * altura[fase] * 4f * p * (1f - p);
                MoverPara(pos);
                if (corpo != null && !ko)
                {
                    // Gira de costas no primeiro voo; nos quiques balança um pouco e volta a deitar.
                    var angulo = fase == 0 ? Mathf.Lerp(0f, deitado, Mathf.SmoothStep(0f, 1f, p)) : deitado + 18f * altura[fase] * Mathf.Sin(p * Mathf.PI);
                    corpo.localRotation = giroInicial * Quaternion.Euler(angulo, 0f, 0f);
                }
                yield return null;
            }
            // Bateu no chão.
            var noChao = transform.position;
            noChao.y = chao;
            MoverPara(noChao);
            EfeitosBatalha.Poeira(noChao, _altura * (fase == 0 ? 0.9f : 0.6f));
            FeelBatalha.Queda(fase == 0 ? 0.35f : 0.15f);
        }
        // Arrasta mais um pouco no chão.
        for (float k = 0; k < 0.15f; k += Time.deltaTime)
        {
            var pos = transform.position + dir * distancia * 0.06f * (1f - k / 0.15f) * Time.deltaTime / 0.075f;
            pos.y = chao;
            MoverPara(pos);
            yield return null;
        }
        if (ko || !Vivo) yield break; // derrotado: fica no chão

        // Caído um instante (mais tempo no golpe que tirou muito) e levanta.
        yield return new WaitForSeconds(Mathf.Lerp(0.45f, 0.9f, peso));
        if (!Vivo) yield break;
        // Levanta com a animação "getup" do próprio Digimon (se tiver); sem ela, volta para a pose parada com um pulinho.
        var duracaoLevantar = DuracaoLevantar();
        var temLevantar = duracaoLevantar > 0f;
        if (animator != null && _estadoBase != 0)
        {
            foreach (var trigger in _triggers) animator.ResetTrigger(trigger);
            if (temLevantar) animator.CrossFadeInFixedTime(EstadoLevantar, 0.1f);
            else animator.CrossFadeInFixedTime(_estadoBase, 0.2f);
        }
        var giroDeitado = corpo != null ? corpo.localRotation : Quaternion.identity;
        var levantar = temLevantar ? duracaoLevantar : 0.35f;
        for (float k = 0; k < levantar; k += Time.deltaTime)
        {
            var p = Mathf.SmoothStep(0f, 1f, k / levantar);
            if (corpo != null) corpo.localRotation = Quaternion.Slerp(giroDeitado, giroInicial, p);
            var pos = transform.position;
            pos.y = chao + (temLevantar ? 0f : _altura * 0.12f * Mathf.Sin(p * Mathf.PI)); // pulinho ao levantar (sem animação)
            MoverPara(pos);
            yield return null;
        }
        if (corpo != null) corpo.localRotation = giroInicial;
        var fim = transform.position;
        fim.y = chao;
        MoverPara(fim);
        _noAr = false;
        _fimFirmeza = Time.time + 1.2f; // não cambaleia logo depois de levantar
        if (_estado == Estado.Atordoado) _estado = Estado.Livre;
        TalvezFugir(peso);
    }

    private static readonly int EstadoLevantar = Animator.StringToHash("getup");

    private static readonly int EstadoSpecial02 = Animator.StringToHash("special02");

    /// <summary>
    /// Animação de um ataque especial sem animação própria: o primeiro especial do Digimon usa special01, o segundo
    /// usa special02 (se ele tiver essa animação), o terceiro de novo special01, e assim por diante.
    /// </summary>
    private string AnimacaoEspecial(Tecnica t)
    {
        if (_repertorio == null || animator == null || !animator.isActiveAndEnabled || !animator.HasState(0, EstadoSpecial02))
            return "special01";
        var n = 0;
        foreach (var x in _repertorio)
        {
            if (x == null || x.Basica || x.Tipo != TipoTecnica.Magica) continue;
            if (x == t) return n % 2 == 1 ? "special02" : "special01";
            n++;
        }
        return "special01";
    }

    /// <summary>Toca um estado do Animator pelo nome, se ele existir. false = não tem (usa a animação padrão).</summary>
    private bool TocarEstado(string nome)
    {
        if (string.IsNullOrEmpty(nome) || animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return false;
        var hash = Animator.StringToHash(nome);
        if (!animator.HasState(0, hash)) return false;
        animator.CrossFadeInFixedTime(hash, 0.1f);
        return true;
    }

    /// <summary>Duração da animação "getup" (levantar) deste Digimon, limitada a 0,4–1,4 s; 0 se ele não tiver.</summary>
    private float DuracaoLevantar()
    {
        if (animator == null || animator.runtimeAnimatorController == null || !animator.HasState(0, EstadoLevantar)) return 0f;
        foreach (var c in animator.runtimeAnimatorController.animationClips)
            if (c != null && c.name.StartsWith("getup")) return Mathf.Clamp(c.length * 0.9f, 0.4f, 1.4f);
        return 0.8f;
    }

    /// <summary>Técnica de longe: uma bola de energia na cor do elemento voa até o alvo.</summary>
    private IEnumerator Disparo(Tecnica t, CriaturaArena alvo)
    {
        // Esfera de energia: brilho na cor do golpe, círculo mágico girando, miolo branco, rastro e faíscas soltando.
        var bola = new GameObject("Disparo_" + t.Nome);
        _disparos.Add(bola);
        var tamanho = _altura * (0.16f + 0.14f * Forca(t)) * FxTam(t); // técnica forte = disparo maior
        var cor = t.Cor ?? CorDoElemento(t.Atributo);
        var inicio = transform.TransformPoint(PontoDisparoLocal() / Escala);
        bola.transform.position = inicio;
        var brilho = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), new Color(cor.r, cor.g, cor.b, 0.95f), inicio, tamanho * 3.2f, aditivo: true);
        brilho.transform.SetParent(bola.transform, true);
        var magia = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("magic_02"), new Color(cor.r, cor.g, cor.b, 0.9f), inicio, tamanho * 2.4f, aditivo: true);
        magia.transform.SetParent(bola.transform, true);
        var giroMagia = magia.GetComponent<OlharCamera>();
        var miolo = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_03"), EfeitosBatalha.FundoClaro ? EfeitosBatalha.Claro(cor, 1f) : new Color(1f, 1f, 1f, 0.95f), inicio, tamanho * 1.2f, aditivo: true);
        miolo.transform.SetParent(bola.transform, true);
        var rastro = bola.AddComponent<TrailRenderer>();
        rastro.time = 0.25f;
        rastro.startWidth = tamanho * 0.9f;
        rastro.endWidth = 0f;
        rastro.sharedMaterial = EfeitosBatalha.MaterialParticula();
        rastro.colorGradient = new Gradient
        {
            colorKeys = new[] { new GradientColorKey(EfeitosBatalha.Claro(cor, 0.4f), 0f), new GradientColorKey(cor, 1f) },
            alphaKeys = new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
        };
        rastro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var faiscas = EfeitosBatalha.Emitir("RastroDisparo", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = tamanho * 0.5f, Vida = 0.35f, Velocidade = tamanho * 0.6f, Taxa = 60f,
            Forma = ParticleSystemShapeType.Sphere, Raio = tamanho * 0.3f, Duracao = 4f, Textura = EfeitosBatalha.Tex("spark_04"), Giro = 200f
        }, bola.transform);
        var velocidade = Perto * 7f * FxVel(t);
        // Vai em linha reta. Quem é esperto mira onde o alvo vai estar quando o disparo chegar.
        var tempoVoo = Vector3.Distance(inicio, alvo.Centro()) / Mathf.Max(0.0001f, velocidade);
        var mira = alvo.Centro() + new Vector3(alvo._velocidade.x, 0f, alvo._velocidade.z) * tempoVoo * EspertezaLonge;
        var direcao = (mira - inicio).normalized;
        var alcance = Vector3.Distance(inicio, mira) + _altura;
        var raioAcerto = tamanho * 0.5f + alvo._altura * 0.35f * FxArea(t);
        var acertou = false;
        for (var andado = 0f; andado < alcance && alvo != null && alvo.Vivo; andado += velocidade * Time.deltaTime)
        {
            bola.transform.position += direcao * velocidade * Time.deltaTime;
            if (giroMagia != null) giroMagia.giro += 540f * Time.deltaTime;
            var perto = alvo.Centro() - bola.transform.position;
            if (perto.sqrMagnitude < raioAcerto * raioAcerto) { acertou = true; break; }
            yield return null;
        }
        if (alvo != null && alvo.Vivo && Vivo)
        {
            if (acertou) alvo.ReceberGolpe(this, t);
            else TextoDeBatalha.Mostrar(alvo.Topo(), "Miss", TextoDeBatalha.CorDefesa, 48f);
        }
        // As faíscas que já saíram terminam de sumir sozinhas (não somem junto com o disparo).
        if (faiscas != null)
        {
            faiscas.transform.SetParent(null, true);
            faiscas.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
        _disparos.Remove(bola);
        Destroy(bola);
    }

    // ------------------------------------------------------------ Defesa

    /// <summary>
    /// O inimigo começou um golpe contra mim. Um Digimon esperto reage pelo perigo: disparo → esquiva para o lado
    /// (o disparo vai reto e passa); golpe de perto → passo para trás (sai do alcance) ou guarda;
    /// golpe fraco com a vida cheia → quase não se preocupa.
    /// </summary>
    public void VerGolpeVindo(CriaturaArena atacante, Tecnica t)
    {
        if (Espelho) return; // convidado: a reação (esquiva/guarda) vem do anfitrião
        if (!Vivo || !podeLutar || _estado != Estado.Livre) return;

        // Quanto esse golpe me machuca (0 = nada, 1 = me derruba).
        var perigo = 0.5f;
        if (atacante != null && atacante.Dados != null && Dados != null)
            perigo = Mathf.Clamp01(CalculoDano.Estimar(atacante.Dados, Dados, t, atacante._bonusAtaque) / Mathf.Max(1, vidaAtual));
        var atencao = Mathf.Lerp(0.6f, 1.6f, Mathf.Clamp01(perigo * 3f)); // golpe perigoso chama mais atenção
        if (Dados != null) atencao += Dados.Amizade / 400f; // confia no Tamer: fica mais atento

        // Esquivar: depende de Speed, Brains e personalidade.
        var rapidez = Dados != null && atacante != null && atacante.Dados != null
            ? CalculoDano.Relativo(Dados.Speed, atacante.Dados.Speed) : 0.5f;
        var chanceEsquiva = (0.04f + 0.6f * Esperteza * rapidez) * atencao;
        if (Personalidade == DigimonPersonalities.Nimble) chanceEsquiva += 0.15f;
        if (!t.ADistancia) chanceEsquiva *= 0.6f; // golpe de perto é mais difícil de evitar
        if (Random.value < chanceEsquiva)
        {
            DueloRede.Reacao(this, 1, t.ADistancia, 0f);
            StartCoroutine(Esquivar(atacante, t.ADistancia));
            return;
        }

        // Defender.
        var chance = (0.05f + 0.3f * Esperteza) * atencao;
        if (Personalidade == DigimonPersonalities.Defender) chance += 0.2f;
        if (vidaAtual < vidaMaxima * 0.3f) chance += 0.1f;
        if (!t.Basica) chance += 0.05f; // técnica grande é mais fácil de ver
        if (Random.value > chance) return;
        DueloRede.Reacao(this, 2, t.ADistancia, t.ADistancia ? 1.4f : 0.9f);
        _estado = Estado.Defendendo;
        _fimDefesa = Time.time + (t.ADistancia ? 1.4f : 0.9f);
        Animar("Guard");
        EfeitosBatalha.Escudo(transform, Vector3.up * _altura * 0.5f, _altura * 1.2f, _fimDefesa - Time.time);
    }

    /// <summary>Disparo vindo: corre para o lado. Golpe de perto: dá um passo para trás, saindo do alcance.</summary>
    private IEnumerator Esquivar(CriaturaArena atacante, bool deDisparo)
    {
        _estado = Estado.Esquivando;
        var deLa = atacante != null ? transform.position - atacante.transform.position : -transform.forward;
        deLa.y = 0;
        deLa = deLa.sqrMagnitude > 1e-8f ? deLa.normalized : -transform.forward;
        var dir = deLa;
        if (deDisparo)
        {
            var lateral = Vector3.Cross(Vector3.up, deLa);
            var lado = Random.value < 0.5f ? -1f : 1f;
            if (Random.value < Esperteza)
            {
                // O disparo mira onde ele ia estar: o esperto inverte o sentido em que estava andando...
                var andando = Vector3.Dot(_velocidade, lateral);
                if (Mathf.Abs(andando) > Velocidade() * 0.3f) lado = andando > 0f ? -1f : 1f;
                // ...e, perto da borda, desvia para o lado de dentro da arena (não fica encurralado).
                var paraCentro = _centroArena - transform.position;
                paraCentro.y = 0f;
                if (_arenaDefinida && paraCentro.magnitude > _raioArena * 0.7f) lado = Vector3.Dot(lateral, paraCentro) >= 0f ? 1f : -1f;
            }
            dir = lateral * lado;
        }
        var distancia = deDisparo ? Perto * 2.2f : Perto * 1.4f;
        const float duracao = 0.25f;
        EfeitosBatalha.Poeira(transform.position, _altura * 0.6f);
        for (float k = 0; k < duracao && Vivo; k += Time.deltaTime)
        {
            MoverPara(transform.position + dir * distancia * Time.deltaTime / duracao);
            yield return null;
        }
        yield return new WaitForSeconds(0.1f);
        if (_estado == Estado.Esquivando && Vivo) _estado = Estado.Livre;
    }

    /// <summary>Move até o ponto sem sair da arena.</summary>
    private void MoverPara(Vector3 destino)
    {
        if (Espelho) return; // convidado: a posição vem do anfitrião
        if (_arenaDefinida)
        {
            var doCentro = destino - _centroArena;
            doCentro.y = 0;
            if (doCentro.magnitude > _raioArena)
                destino = _centroArena + doCentro.normalized * _raioArena + Vector3.up * (destino.y - _centroArena.y);
        }
        if (rb != null && rb.isKinematic) rb.MovePosition(destino); else transform.position = destino;
    }

    /// <summary>Um golpe chegou: desvio, defesa, crítico e dano.</summary>
    public void ReceberGolpe(CriaturaArena atacante, Tecnica t, float fracao = 1f)
    {
        if (Espelho) return; // duelo (convidado): o resultado de cada golpe vem do anfitrião (GolpeRemoto)
        ReceberGolpeInterno(atacante, t, fracao, null);
    }

    /// <param name="r">Resultado já decidido pelo anfitrião do duelo (null = decide aqui, com os sorteios).</param>
    private void ReceberGolpeInterno(CriaturaArena atacante, Tecnica t, float fracao, ResultadoGolpe r)
    {
        if (!Vivo) return;
        var a = atacante != null ? atacante.Dados : null;

        var desviou = r != null ? r.Desviou
            : a != null && Dados != null && _estado != Estado.Agindo && _estado != Estado.Atordoado && _estado != Estado.Esquivando &&
              Random.value < CalculoDano.ChanceDesvio(a, Dados, t);
        if (desviou)
        {
            if (r == null) DueloRede.Golpe(this, atacante, t, fracao, new ResultadoGolpe { Desviou = true });
            TextoDeBatalha.Mostrar(Topo(), "Miss", TextoDeBatalha.CorDefesa, 48f);
            StartCoroutine(PassoDeLado());
            Contragolpe();
            return;
        }

        int dano;
        var critico = false;
        if (r != null) { dano = r.Dano; critico = r.Critico; }
        else
        {
            if (a != null && Dados != null)
            {
                critico = Random.value < CalculoDano.ChanceCritico(a, Dados);
                dano = CalculoDano.Calcular(a, Dados, t, critico, atacante._bonusAtaque * atacante._ataqueItem);
            }
            else dano = t != null && !t.Basica ? 20 : 10; // sem ficha: valores antigos
            // Itens de batalha (Offense/Defense Disk, Protection): mais dano de quem bate, menos em quem leva.
            var fatorItens = fracao / Mathf.Max(0.1f, _defesaItem * BuffDefesa); // Guard Field: leva menos
            if (!Mathf.Approximately(fatorItens, 1f)) dano = Mathf.Max(1, Mathf.RoundToInt(dano * fatorItens));
        }
        var vaiCair = r != null ? r.Derrubou : dano >= vidaAtual; // este golpe derruba?

        var defendeu = r != null ? r.Defendeu : _estado == Estado.Defendendo;
        var corGolpe = t != null && t.Cor.HasValue ? t.Cor.Value
            : CorDoElemento(t == null || t.Basica ? (a != null ? a.Base.Atribute : DigimonAttribute.Null) : t.Atributo);
        var forte = critico || (t != null && !t.Basica && Forca(t) > 0.5f);
        if (defendeu)
        {
            dano = Mathf.Max(1, Mathf.RoundToInt(dano * 0.4f));
            TextoDeBatalha.Mostrar(Topo() + Vector3.up * _altura * 0.15f, "Guard", TextoDeBatalha.CorDefesa, 40f);
            EfeitosBatalha.Impacto(Centro(), _altura * 0.45f, new Color(0.6f, 0.85f, 1f), false);
        }
        else
        {
            if (critico) TextoDeBatalha.Mostrar(Topo() + Vector3.up * _altura * 0.15f, "Critical!", new Color(1f, 0.55f, 0.1f), 44f);
            // Impacto da técnica (Vitrine: tipo, cor e tamanho; padrão = o do elemento, "nenhum" = sem impacto).
            var corImpacto = t != null && t.CorImpacto.HasValue ? t.CorImpacto.Value : corGolpe;
            var tamImpacto = t != null ? Mathf.Clamp(t.ImpactoTamanho, 0.05f, 5f) : 1f;
            var semImpacto = t != null && t.Impacto == "nenhum";
            corGolpe = corImpacto; // faíscas também
            if (!semImpacto)
            {
                EfeitosBatalha.Impacto(Centro(), _altura * (0.5f + 0.3f * Forca(t)) * Mathf.Lerp(0.6f, 1f, fracao) * tamImpacto, corImpacto, forte);
                // Efeito pronto: o escolhido na Vitrine ou o do elemento do golpe (fogo, água, folhas...).
                var elemento = t == null || t.Basica ? (a != null ? a.Base.Atribute : DigimonAttribute.Null) : t.Atributo;
                var chave = t != null && !string.IsNullOrEmpty(t.Impacto) ? t.Impacto : VfxBatalha.Impacto(elemento);
                VfxBatalha.Tocar(chave, Centro(), Quaternion.identity, _altura * Mathf.Lerp(0.6f, 1f, fracao) * tamImpacto, null, t != null ? t.CorImpacto : null);
            }
            // Faíscas saindo do ponto do impacto.
            // Faíscas saindo pelas costas de quem levou (no sentido do golpe).
            var sentido = atacante != null ? transform.position - atacante.transform.position : -transform.forward;
            sentido.y = 0f;
            sentido = sentido.sqrMagnitude > 1e-8f ? sentido.normalized : -transform.forward;
            sentido = (sentido + Vector3.up * 0.25f).normalized;
            EfeitosBatalha.Emitir("Faiscas", Centro(), Quaternion.LookRotation(sentido), new EfeitosBatalha.Particulas
            {
                Cor = corGolpe, Tamanho = _altura * 0.1f, Vida = 0.35f, Velocidade = _altura * (forte ? 4f : 3f),
                Rajada = Mathf.RoundToInt((forte ? 30 : 14) * Mathf.Lerp(0.5f, 1f, fracao)),
                Forma = ParticleSystemShapeType.Cone, Angulo = forte ? 40f : 30f, Raio = _altura * 0.08f, Duracao = 0.1f, Gravidade = 0.5f,
                Textura = EfeitosBatalha.Tex("spark_01"), Esticar = 0.05f
            });
        }

        // Empurrão: pequeno na guarda, maior no crítico e nos golpes que tiram muito.
        var peso = Mathf.Clamp01(dano / (float)Mathf.Max(1, vidaMaxima) * 4f);
        // (golpes de perto e técnicas fortes jogam mais longe; disparos fracos quase não empurram)
        // Todo golpe empurra (até o fraco e o de longe); na guarda, menos.
        var impulso = (defendeu ? 0.6f : 1.3f + 1.8f * peso + (critico ? 0.8f : 0f) + (forte ? 0.6f : 0f)) * Mathf.Lerp(0.6f, 1f, fracao);
        if (t != null && t.Tipo == TipoTecnica.Fisica) impulso *= 1.2f;
        // Golpe forte (ou o que derruba): voa longe, quica no chão, fica caído e levanta.
        var arremessa = !defendeu && fracao > 0.5f && (forte || critico || peso > 0.55f || vaiCair);

        // Firme: DEF (golpes de perto) e SPI (técnicas de longe) dão chance de aguentar o empurrão sem ser jogado.
        // (crítico do adversário ignora o firme)
        var firme = r != null ? r.Firme : !defendeu && !critico && !vaiCair && Vivo && Random.value < ChanceFirme(atacante, t);
        if (firme)
        {
            arremessa = false;
            impulso *= 0.35f;
            TextoDeBatalha.Mostrar(Topo() + Vector3.up * _altura * 0.15f, "Firm", TextoDeBatalha.CorDefesa, 36f);
        }

        if (r == null)
        {
            if (atacante != null) atacante.CausouDano?.Invoke(Mathf.Min(dano, vidaAtual));
            ReceberDano(dano);
            if (!defendeu) StatusAoLevarGolpe(atacante, t, fracao);
            DueloRede.Golpe(this, atacante, t, fracao, new ResultadoGolpe
            {
                Dano = dano, Critico = critico, Defendeu = defendeu, Firme = firme, Derrubou = !Vivo,
            });
        }
        else if (r.Derrubou) AplicarVidaRemota(0f); // caiu no anfitrião: cai aqui também
        // Som do golpe e, às vezes, o "ai!" de quem levou.
        if (!string.IsNullOrEmpty(t?.SomImpacto)) { if (t.SomImpacto != "-") Sons.Tocar(t.SomImpacto, 0.9f); } // som escolhido na Vitrine
        else if (t != null && t.Estilo == EstiloTecnica.Bolhas && !defendeu) Sons.Tocar(Sons.Bolha, 0.9f, Random.Range(0.85f, 1.1f)); // bolha estourando no alvo
        else Sons.Golpe(peso + (forte ? 0.35f : 0f), critico, defendeu, t == null || t.Tipo == TipoTecnica.Fisica);
        if (Vivo && !defendeu && (critico || Random.value < 0.4f)) Sons.Digimon(Dados?.Base, "ouch", 0.8f);
        // Game feel: congela, treme, pisca e amassa (no nocaute quem cuida é o Morrer).
        if (Vivo) FeelBatalha.Golpe(this, (peso + (forte ? 0.35f : 0f)) * Mathf.Lerp(0.5f, 1f, fracao), critico, defendeu, corGolpe);
        if (!Vivo)
        {
            if (arremessa || fracao > 0.5f) StartCoroutine(Arremesso(atacante, impulso, 0f, true));
            return;
        }
        if (_noAr) return; // já voando: o golpe só tira vida
        if (arremessa)
        {
            StartCoroutine(Arremesso(atacante, impulso, peso, false));
            return; // o resto (cambalear/fugir) acontece quando ele levanta
        }
        StartCoroutine(Empurrao(atacante, impulso));
        if (defendeu)
        {
            Contragolpe();
            return;
        }
        if (forte || peso > 0.5f) TalvezFugir(peso);

        // Golpe forte faz cambalear (perde parte da barra de ação).
        var limite = vidaMaxima * (Personalidade == DigimonPersonalities.Durable ? 0.18f : 0.1f);
        if ((dano >= limite || critico) && Time.time > _fimFirmeza)
        {
            StopCoroutine(nameof(Cambalear));
            StartCoroutine(nameof(Cambalear));
        }
    }

    /// <summary>
    /// Defendeu ou desviou: o inimigo ficou exposto depois de errar. O esperto já sai preparando a resposta
    /// (a barra sobe e ele não perde tempo recuando).
    /// </summary>
    private void Contragolpe()
    {
        if (Espelho || !Vivo || Esperteza < 0.4f) return;
        _barraAcao = Mathf.Min(1f, _barraAcao + 0.4f * Esperteza);
        _recuarAte = 0f;
    }

    private IEnumerator Cambalear()
    {
        _estado = Estado.Atordoado;
        _barraAcao *= 0.5f;
        Animar("Damage");
        yield return new WaitForSeconds(0.45f);
        if (_estado == Estado.Atordoado && Vivo) _estado = Estado.Livre;
    }

    private IEnumerator PassoDeLado()
    {
        var lado = Vector3.Cross(Vector3.up, transform.forward) * (Random.value < 0.5f ? -1 : 1);
        for (float k = 0; k < 0.2f; k += Time.deltaTime)
        {
            var destino = transform.position + lado * Perto * 3f * Time.deltaTime;
            if (rb != null && rb.isKinematic) rb.MovePosition(destino); else transform.position = destino;
            yield return null;
        }
    }

    // ------------------------------------------------------------ Vida

    private bool _aguentou;

    /// <summary>Duelo (convidado): põe a vida na fração que o anfitrião gravou (0 = cai).</summary>
    public void AplicarVidaRemota(float fracao)
    {
        if (vidaAtual <= 0) return;
        var nova = Mathf.Clamp(Mathf.RoundToInt(vidaMaxima * Mathf.Clamp01(fracao)), 0, vidaMaxima);
        if (fracao > 0f && nova == 0) nova = 1;
        if (nova == vidaAtual) return;
        vidaAtual = nova;
        if (hpBar != null) hpBar.SetHP(vidaAtual);
        if (vidaAtual <= 0) Morrer();
    }

    public void ReceberDano(int dano)
    {
        if (vidaAtual <= 0) return;
        if (Espelho) return; // duelo (convidado): os números de dano vêm do anfitrião (DanoRemoto)
        var aguentouAntes = _aguentou;
        // Amizade alta: uma vez por luta, pode aguentar firme com 1 de vida.
        if (dano >= vidaAtual && !_aguentou && Dados != null && Dados.Amizade >= 50 && vidaAtual > 1 &&
            Random.value < Dados.Amizade / 250f)
        {
            _aguentou = true;
            dano = vidaAtual - 1;
            TextoDeBatalha.Mostrar(Topo() + Vector3.up * _altura * 0.3f, "Held on!", new Color(1f, 0.6f, 0.8f), 44f);
        }
        vidaAtual = Mathf.Max(0, vidaAtual - dano);
        if (hpBar != null) hpBar.SetHP(vidaAtual);
        if (doJogador) FeelBatalha.VidaParceiro(vidaAtual / (float)Mathf.Max(1, vidaMaxima));
        // Número maior quanto mais o golpe tirou.
        var tamanho = Mathf.Lerp(56f, 96f, Mathf.Clamp01(dano / (float)Mathf.Max(1, vidaMaxima) * 3f));
        TextoDeBatalha.Mostrar(Topo(), dano.ToString(), EhParceiro() ? TextoDeBatalha.CorDanoParceiro : TextoDeBatalha.CorDanoInimigo, tamanho);
        DueloRede.Dano(this, dano, _aguentou && !aguentouAntes);
        RecebeuDano?.Invoke(this, dano);
        if (Imortal && vidaAtual <= 0) { vidaAtual = vidaMaxima; if (hpBar != null) hpBar.SetHP(vidaAtual); } // vitrine de técnicas
        if (vidaAtual <= 0) Morrer();
    }

    private bool EhParceiro() => doJogador;

    void Morrer()
    {
        _status.Clear();
        podeLutar = false;
        _estado = Estado.Caido;
        StopAllCoroutines();
        LimparDisparos();
        Sons.Digimon(Dados?.Base, "deathknell");
        Sons.Tocar("Sons/Comum/knockdown_land", 0.7f);
        FeelBatalha.Nocaute(this);
        if (doJogador) FeelBatalha.VidaParceiro(0f);
        Derrotado?.Invoke(this);
        if (inimigo != null) inimigo.AlvoCaiu();
        if (_triggers.Contains("Down") && DuracaoLevantar() > 0f)
        {
            Animar("Down");
            StartCoroutine(Sumir(1.6f));
        }
        else if (CorpoParaTombar() != null)
        {
            // Sem uma queda de verdade (o "down" do DemiVeemon é um pulinho): o corpo tomba de costas.
            if (_triggers.Contains("Damage")) Animar("Damage");
            StartCoroutine(Tombar());
            StartCoroutine(Sumir(1.6f));
        }
        else StartCoroutine(Sumir(0f));
    }

    /// <summary>O modelo (filho do suporte) que pode girar sem mexer na física, ou null.</summary>
    private Transform CorpoParaTombar() =>
        animator != null && animator.transform != transform && animator.transform.IsChildOf(transform) ? animator.transform : null;

    /// <summary>Derrotado sem animação de queda: o corpo tomba de costas e fica deitado.</summary>
    private IEnumerator Tombar()
    {
        var corpo = CorpoParaTombar();
        if (corpo == null) yield break;
        var inicio = corpo.localRotation;
        for (float k = 0; k < 0.4f; k += Time.deltaTime)
        {
            if (corpo == null) yield break;
            var p = Mathf.SmoothStep(0f, 1f, k / 0.4f);
            corpo.localRotation = inicio * Quaternion.Euler(-80f * p, 0f, 0f);
            yield return null;
        }
        if (corpo != null) corpo.localRotation = inicio * Quaternion.Euler(-80f, 0f, 0f);
        EfeitosBatalha.Poeira(transform.position, _altura * 0.6f);
    }

    /// <summary>O inimigo caiu: comemora.</summary>
    public void Vencer()
    {
        podeLutar = false;
        if (doJogador) FeelBatalha.VidaParceiro(1f);
        StopAllCoroutines();
        LimparDisparos();
        _estado = Estado.Livre;
        StartCoroutine(Comemorar());
    }

    private void LimparDisparos()
    {
        foreach (var d in _disparos) if (d != null) Destroy(d);
        _disparos.Clear();
    }

    private void OnDestroy() => LimparDisparos();

    private IEnumerator Comemorar()
    {
        yield return new WaitForSeconds(0.5f);
        Animar("Win");
    }

    /// <summary>Derrotado: se desfaz em dados digitais (quadradinhos verdes subindo, a malha falhando e afundando).</summary>
    private IEnumerator Sumir(float espera)
    {
        if (espera > 0f) yield return new WaitForSeconds(espera);
        var verde = new Color(0.25f, 1f, 0.5f);
        EfeitosBatalha.Emitir("Dados", Centro(), Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = verde, Tamanho = _altura * 0.07f, Vida = 1.1f, Velocidade = _altura * 0.5f,
            Taxa = 70f, Rajada = 30, Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.4f,
            Duracao = 0.8f, Gravidade = -0.25f, Quadrado = true
        });
        var malhas = new List<Renderer>();
        foreach (var r in GetComponentsInChildren<Renderer>())
            if (r is SkinnedMeshRenderer || r is MeshRenderer) malhas.Add(r);
        var inicial = transform.localScale;
        const float duracao = 0.9f;
        for (float t = 0; t < duracao; t += Time.deltaTime)
        {
            var p = t / duracao;
            // Falha cada vez mais (pisca sumindo) e achata de cima para baixo.
            var visivel = Random.value > p * 0.85f;
            foreach (var r in malhas) if (r != null) r.enabled = visivel;
            transform.localScale = Vector3.Scale(inicial, new Vector3(1f + p * 0.15f, Mathf.Lerp(1f, 0.05f, p * p), 1f + p * 0.15f));
            yield return null;
        }
        Destroy(gameObject);
    }

    // ------------------------------------------------------------ Posições

    void LateUpdate()
    {
        if (Espelho && _temPoseRemota) AplicarPoseRemota(); // duelo (convidado): a posição vem do anfitrião
        if (modeloVisual != null)
            modeloVisual.position = transform.position;
    }

    private float AlturaModelo()
    {
        var ok = false;
        var b = new Bounds();
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
            if (!ok) { b = r.bounds; ok = true; } else b.Encapsulate(r.bounds);
        }
        return ok ? Mathf.Max(0.01f, b.size.y) : Perto;
    }

    public Vector3 Centro() => transform.position + Vector3.up * _altura * 0.5f;

    /// <summary>Está no meio de um golpe (do começo da técnica até voltar a ficar livre).</summary>
    public bool Agindo => _estado == Estado.Agindo;

    /// <summary>O disparo mais recente deste Digimon ainda voando (null se não houver). A câmera do especial segue ele.</summary>
    public Transform DisparoAtual
    {
        get
        {
            for (var i = _disparos.Count - 1; i >= 0; i--)
                if (_disparos[i] != null) return _disparos[i].transform;
            return null;
        }
    }
    private Vector3 Topo() => transform.position + Vector3.up * _altura * 1.05f;

    private static Color CorDoElemento(DigimonAttribute a)
    {
        switch (a)
        {
            case DigimonAttribute.Fire: return new Color(1f, 0.45f, 0.1f);
            case DigimonAttribute.Water: return new Color(0.3f, 0.7f, 1f);
            case DigimonAttribute.Plant: return new Color(0.4f, 0.9f, 0.3f);
            case DigimonAttribute.Electric: return new Color(1f, 0.95f, 0.3f);
            case DigimonAttribute.Earth: return new Color(0.7f, 0.5f, 0.3f);
            case DigimonAttribute.Wind: return new Color(0.75f, 1f, 0.9f);
            case DigimonAttribute.Light: return new Color(1f, 1f, 0.8f);
            case DigimonAttribute.Dark: return new Color(0.55f, 0.2f, 0.8f);
            case DigimonAttribute.Steel: return new Color(0.72f, 0.76f, 0.82f);
            default: return new Color(0.55f, 0.6f, 1f); // neutro: azul-lilás (branco sumia na arena branca)
        }
    }
}
