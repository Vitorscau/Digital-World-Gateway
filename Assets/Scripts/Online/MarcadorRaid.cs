using UnityEngine;

/// <summary>
/// No Encrypted Data com raid ativa: um portal digital (rasgo ciano na dimensão) de pé em cima do ponto, virado
/// para a câmera, soltando quadradinhos de dados, com um anel pulsando no chão. Some quando a raid acaba.
/// Adicionado pelo PontoDados.
/// </summary>
public class MarcadorRaid : MonoBehaviour
{
    private static readonly Color Ciano = new Color(0.3f, 0.9f, 1f);

    private PontoDados _ponto;
    private string _raidId;
    private LineRenderer _anel;
    private float _proximaVerificacao;
    private float _raio = 20f;

    private void Start() => _ponto = GetComponent<PontoDados>();

    private void Update()
    {
        if (_ponto == null) return;
        if (Time.unscaledTime > _proximaVerificacao)
        {
            _proximaVerificacao = Time.unscaledTime + 10f;
            var raid = Raids.NoPonto(_ponto.Chave, _ponto.Nome);
            if (raid?.Id != _raidId) Trocar(raid);
        }
        AnimarPortal();
        if (_anel != null)
        {
            var pulso = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f);
            var c = Ciano;
            c.a = 0.5f + 0.4f * pulso;
            _anel.startColor = _anel.endColor = c;
            var r = _raio * (1f + 0.08f * pulso);
            var centro = transform.position + Vector3.up * 0.3f;
            for (var i = 0; i < _anel.positionCount; i++)
            {
                var a = i * Mathf.PI * 2f / _anel.positionCount;
                _anel.SetPosition(i, centro + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
            }
            _anel.widthMultiplier = r * 0.06f;
        }
    }

    // ------------------------------------------------------------ Portal digital

    private Transform _portal, _disco;
    private float _tamanhoDisco;
    private static Material _matPortal, _matParticula;

    /// <summary>
    /// Portal de pé, virado para a câmera: um quad com o shader Digimon/PortalDigital (anel, blocos de pixel,
    /// circuito girando e o centro branco) e partículas quadradas saindo da borda.
    /// </summary>
    private void CriarPortal(float referencia)
    {
        if (_matPortal == null) _matPortal = Resources.Load<Material>("Raid/PortalDigital");
        if (_matParticula == null) _matParticula = Resources.Load<Material>("Raid/PortalParticula");
        if (_matPortal == null) return;

        // A raiz anula a escala do ponto (40): tudo dentro dela fica em unidades do mundo.
        var raiz = new GameObject("PortalRaid").transform;
        raiz.SetParent(transform, false);
        raiz.localScale = Vector3.one / Mathf.Max(0.0001f, transform.lossyScale.y);
        raiz.position = transform.position + Vector3.up * referencia * 1.7f;
        _portal = raiz;

        var disco = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(disco.GetComponent<Collider>()); // o toque continua sendo do ponto
        disco.name = "Disco";
        disco.transform.SetParent(raiz, false);
        _tamanhoDisco = referencia * 3.2f;
        disco.transform.localScale = Vector3.one * _tamanhoDisco;
        var rd = disco.GetComponent<Renderer>();
        rd.sharedMaterial = _matPortal;
        rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rd.receiveShadows = false;
        _disco = disco.transform;

        if (_matParticula != null) Particulas(raiz, referencia);
    }

    /// <summary>Quadradinhos ciano e brancos saindo da borda do portal e se espalhando (no plano do portal).</summary>
    private void Particulas(Transform raiz, float referencia)
    {
        var go = new GameObject("Dados");
        go.transform.SetParent(raiz, false);
        go.transform.localPosition = new Vector3(0f, 0f, 0.1f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(referencia * 0.15f, referencia * 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(referencia * 0.05f, referencia * 0.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.9f, 1f, 0.9f), new Color(1f, 1f, 1f, 0.95f));
        main.maxParticles = 150;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var emissao = ps.emission;
        emissao.rateOverTime = 28f;
        var forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Circle; // no plano XY: o plano do portal
        forma.radius = _tamanhoDisco * 0.42f;
        forma.radiusThickness = 0.15f;
        var tamanho = ps.sizeOverLifetime;
        tamanho.enabled = true;
        tamanho.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
        var cor = ps.colorOverLifetime;
        cor.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        cor.color = g;
        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = _matParticula;
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        ps.Play();
    }

    private void AnimarPortal()
    {
        if (_portal == null) return;
        // De pé, sempre virado para a câmera (só no giro horizontal).
        var cam = Camera.main;
        if (cam != null)
        {
            var para = cam.transform.position - _portal.position;
            para.y = 0f;
            if (para.sqrMagnitude > 0.001f) _portal.rotation = Quaternion.LookRotation(para.normalized, Vector3.up);
        }
        // Respira devagar.
        if (_disco != null) _disco.localScale = Vector3.one * _tamanhoDisco * (1f + 0.03f * Mathf.Sin(Time.time * 2f));
    }

    private void Trocar(InfoRaid raid)
    {
        _raidId = raid?.Id;
        if (_anel != null) Destroy(_anel.gameObject);
        if (_portal != null) Destroy(_portal.gameObject);
        _anel = null;
        _portal = null;
        _disco = null;
        // Com raid, o portal toma o lugar do Encrypted Data (o modelo do ponto some enquanto a raid durar).
        var modelo = transform.Find("PassagemTrem");
        if (modelo != null) modelo.gameObject.SetActive(raid == null);
        else foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = raid == null;
        if (raid == null) return;

        var referencia = DigimonController.AlturaMundoReferencia > 0f ? DigimonController.AlturaMundoReferencia : 14f;
        _raio = referencia * 1.3f;
        CriarPortal(referencia);

        var go = new GameObject("AnelRaid");
        go.transform.SetParent(transform, false);
        _anel = go.AddComponent<LineRenderer>();
        _anel.loop = true;
        _anel.positionCount = 64;
        _anel.useWorldSpace = true;
        _anel.alignment = LineAlignment.TransformZ;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = Vector3.one / Mathf.Max(0.0001f, transform.lossyScale.y); // o ponto tem escala 40: sem isto a linha fica 40x mais grossa (um disco)
        _anel.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _anel.material = new Material(Shader.Find("Sprites/Default"));
    }
}
