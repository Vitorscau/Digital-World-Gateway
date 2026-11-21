using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Objetos 3D no estilo das artes digitais de Digimon (referências do tema Windows 95): rodas-gigantes de linhas
/// coloridas com cabines, anéis grossos com raios (o "símbolo digital") e treliças compridas, todos se mexendo.
/// Feitos de linhas (LineRenderer) com material sem luz, para ficar com cara de desenho.
/// </summary>
public static class CenarioDigital95
{
    public static readonly Color Ciano = new Color32(0x5C, 0xD0, 0xC8, 0xFF);
    public static readonly Color Rosa = new Color32(0xF0, 0x6E, 0xA0, 0xFF);
    public static readonly Color Lilas = new Color32(0x96, 0x96, 0xE0, 0xFF);
    public static readonly Color Verde = new Color32(0xA8, 0xD8, 0x50, 0xFF);
    public static readonly Color Azul = new Color32(0x6E, 0xAE, 0xF0, 0xFF);
    public static readonly Color Laranja = new Color32(0xF0, 0x96, 0x46, 0xFF);
    public static readonly Color Amarelo = new Color32(0xF0, 0xD8, 0x40, 0xFF);
    public static readonly Color Marrom = new Color32(0x8C, 0x5A, 0x3C, 0xFF);

    private static readonly Color[] CoresAro = { Ciano, Rosa, Lilas, Verde, Azul, Laranja };
    private static readonly Color[] CoresCabine = { Rosa, Verde, Amarelo, Azul, Laranja };
    private static readonly Color[] CoresTrelica = { Marrom, Lilas, Verde, Ciano, Rosa, new Color(0.2f, 0.2f, 0.25f) };

    private static readonly Dictionary<Color, Material> _materiais = new Dictionary<Color, Material>();

    private static readonly Dictionary<Color, Material> _materiaisCeu = new Dictionary<Color, Material>();

    /// <summary>Enquanto true, as peças montadas usam o material sem neblina (céu do mapa, bem longe).</summary>
    public static bool SemNevoa;

    private static Material Material(Color cor)
    {
        var cache = SemNevoa ? _materiaisCeu : _materiais;
        if (cache.TryGetValue(cor, out var m) && m != null) return m;
        var shader = SemNevoa ? Resources.Load<Shader>("Shaders/CeuSemNevoa") : null;
        m = shader != null ? new Material(shader) { color = cor } : Formas.MaterialSemLuz(cor);
        cache[cor] = m;
        return m;
    }

    /// <summary>
    /// Monta um cenário de fundo em volta de <paramref name="centro"/>: rodas-gigantes, anéis e treliças espalhados
    /// atrás (z positivo), numa faixa de <paramref name="largura"/> x <paramref name="altura"/>.
    /// </summary>
    public static Transform Montar(Transform pai, Vector3 centro, float largura, float altura, float profundidade, int semente,
        int rodas = 6, int aneis = 5, int trelicas = 8)
    {
        var r = new System.Random(semente);
        float Aleatorio(float a, float b) => a + (float)r.NextDouble() * (b - a);
        var raiz = new GameObject("CenarioDigital95").transform;
        raiz.SetParent(pai, false);
        raiz.position = centro;

        for (var i = 0; i < trelicas; i++)
        {
            var z = Aleatorio(profundidade * 0.4f, profundidade);
            var a = new Vector3(Aleatorio(-largura, largura), Aleatorio(-altura * 0.6f, -altura * 0.2f), z);
            var b = a + new Vector3(Aleatorio(-largura * 0.6f, largura * 0.6f), Aleatorio(altura * 0.8f, altura * 1.6f), 0f);
            var t = Trelica(raiz, a, b, Aleatorio(0.12f, 0.3f) * largura * 0.1f, CoresTrelica[r.Next(CoresTrelica.Length)]);
            t.AddComponent<Flutuar>().Configurar(Aleatorio(0.05f, 0.18f), Aleatorio(0.2f, 0.5f), Aleatorio(0f, 6f));
        }
        for (var i = 0; i < rodas; i++)
        {
            var pos = new Vector3(Aleatorio(-largura, largura), Aleatorio(-altura * 0.3f, altura), Aleatorio(profundidade * 0.3f, profundidade));
            var roda = RodaGigante(raiz, pos, Aleatorio(0.25f, 0.7f) * largura * 0.35f, CoresAro[r.Next(CoresAro.Length)],
                CoresAro[r.Next(CoresAro.Length)], 10 + r.Next(10));
            roda.AddComponent<Girar>().Configurar(Vector3.forward, Aleatorio(8f, 22f) * (r.Next(2) == 0 ? 1f : -1f));
            roda.AddComponent<Flutuar>().Configurar(Aleatorio(0.03f, 0.1f), Aleatorio(0.3f, 0.6f), Aleatorio(0f, 6f));
        }
        for (var i = 0; i < aneis; i++)
        {
            var pos = new Vector3(Aleatorio(-largura, largura), Aleatorio(-altura * 0.2f, altura), Aleatorio(profundidade * 0.25f, profundidade * 0.8f));
            var anel = Anel(raiz, pos, Aleatorio(0.3f, 0.75f) * largura * 0.35f, r.Next(3) == 0 ? Rosa : r.Next(2) == 0 ? Ciano : Lilas);
            anel.AddComponent<Girar>().Configurar(Vector3.forward, Aleatorio(10f, 35f) * (r.Next(2) == 0 ? 1f : -1f));
            anel.AddComponent<Flutuar>().Configurar(Aleatorio(0.05f, 0.15f), Aleatorio(0.3f, 0.7f), Aleatorio(0f, 6f));
        }
        return raiz;
    }

    // ------------------------------------------------------------ Peças

    private static LineRenderer Linha(Transform pai, string nome, IList<Vector3> pontos, float largura, Color cor, bool fechada)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(pai, false);
        var l = go.AddComponent<LineRenderer>();
        l.useWorldSpace = false;
        l.loop = fechada;
        l.positionCount = pontos.Count;
        for (var i = 0; i < pontos.Count; i++) l.SetPosition(i, pontos[i]);
        l.widthMultiplier = largura;
        l.sharedMaterial = Material(cor);
        l.shadowCastingMode = ShadowCastingMode.Off;
        l.receiveShadows = false;
        l.numCornerVertices = 2;
        l.alignment = LineAlignment.TransformZ; // fica no plano da peça (de frente para a câmera)
        return l;
    }

    private static List<Vector3> Circulo(float raio, int lados, float de = 0f, float ate = 360f)
    {
        var p = new List<Vector3>();
        for (var i = 0; i <= lados; i++)
        {
            var a = Mathf.Deg2Rad * Mathf.Lerp(de, ate, i / (float)lados);
            p.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * raio);
        }
        return p;
    }

    /// <summary>Roda-gigante de linhas: aro duplo, raios finos e cabines coloridas que ficam sempre em pé.</summary>
    public static GameObject RodaGigante(Transform pai, Vector3 pos, float raio, Color corAro, Color corRaio, int cabines)
    {
        var roda = new GameObject("RodaGigante");
        roda.transform.SetParent(pai, false);
        roda.transform.localPosition = pos;
        var aro = Circulo(raio, 64);
        aro.RemoveAt(aro.Count - 1);
        Linha(roda.transform, "Aro", aro, raio * 0.035f, corAro, true);
        var aro2 = Circulo(raio * 0.9f, 64);
        aro2.RemoveAt(aro2.Count - 1);
        Linha(roda.transform, "Aro2", aro2, raio * 0.015f, corAro, true);
        var raios = cabines * 2;
        for (var i = 0; i < raios; i++)
        {
            var a = i * Mathf.PI * 2f / raios;
            Linha(roda.transform, "Raio", new[] { Vector3.zero, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * raio * 0.9f }, raio * 0.008f, corRaio, false);
        }
        var cubo = Circulo(raio * 0.06f, 16);
        Linha(roda.transform, "Eixo", cubo, raio * 0.05f, corRaio, true);
        for (var i = 0; i < cabines; i++)
        {
            var a = i * Mathf.PI * 2f / cabines;
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(c.GetComponent<Collider>());
            c.name = "Cabine";
            c.transform.SetParent(roda.transform, false);
            c.transform.localPosition = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * raio;
            c.transform.localScale = new Vector3(raio * 0.13f, raio * 0.09f, raio * 0.05f);
            var rd = c.GetComponent<Renderer>();
            rd.sharedMaterial = Material(CoresCabine[i % CoresCabine.Length]);
            rd.shadowCastingMode = ShadowCastingMode.Off;
            c.AddComponent<ManterEmPe>();
        }
        return roda;
    }

    /// <summary>"Símbolo digital": arco grosso quase fechado, anel interno fino, três raios e o centro.</summary>
    public static GameObject Anel(Transform pai, Vector3 pos, float raio, Color cor)
    {
        var anel = new GameObject("AnelDigital");
        anel.transform.SetParent(pai, false);
        anel.transform.localPosition = pos;
        Linha(anel.transform, "Arco", Circulo(raio, 48, 20f, 320f), raio * 0.14f, cor, false);
        var dentro = Circulo(raio * 0.55f, 40);
        dentro.RemoveAt(dentro.Count - 1);
        Linha(anel.transform, "Interno", dentro, raio * 0.06f, cor, true);
        for (var i = 0; i < 3; i++)
        {
            var a = Mathf.Deg2Rad * (90f + i * 120f);
            Linha(anel.transform, "Raio", new[] { Vector3.zero, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * raio * 0.55f }, raio * 0.06f, cor, false);
        }
        Linha(anel.transform, "Centro", Circulo(raio * 0.07f, 16), raio * 0.14f, cor, true);
        Linha(anel.transform, "Cauda", new[] { new Vector3(raio * 0.95f, -raio * 0.3f, 0f), new Vector3(raio * 1.35f, -raio * 0.55f, 0f) }, raio * 0.1f, cor, false);
        return anel;
    }

    /// <summary>Treliça (viga de estrutura metálica): dois trilhos e o zigue-zague entre eles.</summary>
    public static GameObject Trelica(Transform pai, Vector3 a, Vector3 b, float largura, Color cor)
    {
        var go = new GameObject("Trelica");
        go.transform.SetParent(pai, false);
        var dir = (b - a);
        var lado = Vector3.Cross(dir.normalized, Vector3.forward).normalized * largura;
        Linha(go.transform, "Trilho1", new[] { a, b }, largura * 0.12f, cor, false);
        Linha(go.transform, "Trilho2", new[] { a + lado, b + lado }, largura * 0.12f, cor, false);
        var passos = Mathf.Max(2, Mathf.RoundToInt(dir.magnitude / largura));
        var zig = new List<Vector3>();
        for (var i = 0; i <= passos; i++) zig.Add(a + dir * (i / (float)passos) + (i % 2 == 0 ? Vector3.zero : lado));
        Linha(go.transform, "Zigue", zig, largura * 0.06f, cor, false);
        return go;
    }
}

/// <summary>Gira em volta de um eixo local.</summary>
public class Girar : MonoBehaviour
{
    private Vector3 _eixo = Vector3.forward;
    private float _graus = 20f;

    public void Configurar(Vector3 eixo, float grausPorSegundo)
    {
        _eixo = eixo;
        _graus = grausPorSegundo;
    }

    /// <summary>Acelera ou freia o giro (1 = velocidade configurada).</summary>
    public float Multiplicador = 1f;

    private void Update() => transform.Rotate(_eixo, _graus * Multiplicador * Time.deltaTime, Space.Self);
}

/// <summary>Sobe e desce devagar (flutuando).</summary>
public class Flutuar : MonoBehaviour
{
    private Vector3 _base;
    private float _amplitude, _velocidade, _fase;
    private bool _pronto;

    /// <summary>Multiplica a amplitude (para cenários em escala maior, como o mapa).</summary>
    public void Escalar(float k) => _amplitude *= k;

    public void Configurar(float amplitude, float velocidade, float fase)
    {
        _amplitude = amplitude;
        _velocidade = velocidade;
        _fase = fase;
        _base = transform.localPosition;
        _pronto = true;
    }

    private void Update()
    {
        if (!_pronto) return;
        transform.localPosition = _base + Vector3.up * Mathf.Sin(Time.time * _velocidade + _fase) * _amplitude;
    }
}

/// <summary>Mantém o objeto em pé (sem girar junto com o pai), como as cabines da roda-gigante.</summary>
public class ManterEmPe : MonoBehaviour
{
    private Quaternion _rotacao;

    private void Start() => _rotacao = transform.rotation;

    private void LateUpdate() => transform.rotation = _rotacao;
}

/// <summary>Desliga a névoa da cena só enquanto esta câmera desenha (o cenário do estúdio fica com as cores puras).</summary>
public class CameraSemNevoa : MonoBehaviour
{
    private Camera _cam;
    private bool _nevoa;

    private void OnEnable()
    {
        _cam = GetComponent<Camera>();
        RenderPipelineManager.beginCameraRendering += Antes;
        RenderPipelineManager.endCameraRendering += Depois;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= Antes;
        RenderPipelineManager.endCameraRendering -= Depois;
    }

    private void Antes(ScriptableRenderContext ctx, Camera c)
    {
        if (c != _cam) return;
        _nevoa = RenderSettings.fog;
        RenderSettings.fog = false;
    }

    private void Depois(ScriptableRenderContext ctx, Camera c)
    {
        if (c != _cam) return;
        RenderSettings.fog = _nevoa;
    }
}

/// <summary>
/// Mapa no tema Windows 95: usa o tema de cores claras (TemaDigital95, como as artes digitais de Digimon) e põe
/// rodas-gigantes, anéis e treliças flutuando no céu, acompanhando a câmera.
/// </summary>
public class CenarioMapa95 : MonoBehaviour
{
    private static Niantic.Lightship.Maps.MapaLivreTheme _tema;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Registrar()
    {
        Niantic.Lightship.Maps.LightshipMapManager.TemaPreferido = () =>
        {
            if (!TemaUI.Win95) return null;
            if (_tema == null) _tema = Resources.Load<Niantic.Lightship.Maps.MapaLivreTheme>("MapaLivre/TemaDigital95");
            return _tema;
        };
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (cena, modo) => Criar(cena.name);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void PrimeiraCena() => Criar(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);

    /// <summary>Liga o céu digital do mapa (rodas, anéis e treliças lá no horizonte, como céu e nuvens).</summary>
    public static bool ObjetosFlutuando = true;

    private static void Criar(string cena)
    {
        if (!ObjetosFlutuando || cena != Cenas.Mapa || !TemaUI.Win95 || FindAnyObjectByType<CenarioMapa95>() != null) return;
        new GameObject("CenarioMapa95").AddComponent<CenarioMapa95>();
    }

    private Transform _raiz;

    private void Start()
    {
        // Céu digital: rodas-gigantes, anéis e treliças enormes, bem longe e no alto (depois do fim da neblina do
        // mapa), como nuvens. Aparecem acima do horizonte quando a câmera mostra o céu.
        CenarioDigital95.SemNevoa = true;
        _raiz = CenarioDigital95.Montar(transform, Vector3.zero, 2200f, 260f, 700f, 95, 9, 8, 10);
        CenarioDigital95.SemNevoa = false;
        foreach (var f in _raiz.GetComponentsInChildren<Flutuar>()) f.Escalar(260f); // sobem e descem devagar, como nuvens
    }

    private void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) return;
        // Na frente da câmera, no céu, de frente para ela (só o giro horizontal).
        var frente = cam.transform.forward;
        frente.y = 0f;
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();
        var chao = new Vector3(cam.transform.position.x, 0f, cam.transform.position.z);
        transform.position = chao + frente * 1500f + Vector3.up * 420f; // peças entre 1700 e 2200 à frente, no céu
        transform.rotation = Quaternion.LookRotation(frente, Vector3.up);
    }
}
