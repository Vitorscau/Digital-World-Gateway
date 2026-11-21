using System;
using System.Collections.Generic;
using Niantic.Lightship.Maps.Core.Coordinates;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Um Encrypted Data no mapa (colocado pelo CoverageManager).
/// Tocar nele abre a tela para decifrar. Enquanto recarrega, fica roxo e gira devagar.
/// </summary>
public class PontoDados : MonoBehaviour
{
    private static readonly int CorBase = Shader.PropertyToID("_BaseColor");
    private static readonly Color Roxo = new Color(0.72f, 0.45f, 1f);

    public string Chave { get; private set; }
    public string Nome { get; private set; }
    /// <summary>Tipo do lugar no OpenStreetMap (ex.: "place_of_worship"). Vazio nos pontos extras.</summary>
    public string Tipo { get; private set; }
    public LatLng Local { get; private set; }

    private CoverageManager _gerente;
    private readonly List<(Renderer r, Color[] cores)> _renderers = new List<(Renderer, Color[])>();
    private readonly List<(Rotator rot, float velocidade)> _giros = new List<(Rotator, float)>();
    private MaterialPropertyBlock _bloco;
    private bool? _disponivelMostrado;

    public bool Disponivel => PerfilJogador.Atual.RecargaAte(Chave) == 0;

    public TimeSpan Recarga
    {
        get
        {
            var ate = PerfilJogador.Atual.RecargaAte(Chave);
            return ate == 0 ? TimeSpan.Zero : DateTimeOffset.FromUnixTimeSeconds(ate) - DateTimeOffset.UtcNow;
        }
    }

    public void Configurar(CoverageManager gerente, string chave, string nome, string tipo, LatLng local)
    {
        _gerente = gerente;
        Chave = chave;
        Nome = nome;
        Tipo = tipo;
        Local = local;

        if (UsarPassagemDeTrem) TrocarPorPassagemDeTrem();
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled) continue;
            var cores = new Color[r.sharedMaterials.Length];
            for (var i = 0; i < cores.Length; i++)
            {
                var m = r.sharedMaterials[i];
                cores[i] = m != null && m.HasProperty(CorBase) ? m.GetColor(CorBase) : Color.white;
            }
            _renderers.Add((r, cores));
        }
        foreach (var rot in GetComponentsInChildren<Rotator>()) _giros.Add((rot, rot.rotationSpeed));
        CriarAreaDeToque();
        AtualizarVisual();
        if (GetComponent<MarcadorRaid>() == null) gameObject.AddComponent<MarcadorRaid>(); // chefe de raid em cima, quando houver
    }

    // ------------------------------------------------------------ Modelo de teste: passagem de trem

    /// <summary>
    /// Teste: no lugar do cubo do Encrypted Data, uma passagem de trem abandonada (decoração do Digimon Links,
    /// em Resources/Mapa/PassagemTrem). false = volta ao modelo original.
    /// </summary>
    public static bool UsarPassagemDeTrem = false;
    private const float EscalaPassagem = 1f; // altura em relação ao modelo original (~1,4 Digimon)
    private static Material _matPassagem;

    private void TrocarPorPassagemDeTrem()
    {
        var prefab = Resources.Load<GameObject>("Mapa/PassagemTrem/farm_item_08");
        if (prefab == null) return;
        // Tamanho e base do modelo original (para a passagem ocupar o mesmo lugar).
        var ok = false;
        var limites = new Bounds();
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (!ok) { limites = r.bounds; ok = true; }
            else limites.Encapsulate(r.bounds);
            r.enabled = false;
        }
        foreach (var rot in GetComponentsInChildren<Rotator>()) rot.enabled = false; // a passagem não gira
        var altura = ok ? Mathf.Max(limites.size.y, 0.01f) : 10f;
        var baseY = ok ? limites.min.y : transform.position.y;

        var passagem = Instantiate(prefab, transform);
        passagem.name = "PassagemTrem";
        passagem.transform.rotation = prefab.transform.rotation; // mantém a rotação de importação do FBX (Z para cima)
        // Material sem luz do jogo com a textura do modelo em versão mais clara e saturada (a original é apagada e o
        // material importado do FBX saía todo preto).
        if (_matPassagem == null)
            _matPassagem = Formas.MaterialSemLuz(Color.white, Resources.Load<Texture2D>("Mapa/PassagemTrem/farm_item_08_vibrante")
                ?? Resources.Load<Texture2D>("Mapa/PassagemTrem/farm_item_08"));
        foreach (var r in passagem.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterials = new[] { _matPassagem };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        passagem.transform.localScale = Vector3.one;
        var b = Limites(passagem);
        var k = altura * EscalaPassagem / Mathf.Max(0.0001f, b.size.y);
        passagem.transform.localScale = Vector3.one * k; // b já é medido no mundo (com a escala do ponto)
        b = Limites(passagem);
        passagem.transform.position += new Vector3(transform.position.x - b.center.x, baseY - b.min.y, transform.position.z - b.center.z);
    }

    private static Bounds Limites(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        for (var i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    /// <summary>Caixa de toque em volta do modelo inteiro (o modelo não tem collider).</summary>
    private void CriarAreaDeToque()
    {
        if (GetComponent<Collider>() != null) return;
        var ok = false;
        var limites = new Bounds();
        foreach (var mf in GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var b = mf.sharedMesh.bounds;
            for (var i = 0; i < 8; i++)
            {
                var canto = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var local = transform.InverseTransformPoint(mf.transform.TransformPoint(canto));
                if (!ok) { limites = new Bounds(local, Vector3.zero); ok = true; }
                else limites.Encapsulate(local);
            }
        }
        if (!ok) return;
        var caixa = gameObject.AddComponent<BoxCollider>();
        caixa.center = limites.center;
        caixa.size = limites.size * 1.2f; // um pouco maior: mais fácil de acertar com o dedo
    }

    /// <summary>Azul quando pode decifrar; roxo e mais lento enquanto recarrega (como os PokéStops).</summary>
    public void AtualizarVisual()
    {
        var disponivel = Disponivel;
        if (_disponivelMostrado == disponivel) return;
        _disponivelMostrado = disponivel;

        _bloco ??= new MaterialPropertyBlock();
        foreach (var (r, cores) in _renderers)
        {
            if (r == null) continue;
            for (var i = 0; i < cores.Length; i++)
            {
                r.GetPropertyBlock(_bloco, i);
                // Disponível: tingido com a cor da categoria do lugar (mercado verde, farmácia ciano...). Recarregando: roxo.
                var cat = CategoriaDados.De(Tipo);
                var c = cores[i];
                var cor = c;
                if (cat != CategoriaDados.Geral)
                {
                    // Pinta com a cor da categoria (em vez de multiplicar pelo lilás do modelo, que deixava todos
                    // parecidos), mantendo o claro e escuro do modelo.
                    var luz = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    var forte = cat.Cor * Mathf.Lerp(0.5f, 1.3f, luz);
                    forte.a = c.a;
                    cor = Color.Lerp(c, forte, UsarPassagemDeTrem ? 0.6f : 0.92f);
                }
                _bloco.SetColor(CorBase, disponivel ? cor : c * Roxo);
                r.SetPropertyBlock(_bloco, i);
            }
        }
        foreach (var (rot, velocidade) in _giros)
            if (rot != null) rot.rotationSpeed = disponivel ? velocidade : velocidade * 0.25f;
    }

    private void OnMouseDown()
    {
        // Toque em cima da interface (ou com uma tela aberta) não conta.
        if (ToqueUI.Bloqueado()) return;
        if (_gerente != null) _gerente.Tocar(this);
    }
}
