using TMPro;
using UnityEngine;

/// <summary>
/// No Encrypted Data com raid ativa: um portal digital (rasgo ciano na dimensão) de pé em cima do ponto, virado
/// para a câmera, soltando quadradinhos de dados, com um anel pulsando no chão. Some quando a raid acaba.
/// Raid já vencida pelo jogador: o portal fica cinza e quieto, sem dados saindo, com "CLEARED" em cima
/// (não dá para fazer de novo; a tela da raid mostra "Raid cleared").
/// Adicionado pelo PontoDados.
/// </summary>
public class MarcadorRaid : MonoBehaviour
{
    private static readonly Color Ciano = new Color(0.3f, 0.9f, 1f);
    private static readonly Color Cinza = new Color(0.62f, 0.66f, 0.7f);

    private PontoDados _ponto;
    private string _raidId;
    private bool _vencida;
    private Color _corAnel = Ciano;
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
            var vencida = Raids.Vencida(raid);
            if (raid?.Id != _raidId || vencida != _vencida) Trocar(raid, vencida);
        }
        AnimarPortal();
        if (_anel != null)
        {
            var pulso = _vencida ? 0.3f : 0.5f + 0.5f * Mathf.Sin(Time.time * 3f); // vencida: não pulsa
            var c = _corAnel;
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

    /// <summary>Raid vencida: portal cinza, devagar e meio apagado, sem dados saindo, e "CLEARED" em cima.</summary>
    private void MarcarVencida(float referencia)
    {
        if (_portal == null) return;
        var dados = _portal.Find("Dados");
        if (dados != null) Destroy(dados.gameObject);
        if (_disco != null)
        {
            var rd = _disco.GetComponent<Renderer>();
            var m = new Material(rd.sharedMaterial);
            m.SetColor("_Cor", Cinza);
            m.SetColor("_Fundo", new Color(0.08f, 0.09f, 0.1f));
            m.SetFloat("_Brilho", 0.9f);
            m.SetFloat("_Velocidade", 0.15f);
            m.SetFloat("_Alfa", 0.65f);
            rd.material = m;
        }
        var rotulo = new GameObject("Cleared").AddComponent<TextMeshPro>();
        rotulo.transform.SetParent(_portal, false);
        rotulo.transform.localPosition = Vector3.up * referencia * 2.1f;
        rotulo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // o portal olha para a câmera; o texto lê de trás
        rotulo.text = "CLEARED";
        rotulo.alignment = TextAlignmentOptions.Center;
        rotulo.fontStyle = FontStyles.Bold;
        rotulo.fontSize = Mathf.Clamp(referencia * 1.1f, 6f, 40f);
        rotulo.color = new Color(0.55f, 1f, 0.55f);
        rotulo.outlineWidth = 0.25f;
        rotulo.outlineColor = new Color32(0, 0, 0, 220);
        rotulo.textWrappingMode = TextWrappingModes.NoWrap;
        rotulo.rectTransform.sizeDelta = new Vector2(referencia * 8f, referencia * 1.5f);
    }

    private void Trocar(InfoRaid raid, bool vencida)
    {
        _raidId = raid?.Id;
        _vencida = vencida;
        _corAnel = vencida ? Cinza : Ciano;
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
        if (vencida) MarcarVencida(referencia);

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
