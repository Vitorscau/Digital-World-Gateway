using System;
using Niantic.Lightship.Maps.Core.Coordinates;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Colocado automaticamente em cada Digimon selvagem do mapa pelo spawner (_DigimonGOP).
/// Guarda de onde ele veio, o nível e até quando fica no mapa. Tocar nele começa a batalha.
/// </summary>
public class WildDigimon : MonoBehaviour
{
    public string SpawnId { get; private set; }
    public string Especie { get; private set; }
    public int Nivel { get; private set; }
    public DateTime DespawnUtc { get; private set; }
    public LatLng Local { get; private set; }
    public HabitatDigimon Habitat { get; private set; }
    public DigimonBase Ficha { get; private set; }
    /// <summary>Prefab usado no mapa (levado para a batalha, com os materiais certos).</summary>
    public GameObject Modelo { get; private set; }

    private _DigimonGOP _spawner;

    public TimeSpan TempoRestante => DespawnUtc - DateTime.UtcNow;

    /// <summary>O jogador está perto o bastante para batalhar?</summary>
    public bool PodeEncontrar => _spawner == null || _spawner.PodeEncontrar(this);

    public void Configurar(_DigimonGOP spawner, string spawnId, string especie, int nivel, DateTime despawnUtc,
        LatLng local, HabitatDigimon habitat, DigimonBase ficha, GameObject modelo)
    {
        _spawner = spawner;
        SpawnId = spawnId;
        Especie = especie;
        Nivel = nivel;
        DespawnUtc = despawnUtc;
        Local = local;
        Habitat = habitat;
        Ficha = ficha;
        Modelo = modelo;
        GarantirColisor();
        CorDificuldade.Aplicar(this); // anel do chão verde (fácil) a vermelho (difícil), comparado com o parceiro
    }

    /// <summary>
    /// Modelos sem colisor (ex.: Agumon, Gabumon e Koromon novos) não recebem o toque: cria uma cápsula do tamanho
    /// do modelo, um pouco mais larga para ser fácil de tocar no celular.
    /// </summary>
    private void GarantirColisor()
    {
        foreach (var c in GetComponentsInChildren<Collider>())
            if (c.enabled && !c.isTrigger) return;
        // Só o corpo (o anel do chão e as partículas não contam).
        Renderer[] rs = GetComponentsInChildren<SkinnedMeshRenderer>();
        if (rs.Length == 0) rs = GetComponentsInChildren<MeshRenderer>();
        if (rs.Length == 0) return;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        var escala = transform.lossyScale;
        var ex = Mathf.Max(1e-6f, Mathf.Abs(escala.x));
        var ey = Mathf.Max(1e-6f, Mathf.Abs(escala.y));
        var cap = gameObject.AddComponent<CapsuleCollider>();
        cap.center = transform.InverseTransformPoint(b.center);
        cap.height = b.size.y / ey;
        cap.radius = Mathf.Max(b.size.x, b.size.z) * 0.6f / ex;
    }

    /// <summary>
    /// Pés no chão: a animação de alguns modelos (ex.: Agumon_Black) mexe na posição da raiz e afundava o Digimon no
    /// mapa. Roda depois do Animator e devolve ao chão (y 0 da camada).
    /// </summary>
    private void LateUpdate()
    {
        var p = transform.localPosition;
        if (p.y < 0f) transform.localPosition = new Vector3(p.x, 0f, p.z);
    }

    private void OnMouseDown()
    {
        // Toque em cima da interface (ou com uma tela aberta) não conta.
        if (ToqueUI.Bloqueado()) return;
        TentarEncontro();
    }

    /// <summary>Começa a batalha se o jogador estiver perto; senão mostra um aviso.</summary>
    public void TentarEncontro()
    {
        if (TransicaoEncontro.Acontecendo) return; // já indo para uma batalha
        if (!PodeEncontrar)
        {
            var raio = _spawner != null ? _spawner.RaioEncontroMetros : 40f;
            AvisoNaTela.Mostrar($"{NomeExibicao} is too far away. Get within {raio:0} m to battle.");
            return;
        }

        Missoes.RegistrarEncontro(Habitat);
        if (Encontro.Iniciar(this, Ficha, Modelo)) RegistrarEncontro();
    }

    public string NomeExibicao => Ficha != null ? Ficha.Name.Trim() : Especie?.Replace("_", " ");

    /// <summary>O Digimon some do mapa para este jogador.</summary>
    public void RegistrarEncontro()
    {
        if (_spawner != null) _spawner.RegistrarEncontro(this);
    }
}
