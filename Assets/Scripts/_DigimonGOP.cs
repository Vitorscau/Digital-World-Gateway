using System;
using System.Collections.Generic;
using System.Text;
using Niantic.Lightship.Maps;
using Niantic.Lightship.Maps.Core;
using Niantic.Lightship.Maps.Core.Coordinates;
using Niantic.Lightship.Maps.MapLayers.Components;
using UnityEngine;

/// <summary>
/// Spawn de Digimons no estilo Pokémon GO.
///
/// - O mundo é dividido numa grade fixa. Cada célula tem alguns pontos de spawn em lugares fixos,
///   calculados a partir das coordenadas (iguais para todo mundo, sem servidor).
/// - Cada ponto fica ativo por alguns minutos a cada ciclo (ex.: 30 min por hora), num horário próprio.
/// - O Digimon de cada ponto é sorteado pelo ponto + ciclo: quem estiver ali na mesma hora vê o mesmo Digimon.
/// - O sorteio respeita o habitat do lugar (água, parque, cidade), o período do dia e o peso de cada Digimon.
/// - Só aparecem os pontos dentro do raio de visão. Depois de um encontro, o Digimon some para este jogador.
/// </summary>
public class _DigimonGOP : MonoBehaviour
{
    public static _DigimonGOP Instance { get; private set; }

    [SerializeField] private LightshipMapView lightshipMapView;
    public Camera _mapCamera;

    [Header("Tabela de spawn")]
    [SerializeField] private List<GameObjectProbability> digimonLayers = new List<GameObjectProbability>();

    [Header("Pontos de spawn")]
    [Tooltip("Tamanho da célula da grade (metros no equador; ~70 m no sul do Brasil).")]
    [SerializeField] private float tamanhoCelula = 80f;
    [Tooltip("Muda todos os pontos e sorteios do mundo. Todos os jogadores precisam usar o mesmo valor.")]
    [SerializeField] private int sementeDoMundo = 2024;

    // Densidade, tempo e raio visível vêm da ConfigSpawn (Tools/Digimon Nexus/Controle de Spawn).
    private static int pontosPorCelula => Mathf.Clamp(ConfigSpawn.Atual.pontosPorCelula, 1, 6);
    private static float chanceDePonto => Mathf.Clamp01(ConfigSpawn.Atual.chanceDePonto);
    private static int cicloMinutos => Mathf.Max(1, ConfigSpawn.Atual.cicloMinutos);
    private static int duracaoMinutos => Mathf.Clamp(ConfigSpawn.Atual.duracaoMinutos, 1, cicloMinutos);
    private static float raioVisivelMetros => Mathf.Max(20f, ConfigSpawn.Atual.raioVisivelMetros);

    [Header("Tempo")]
    [SerializeField] private int horaInicioDoDia = 6;
    [SerializeField] private int horaFimDoDia = 18;

    [Header("Distâncias")]
    [Tooltip("Se ligado, só dá para batalhar com Digimons dentro do raio de encontro. Desligado: qualquer Digimon visível.")]
    [SerializeField] private bool exigirDistanciaParaBatalhar = false;
    [Tooltip("Distância máxima para tocar no Digimon e começar o encontro (se a opção acima estiver ligada).")]
    [SerializeField] private float raioEncontroMetros = 40f;
    [SerializeField] private float intervaloAtualizacao = 1f;

    private class Ativo
    {
        public WildDigimon Wild;
        public LayerGameObjectPlacement Layer;
        public DateTime Fim;
        public bool Visto;
    }

    private const string PrefsVistos = "DigimonNexus.SpawnsVistos";
    private readonly Dictionary<string, Ativo> _ativos = new Dictionary<string, Ativo>();
    private readonly Dictionary<string, long> _vistos = new Dictionary<string, long>();
    private readonly List<string> _remover = new List<string>();
    private readonly List<GameObjectProbability> _candidatos = new List<GameObjectProbability>();
    private readonly List<float> _pesos = new List<float>();
    private float _proximaAtualizacao;

    public float RaioEncontroMetros => raioEncontroMetros;
    public LightshipMapView MapView => lightshipMapView;

    /// <summary>As espécies da tabela de spawn (as que aparecem no mapa).</summary>
    public IEnumerable<DigimonBase> Especies
    {
        get
        {
            foreach (var e in _tabela.Count > 0 ? _tabela : digimonLayers)
            {
                if (e == null) continue;
                var ficha = e.digimon != null ? e.digimon : e.gameObjectPlacement != null ? CatalogoDigimon.Buscar(e.gameObjectPlacement.Name) : null;
                if (ficha != null) yield return ficha;
            }
        }
    }

    /// <summary>Digimons visíveis agora (para uma lista de "por perto", por exemplo).</summary>
    public IEnumerable<WildDigimon> Visiveis
    {
        get
        {
            foreach (var a in _ativos.Values)
                if (a.Wild != null) yield return a.Wild;
        }
    }

    private void Awake()
    {
        Instance = this;
        if (lightshipMapView == null) lightshipMapView = FindFirstObjectByType<LightshipMapView>();
        CarregarVistos();
        MontarTabela();
    }

    // ------------------------------------------------------------------ Tabela (cena + fichas)

    [Header("Todos os Digimon com ficha")]
    [Tooltip("Também sorteia os Digimon que têm ficha em Resources/Digimons mas não estão na tabela acima.")]
    [SerializeField] private bool incluirTodasAsFichas = true;

    private readonly List<GameObjectProbability> _tabela = new List<GameObjectProbability>();

    /// <summary>
    /// A tabela da cena mais uma entrada para cada ficha que ainda não está nela. Peso, habitat, período e nível de
    /// todas vêm da ConfigSpawn (Tools/Digimon Nexus/Controle de Spawn); a tabela da cena só diz que camada
    /// coloca o modelo.
    /// </summary>
    private void MontarTabela()
    {
        _tabela.Clear();
        var cfg = ConfigSpawn.Atual;
        foreach (var e in digimonLayers)
        {
            if (e == null) continue;
            var ficha = e.digimon != null ? e.digimon : e.gameObjectPlacement != null ? CatalogoDigimon.Buscar(e.gameObjectPlacement.Name) : null;
            if (ficha == null) continue; // camada sem ficha (genérica): não sorteia
            cfg.Aplicar(e, ficha);
            _tabela.Add(e);
        }
        if (!incluirTodasAsFichas) return;

        // Uma camada da cena serve de "anfitriã" para colocar os modelos no mapa.
        LayerGameObjectPlacement anfitria = null;
        var naTabela = new HashSet<string>();
        foreach (var e in digimonLayers)
        {
            if (e?.gameObjectPlacement == null) continue;
            if (anfitria == null) anfitria = e.gameObjectPlacement;
            naTabela.Add(CatalogoDigimon.Normalizar(e.gameObjectPlacement.Name));
            if (e.digimon != null) naTabela.Add(CatalogoDigimon.Normalizar(e.digimon.name));
        }
        if (anfitria == null) return;

        var fichas = new List<DigimonBase>(CatalogoDigimon.Todos);
        fichas.Sort((a, b) => string.CompareOrdinal(a.name, b.name)); // ordem fixa: o sorteio é igual para todos
        var vistas = new HashSet<DigimonBase>();
        foreach (var f in fichas)
        {
            if (!CatalogoDigimon.Disponivel(f) || !vistas.Add(f)) continue;
            if (naTabela.Contains(CatalogoDigimon.Normalizar(f.name)) || naTabela.Contains(CatalogoDigimon.Normalizar(f.Name ?? ""))) continue;
            var e = new GameObjectProbability { gameObjectPlacement = anfitria, digimon = f, modeloExtra = f.Prefab, probability = 1f };
            cfg.Aplicar(e, f);
            _tabela.Add(e);
        }
    }

    /// <summary>Relê a ConfigSpawn (a ferramenta chama quando algo muda com o jogo rodando).</summary>
    public void RecarregarTabela() => MontarTabela();

    /// <summary>Tira todos os Digimon do mapa para sortear de novo com as regras atuais.</summary>
    public void RespawnarTudo()
    {
        _remover.Clear();
        _remover.AddRange(_ativos.Keys);
        foreach (var id in _remover) Remover(id);
        _proximaAtualizacao = 0f;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (lightshipMapView == null || Time.unscaledTime < _proximaAtualizacao) return;
        _proximaAtualizacao = Time.unscaledTime + intervaloAtualizacao;
        Atualizar(DateTime.UtcNow);
    }

    // ------------------------------------------------------------------ Spawn

    private LatLng? _ultimaPosicao;
    private float _metrosPendentes;

    /// <summary>Conta a distância andada (para missões). Saltos grandes (GPS pulando) não contam.</summary>
    private void ContarCaminhada(LatLng centro)
    {
        if (_ultimaPosicao.HasValue)
        {
            var d = (float)LightshipMapView.DistanceMeters(_ultimaPosicao.Value, centro);
            if (d < 80f * intervaloAtualizacao) _metrosPendentes += d;
        }
        _ultimaPosicao = centro;
        if (_metrosPendentes < 25f) return;
        var metros = Mathf.FloorToInt(_metrosPendentes);
        _metrosPendentes -= metros;
        PerfilJogador.Atual.metrosAndados += metros;
        GanharXpAndando(metros);
        Missoes.RegistrarCaminhada(metros); // já salva o perfil
    }

    [Header("Caminhada")]
    [Tooltip("A cada tantos metros andados na vida real, o Tamer ganha EXP.")]
    [SerializeField] private int metrosPorRecompensa = 100;
    [SerializeField] private int xpTamerPorRecompensa = 10;

    /// <summary>Andar na vida real dá EXP ao Tamer (o parceiro não tem EXP: cresce com treino e batalhas).</summary>
    private void GanharXpAndando(int metros)
    {
        var perfil = PerfilJogador.Atual;
        perfil.metrosParaXp += metros;
        var vezes = metrosPorRecompensa > 0 ? perfil.metrosParaXp / metrosPorRecompensa : 0;
        if (vezes <= 0) return;
        perfil.metrosParaXp -= vezes * metrosPorRecompensa;
        var xpTamer = PerfilJogador.XpTamer(xpTamerPorRecompensa * vezes);
        perfil.GanharXp(xpTamer);
        AvisoNaTela.Mostrar($"Walk: +{xpTamer} EXP Tamer");
        if (!TelaFigma.AlgumaAberta) TelaLevelUp.MostrarSePreciso();
    }

    private void Atualizar(DateTime agoraUtc)
    {
        foreach (var a in _ativos.Values) a.Visto = false;

        var centro = lightshipMapView.MapCenter;
        ContarCaminhada(centro);
        var cx = WebMercator.ToMercX(centro.Longitude);
        var cy = WebMercator.ToMercY(centro.Latitude);
        var cosLat = Math.Cos(centro.Latitude * Math.PI / 180.0);
        var raioMerc = raioVisivelMetros / Math.Max(0.05, cosLat);
        var cel = Math.Max(10.0, tamanhoCelula);
        var minutoAgora = (long)Math.Floor((agoraUtc - DateTime.UnixEpoch).TotalMinutes);
        var ehDia = EhDia(DateTime.Now.Hour);
        var ciclo = Math.Max(1, cicloMinutos);
        var duracao = Mathf.Clamp(duracaoMinutos, 1, ciclo);

        var ix0 = (long)Math.Floor((cx - raioMerc) / cel);
        var ix1 = (long)Math.Floor((cx + raioMerc) / cel);
        var iy0 = (long)Math.Floor((cy - raioMerc) / cel);
        var iy1 = (long)Math.Floor((cy + raioMerc) / cel);

        // Prólogo (infestação de Kuramon): só Kuramons, em volta do Tamer. O resto do mapa volta depois da missão.
        var infestacao = Missoes.InfestacaoKuramon;
        if (infestacao) { AtualizarInfestacao(agoraUtc, centro); ix1 = ix0 - 1; }

        for (var ix = ix0; ix <= ix1; ix++)
        for (var iy = iy0; iy <= iy1; iy++)
        for (var s = 0; s < pontosPorCelula; s++)
        {
            // 1) O ponto existe? Onde fica? (fixo para sempre)
            if (U(Hash(ix, iy, s, 0)) >= chanceDePonto) continue;
            var mx = (ix + U(Hash(ix, iy, s, 1))) * cel;
            var my = (iy + U(Hash(ix, iy, s, 2))) * cel;
            var local = new LatLng(WebMercator.ToLat(my), WebMercator.ToLng(mx));
            if (LightshipMapView.DistanceMeters(centro, local) > raioVisivelMetros) continue;

            // 2) Está ativo agora? Cada ponto tem seu próprio minuto de início dentro do ciclo.
            var inicio = (long)(Hash(ix, iy, s, 3) % (ulong)ciclo);
            var t = minutoAgora - inicio;
            var cicloAtual = FloorDiv(t, ciclo);
            if (t - cicloAtual * ciclo >= duracao) continue;

            var id = $"{ix}_{iy}_{s}_{cicloAtual}";
            if (_vistos.ContainsKey(id)) continue;
            if (_ativos.TryGetValue(id, out var existente))
            {
                existente.Visto = true;
                continue;
            }

            // 3) Que Digimon? Depende do lugar (habitat), do período e do sorteio deste ciclo.
            var superficie = lightshipMapView.GetSurface(local);
            if (superficie == MapSurface.Unknown) continue; // mapa dessa área ainda carregando
            var habitat = superficie == MapSurface.Water ? HabitatDigimon.Agua
                : superficie == MapSurface.Park ? HabitatDigimon.Parque
                : HabitatDigimon.Urbano;

            var entrada = Sortear(habitat, ehDia, U(Hash(ix, iy, s, 4, cicloAtual)));
            if (entrada == null) continue;

            var fim = DateTime.UnixEpoch.AddMinutes(cicloAtual * ciclo + inicio + duracao);
            Instanciar(id, local, habitat, entrada, Hash(ix, iy, s, 5, cicloAtual), Hash(ix, iy, s, 6, cicloAtual), fim);
        }

        if (!infestacao) AtualizarDigilure(agoraUtc, centro, ehDia);

        // 4) Some com o que saiu do raio, acabou o tempo ou já foi encontrado.
        _remover.Clear();
        foreach (var kv in _ativos)
            if (!kv.Value.Visto || kv.Value.Fim <= agoraUtc || kv.Value.Wild == null || _vistos.ContainsKey(kv.Key))
                _remover.Add(kv.Key);
        foreach (var id in _remover) Remover(id);
    }

    // ------------------------------------------------------------------ Infestação de Kuramon (prólogo)

    // Sempre há KuramonsPerto Kuramons a 15-45 m do Tamer. Deletado um, outro surge no lugar (nova "geração").
    private const int KuramonsPerto = 4;
    private readonly int[] _geracaoKura = new int[KuramonsPerto];
    private readonly Dictionary<string, LatLng> _locaisKura = new Dictionary<string, LatLng>();

    private GameObjectProbability EntradaDaEspecie(string especie)
    {
        if (_tabela.Count == 0) MontarTabela();
        var alvo = CatalogoDigimon.Normalizar(especie);
        foreach (var e in _tabela)
        {
            if (e?.gameObjectPlacement == null) continue;
            var nome = e.digimon != null ? e.digimon.name : e.gameObjectPlacement.Name;
            if (CatalogoDigimon.Normalizar(nome) == alvo) return e;
        }
        return null;
    }

    private void AtualizarInfestacao(DateTime agoraUtc, LatLng centro)
    {
        var entrada = EntradaDaEspecie(Missoes.EspecieInfestacao);
        if (entrada == null) return;
        var cosLat = Math.Max(0.05, Math.Cos(centro.Latitude * Math.PI / 180.0));
        for (var k = 0; k < KuramonsPerto; k++)
        {
            var id = $"kura_{k}_{_geracaoKura[k]}";
            while (_vistos.ContainsKey(id)) id = $"kura_{k}_{++_geracaoKura[k]}"; // esse já foi encontrado: vem outro
            if (_ativos.TryGetValue(id, out var existente))
            {
                // Ficou para trás (o Tamer andou): some agora e reaparece perto na próxima atualização.
                if (existente.Wild != null && LightshipMapView.DistanceMeters(centro, existente.Wild.Local) <= raioVisivelMetros * 0.8f) existente.Visto = true;
                else _locaisKura.Remove(id);
                continue;
            }

            // Em volta de onde o Tamer está agora (um em cada quadrante).
            if (!_locaisKura.TryGetValue(id, out var local))
            {
                var ang = (k * 90.0 + UnityEngine.Random.Range(10f, 80f)) * Math.PI / 180.0;
                var dist = UnityEngine.Random.Range(15f, 45f);
                local = new LatLng(centro.Latitude + Math.Sin(ang) * dist / 111320.0,
                                   centro.Longitude + Math.Cos(ang) * dist / (111320.0 * cosLat));
                _locaisKura[id] = local;
            }
            // O Tamer se afastou: ele reaparece perto na próxima atualização.
            if (LightshipMapView.DistanceMeters(centro, local) > raioVisivelMetros * 0.8f) { _locaisKura.Remove(id); continue; }
            var h = (ulong)UnityEngine.Random.Range(0, int.MaxValue);
            Instanciar(id, local, HabitatDigimon.Urbano, entrada, h, h * 31UL + 7UL, agoraUtc.AddHours(1));
        }
    }

    // ------------------------------------------------------------------ Digilure

    // Com o Digilure ativo, a cada 90 s surge um Digimon a 12-40 m do jogador, que fica 6 min (~4 ao mesmo tempo).
    private const int LureIntervaloSeg = 90, LureDuracaoSeg = 6 * 60;
    private readonly Dictionary<string, LatLng> _locaisLure = new Dictionary<string, LatLng>();

    /// <summary>Quantos Digimon do Digilure estão no mapa agora.</summary>
    public int DigimonsDoLure
    {
        get { var n = 0; foreach (var k in _ativos.Keys) if (k.StartsWith("lure_")) n++; return n; }
    }

    private void AtualizarDigilure(DateTime agoraUtc, LatLng centro, bool ehDia)
    {
        var fimLure = PerfilJogador.Atual.digilureAte;
        if (fimLure <= 0) return;
        var inicioLure = fimLure - Itens.DigilureSegundos;
        var agora = (long)(agoraUtc - DateTime.UnixEpoch).TotalSeconds;
        if (agora < inicioLure || agora >= fimLure + LureDuracaoSeg) return;

        var ultimo = (Math.Min(agora, fimLure - 1) - inicioLure) / LureIntervaloSeg;
        for (var k = Math.Max(0, ultimo - LureDuracaoSeg / LureIntervaloSeg); k <= ultimo; k++)
        {
            var nasce = inicioLure + k * LureIntervaloSeg;
            var some = nasce + LureDuracaoSeg;
            if (nasce > agora || some <= agora) continue;
            var id = $"lure_{fimLure}_{k}";
            if (_vistos.ContainsKey(id)) continue;
            if (_ativos.TryGetValue(id, out var existente)) { existente.Visto = true; continue; }

            // O lugar é sorteado em volta de onde o jogador está quando ele surge (e fica ali).
            if (!_locaisLure.TryGetValue(id, out var local))
            {
                var ang = U(Hash(fimLure, k, 77, 1)) * Math.PI * 2.0;
                var dist = 12.0 + U(Hash(fimLure, k, 77, 2)) * 28.0;
                var cosLat = Math.Max(0.05, Math.Cos(centro.Latitude * Math.PI / 180.0));
                local = new LatLng(centro.Latitude + Math.Sin(ang) * dist / 111320.0,
                                   centro.Longitude + Math.Cos(ang) * dist / (111320.0 * cosLat));
                _locaisLure[id] = local;
            }
            if (LightshipMapView.DistanceMeters(centro, local) > raioVisivelMetros) continue;

            var superficie = lightshipMapView.GetSurface(local);
            var habitat = superficie == MapSurface.Water ? HabitatDigimon.Agua
                : superficie == MapSurface.Park ? HabitatDigimon.Parque
                : HabitatDigimon.Urbano;
            var entrada = Sortear(habitat, ehDia, U(Hash(fimLure, k, 77, 3)));
            if (entrada == null) entrada = Sortear(HabitatDigimon.Urbano, ehDia, U(Hash(fimLure, k, 77, 3)));
            if (entrada == null) continue;
            var fim = DateTime.UnixEpoch.AddSeconds(some);
            if (Instanciar(id, local, habitat, entrada, Hash(fimLure, k, 77, 4), Hash(fimLure, k, 77, 5), fim))
                EfeitoSurgirLure(_ativos[id].Wild.transform.position);
        }
    }

    /// <summary>Brilho roxo onde um Digimon do Digilure aparece.</summary>
    private static void EfeitoSurgirLure(Vector3 pos)
    {
        var go = new GameObject("SurgirLure");
        go.transform.position = pos + Vector3.up * 0.2f;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 0.6f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.35f, 1f), new Color(1f, 0.7f, 1f));
        main.gravityModifier = -0.3f;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var em = ps.emission;
        em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Sphere;
        forma.radius = 0.5f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
        r.material.SetColor("_BaseColor", Color.white);
        ps.Play();
    }

    /// <summary>Coloca um Digimon selvagem no mapa (pontos da grade e do Digilure). Retorna false se não deu.</summary>
    private bool Instanciar(string id, LatLng local, HabitatDigimon habitat, GameObjectProbability entrada, ulong hashNivel, ulong hashGiro, DateTime fim)
    {
        {
            var nivelMin = Mathf.Min(entrada.nivel.x, entrada.nivel.y);
            var nivelMax = Mathf.Max(entrada.nivel.x, entrada.nivel.y);
            var nivel = nivelMin + (int)(hashNivel % (ulong)(nivelMax - nivelMin + 1));
            var giro = Quaternion.Euler(0f, (float)(U(hashGiro) * 360.0), 0f);

            // Entradas das fichas trazem o próprio modelo; as da cena usam o da camada.
            var modelo = entrada.modeloExtra != null ? entrada.modeloExtra : entrada.gameObjectPlacement.Prefab;
            var especie = entrada.modeloExtra != null && entrada.digimon != null ? entrada.digimon.name : entrada.gameObjectPlacement.Name;
            var go = entrada.gameObjectPlacement.PlaceInstance(modelo, local, giro, $"{especie}_{id}");
            if (go == null) return false;
            var wild = go.GetComponent<WildDigimon>();
            if (wild == null) wild = go.AddComponent<WildDigimon>();
            var ficha = entrada.digimon != null ? entrada.digimon : CatalogoDigimon.Buscar(especie);
            // Modelos que vêm direto do FBX (Agumon, Gabumon, Veemon, Yokomon...) não têm controlador: usa o da ficha,
            // como a batalha e a tela de cuidado já fazem.
            var anim = go.GetComponentInChildren<Animator>();
            if (anim != null && anim.runtimeAnimatorController == null && ficha != null && ficha.Animator != null)
                anim.runtimeAnimatorController = ficha.Animator.runtimeAnimatorController;
            // "Nível" do selvagem = quanto ele já cresceu no estágio (sem nível visível, estilo Next Order). No começo
            // os selvagens não passam muito da força do parceiro (comparada na curva do estágio do selvagem).
            var parceiro = PerfilJogador.Atual.Parceiro;
            if (parceiro != null && ficha != null)
                nivel = Mathf.Clamp(nivel, 1, Mathf.Max(nivelMin, CrescimentoDigimon.NivelNoEstagio(parceiro, ficha.Stage) + 4));
            // Mesmo tamanho do parceiro: régua de tamanhos (altura do modelo x Ajuste). Sem parceiro ainda no mapa,
            // fica só o Ajuste sobre o tamanho do prefab.
            if (DigimonController.AlturaMundoReferencia > 0f) DigimonController.AjustarAlturaSelvagem(go, ficha);
            else { go.transform.localScale *= DigimonVisual.Ajuste(ficha); DigimonVisual.AjustarRipple(go, ficha); }
            wild.Configurar(this, id, especie, nivel, fim, local, habitat, ficha, modelo);
            _ativos[id] = new Ativo { Wild = wild, Layer = entrada.gameObjectPlacement, Fim = fim, Visto = true };
            return true;
        }
    }

    /// <summary>Para testes: sorteia como no mapa (sorteio de 0 a 1).</summary>
    public GameObjectProbability SortearParaTeste(HabitatDigimon habitat, bool ehDia, double sorteio) => Sortear(habitat, ehDia, sorteio);

    private GameObjectProbability Sortear(HabitatDigimon habitat, bool ehDia, double sorteio)
    {
        _candidatos.Clear();
        _pesos.Clear();
        var total = 0f;
        var nivelTamer = PerfilJogador.Atual.nivel;
        if (_tabela.Count == 0) MontarTabela();
        foreach (var e in _tabela)
        {
            if (e == null || e.gameObjectPlacement == null) continue;
            var peso = ConfigSpawn.Peso(e, habitat, ehDia, nivelTamer); // mesma regra da prévia da ferramenta
            peso *= EventosJogo.MultSpawn(e.digimon); // eventos: espécies/elementos em destaque aparecem mais
            if (peso <= 0f) continue;
            _candidatos.Add(e);
            _pesos.Add(peso);
            total += peso;
        }
        if (total <= 0f) return null;

        var alvo = sorteio * total;
        for (var i = 0; i < _candidatos.Count; i++)
        {
            alvo -= _pesos[i];
            if (alvo < 0) return _candidatos[i];
        }
        return _candidatos[_candidatos.Count - 1];
    }

    private void Remover(string id)
    {
        if (!_ativos.TryGetValue(id, out var a)) return;
        if (a.Wild != null) a.Layer.RemoveInstance(a.Wild.gameObject);
        _ativos.Remove(id);
    }

    private bool EhDia(int hora) =>
        horaInicioDoDia <= horaFimDoDia
            ? hora >= horaInicioDoDia && hora < horaFimDoDia
            : hora >= horaInicioDoDia || hora < horaFimDoDia;

    // ------------------------------------------------------------------ Encontros

    /// <summary>O jogador está perto o bastante para começar o encontro?</summary>
    public bool PodeEncontrar(WildDigimon wild) =>
        wild != null && !exigirDistanciaParaBatalhar ||
        wild != null && lightshipMapView != null &&
        LightshipMapView.DistanceMeters(lightshipMapView.MapCenter, wild.Local) <= raioEncontroMetros;

    /// <summary>Marca o Digimon como encontrado: ele some para este jogador até o fim do tempo dele.</summary>
    public void RegistrarEncontro(WildDigimon wild)
    {
        if (wild == null || string.IsNullOrEmpty(wild.SpawnId)) return;
        _vistos[wild.SpawnId] = new DateTimeOffset(wild.DespawnUtc, TimeSpan.Zero).ToUnixTimeSeconds();
        SalvarVistos();
    }

    private void CarregarVistos()
    {
        _vistos.Clear();
        var agora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        foreach (var item in PlayerPrefs.GetString(PrefsVistos, "").Split(';'))
        {
            var partes = item.Split('|');
            if (partes.Length == 2 && long.TryParse(partes[1], out var fim) && fim > agora)
                _vistos[partes[0]] = fim;
        }
    }

    private void SalvarVistos()
    {
        var agora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var sb = new StringBuilder();
        foreach (var kv in _vistos)
        {
            if (kv.Value <= agora) continue;
            if (sb.Length > 0) sb.Append(';');
            sb.Append(kv.Key).Append('|').Append(kv.Value);
        }
        PlayerPrefs.SetString(PrefsVistos, sb.ToString());
        PlayerPrefs.Save();
    }

    // ------------------------------------------------------------------ Sorteio determinístico

    private ulong Hash(long a, long b, long c, long d, long e = 0)
    {
        var h = Mix((ulong)(uint)sementeDoMundo);
        h = Mix(h ^ (ulong)a);
        h = Mix(h ^ (ulong)b);
        h = Mix(h ^ (ulong)c);
        h = Mix(h ^ (ulong)d);
        return Mix(h ^ (ulong)e);
    }

    // SplitMix64: mesmo resultado em qualquer aparelho.
    private static ulong Mix(ulong z)
    {
        z += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    private static double U(ulong h) => (h >> 11) * (1.0 / (1UL << 53));

    private static long FloorDiv(long a, long b)
    {
        var q = a / b;
        if ((a % b != 0) && ((a < 0) != (b < 0))) q--;
        return q;
    }

    private void OnValidate()
    {
        raioEncontroMetros = Mathf.Max(1f, raioEncontroMetros);
    }
}
