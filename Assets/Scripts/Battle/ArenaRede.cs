using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Arena da batalha sem AR (Battle_Scene) com cara de "dentro da internet": um vazio branco e enevoado cheio de
/// desenhos de linha em cores pastel flutuando — rodas com cabines, círculos quebrados, vigas de treliça,
/// quadradinhos de dados e faixas de bits no horizonte — e o chão como um grande disco branco desenhado.
/// Tudo é montado por código ao abrir a cena (no lugar das esferas de céu e dos discos antigos) e se mexe devagar.
/// No AR (ARBattleManager chama MontarAR) vale o mesmo chão e os mesmos desenhos, só que menores e perto da arena,
/// com o mundo real de fundo (sem mexer na câmera nem na névoa).
/// </summary>
public class ArenaRede : MonoBehaviour
{
    // Paleta: fundo quase branco e linhas em pastel.
    private static readonly Color Fundo = new Color(0.93f, 0.93f, 0.95f);
    private static readonly Color Ciano = Hex("#4FCFC8");
    private static readonly Color Rosa = Hex("#EE6A8A");
    private static readonly Color Lilas = Hex("#8E86D6");
    private static readonly Color Lima = Hex("#9ED84E");
    private static readonly Color Amarelo = Hex("#F0CF4A");
    private static readonly Color Laranja = Hex("#EE9A5A");
    private static readonly Color Azul = Hex("#5A9EE8");
    private static readonly Color Cinza = Hex("#7C8AA0");
    private static readonly Color[] Cabines = { Rosa, Lima, Amarelo, Azul, Ciano, Laranja, Lilas };
    private static readonly Color[] Vigas = { Hex("#2F3B2C"), Hex("#2C5A55"), Hex("#6A2E3E"), Hex("#4A3A6A"), Hex("#6A5A2A"), Hex("#7A4A2A") };

    private static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.magenta;

    private struct Giro { public Transform T; public Vector3 Eixo; public float Velocidade; public Vector3 Base; public float Bob, Fase; }
    private readonly List<Giro> _giros = new List<Giro>();
    private Material _linhas;

    // ------------------------------------------------------------ Montagem automática

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
        AoCarregar(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void AoCarregar(Scene cena, LoadSceneMode modo)
    {
        if (cena.name != Cenas.Batalha || FindFirstObjectByType<ArenaRede>() != null) return;
        var a = GameObject.Find("SpawnPlayer");
        var b = GameObject.Find("SpawnEnemy");
        if (a == null || b == null) return;
        Afastar(a.transform, b.transform);
        new GameObject("ArenaRede").AddComponent<ArenaRede>().Montar(a.transform.position, b.transform.position, false);
    }

    /// <summary>
    /// Arena do AR no mesmo estilo: chamado pelo ARBattleManager antes de começar a luta. Esconde os anéis e o chão
    /// antigos (os colisores continuam) e monta o chão desenhado e os desenhos flutuando dentro da arena.
    /// </summary>
    public static void MontarAR(Transform arena, Transform jogador, Transform inimigo)
    {
        if (arena == null || jogador == null || inimigo == null || arena.GetComponentInChildren<ArenaRede>() != null) return;
        foreach (Transform filho in arena)
        {
            if (filho.name.StartsWith("ring_")) filho.gameObject.SetActive(false);
            else if (filho.name == "Floor")
                foreach (var r in filho.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }
        Afastar(jogador, inimigo);
        var go = new GameObject("ArenaRede");
        go.transform.SetParent(arena, false);
        go.AddComponent<ArenaRede>().Montar(jogador.position, inimigo.position, true);
    }

    /// <summary>Os Digimon começam mais longe um do outro (antes da batalha criar os modelos nesses pontos).</summary>
    private static void Afastar(Transform a, Transform b)
    {
        var meio = (a.position + b.position) * 0.5f;
        a.position = meio + (a.position - meio) * Afastamento;
        b.position = meio + (b.position - meio) * Afastamento;
    }

    /// <summary>Quanto os pontos de partida da cena são afastados (1 = como estão na cena).</summary>
    private const float Afastamento = 1.8f;
    /// <summary>Raio do chão em relação à distância entre os dois Digimon no começo.</summary>
    private const float TamanhoDoChao = 1.9f;

    private void Montar(Vector3 jogador, Vector3 inimigo, bool ar)
    {
        var centro = (jogador + inimigo) * 0.5f;
        var eixo = inimigo - jogador;
        eixo.y = 0f;
        var distancia = eixo.magnitude;
        eixo = distancia > 1e-4f ? eixo / distancia : Vector3.forward;
        var raio = Mathf.Max(ar ? 0.05f : 3f, distancia * TamanhoDoChao);
        transform.position = centro;

        // Arena branca: os efeitos da luta usam cor por cima em vez de luz somada (que some no branco).
        EfeitosBatalha.FundoClaro = !ar;
        _linhas = MaterialLinhas();
        var estado = Random.state;
        Random.InitState(2000); // sempre a mesma arena
        Chao(centro, eixo, distancia, raio, false); // só a parte colorida, sem o disco branco (nas duas arenas)
        if (!ar) Grade(centro, eixo, raio); // chão de wireframe até sumir na névoa
        if (ar) Perto(centro, raio);
        else Ceu(centro, eixo, raio);
        Random.state = estado;
        if (ar) return; // no AR o fundo é o mundo real

        // Some o cenário antigo (esferas de céu e discos de chão).
        foreach (var nome in new[] { "Sphere_Sky_Wire", "Sphere_Sky_Solid", "Floor_Player", "Floor_Enemy" })
        {
            var go = GameObject.Find(nome);
            if (go != null) go.SetActive(false);
        }

        // Vazio branco: fundo liso e névoa da mesma cor (o que está longe desbota no branco).
        var cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Fundo;
            cam.farClipPlane = Mathf.Max(cam.farClipPlane, 250f);
        }
        RenderSettings.skybox = null;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Fundo;
        RenderSettings.fogStartDistance = raio * 2.2f;
        RenderSettings.fogEndDistance = raio * 11f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.78f, 0.78f, 0.82f);
    }

    // ------------------------------------------------------------ Chão

    /// <param name="discoBranco">Sem AR: disco branco por baixo dos desenhos. No AR fica só a parte colorida sobre o chão real.</param>
    private void Chao(Vector3 centro, Vector3 eixo, float distancia, float raio, bool discoBranco)
    {
        // Plano XY local deitado no chão: Z local para cima, Y local na linha parceiro → inimigo.
        var giro = Quaternion.LookRotation(Vector3.up, eixo);

        if (discoBranco)
        {
            // Disco branco que recebe sombra (os Digimon "pisam" nele).
            var basePlataforma = new Desenho(0f);
            basePlataforma.Disco(Vector2.zero, raio * 1.04f, Color.white, 96);
            var chao = Objeto("Chao", centro + Vector3.down * raio * 0.0012f, giro, basePlataforma.Gerar(true), MaterialChao());
            chao.GetComponent<MeshRenderer>().receiveShadows = true;
        }

        // Desenho do chão (linhas em pastel por cima).
        // Passo bem pequeno entre camadas: com ~45 camadas o desenho chegava a meio metro de altura e os Digimon
        // pareciam afundar nele.
        var d = new Desenho(raio * 0.00005f);
        d.Arco(Vector2.zero, raio * 0.55f, 0f, 360f, raio * 0.006f, Cinza);
        d.Arco(Vector2.zero, raio * 0.82f, 0f, 360f, raio * 0.007f, Lilas);
        for (var i = 0; i < 24; i++)
        {
            var a = i * 15f * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            d.Linha(dir * raio * 0.55f, dir * raio * 0.82f, raio * 0.004f, new Color(Lilas.r, Lilas.g, Lilas.b) * 1.1f);
        }
        d.Arco(Vector2.zero, raio * 0.7f, 20f, 140f, raio * 0.035f, Rosa);
        d.Arco(Vector2.zero, raio * 0.7f, 200f, 320f, raio * 0.035f, Rosa);
        d.Arco(Vector2.zero, raio * 0.92f, 100f, 250f, raio * 0.025f, Ciano);
        d.Arco(Vector2.zero, raio * 0.92f, 280f, 410f, raio * 0.025f, Ciano);
        d.Arco(Vector2.zero, raio * 0.12f, 0f, 360f, raio * 0.006f, Cinza);
        d.Disco(Vector2.zero, raio * 0.05f, Ciano, 24);
        // Borda: aro com cabines em volta, como uma roda vista de cima.
        d.Arco(Vector2.zero, raio, 0f, 360f, raio * 0.02f, Ciano);
        for (var i = 0; i < 36; i++)
        {
            var a = i * 10f * Mathf.Deg2Rad;
            d.Disco(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * raio * 1.04f, raio * 0.022f, Cabines[i % Cabines.Length], 12);
        }
        // A camada de cima fica na altura dos pés (o resto logo abaixo, invisível por baixo dela).
        Objeto("DesenhoChao", centro + Vector3.up * (raio * 0.0002f - d.Altura), giro, d.Gerar(), _linhas);
    }

    /// <summary>
    /// Chão de wireframe (só na arena sem AR): grade quadriculada de linhas finas, um pouco abaixo do desenho colorido,
    /// indo bem além da arena até sumir na névoa branca. Uma linha a cada cinco é mais forte, como numa malha 3D.
    /// </summary>
    private void Grade(Vector3 centro, Vector3 eixo, float raio)
    {
        var giro = Quaternion.LookRotation(Vector3.up, eixo);
        var d = new Desenho(0f);
        var passo = raio * 0.065f; // quadrado um pouco maior que um Digimon
        var n = Mathf.CeilToInt(raio * 7f / passo); // até onde a névoa já apagou
        var alcance = n * passo;
        var fraca = Color.Lerp(Fundo, Lilas, 0.3f);
        var forte = Color.Lerp(Fundo, Lilas, 0.6f);
        for (var i = -n; i <= n; i++)
        {
            var principal = i % 5 == 0;
            var cor = principal ? forte : fraca;
            var largura = raio * (principal ? 0.004f : 0.0022f);
            var p = i * passo;
            d.Linha(new Vector2(p, -alcance), new Vector2(p, alcance), largura, cor);
            d.Linha(new Vector2(-alcance, p), new Vector2(alcance, p), largura, cor);
        }
        // Abaixo da camada mais baixa do desenho colorido (que desce até ~raio*0,0025): não briga com ele.
        Objeto("GradeChao", centro + Vector3.down * raio * 0.004f, giro, d.Gerar(), _linhas);
    }

    // ------------------------------------------------------------ O vazio em volta

    private void Ceu(Vector3 centro, Vector3 eixo, float raio)
    {
        // Rodas com cabines.
        for (var i = 0; i < 40; i++)
        {
            var pos = PontoNoVazio(centro, raio * 2f, raio * 6.5f);
            var dist = Vector3.Distance(pos, centro);
            var r = Random.Range(0.12f, 0.4f) * dist * 0.5f;
            var go = Objeto("Roda", pos, OlhandoParaCentro(pos, centro, 25f), Roda(r), _linhas);
            Girar(go.transform, Random.Range(4f, 14f) * (Random.value < 0.5f ? -1f : 1f), 0f);
        }
        // Círculos quebrados (o "símbolo" grosso com haste).
        for (var i = 0; i < 18; i++)
        {
            var pos = PontoNoVazio(centro, raio * 2.2f, raio * 6f);
            var dist = Vector3.Distance(pos, centro);
            var r = Random.Range(0.14f, 0.32f) * dist * 0.5f;
            var cor = Random.value < 0.5f ? Ciano : Random.value < 0.6f ? Rosa : Lilas;
            var go = Objeto("Circulo", pos, OlhandoParaCentro(pos, centro, 15f), Glifo(r, cor), _linhas);
            Girar(go.transform, Random.Range(2f, 6f) * (Random.value < 0.5f ? -1f : 1f), 0f);
        }
        // Vigas de treliça longas e inclinadas, atravessando o horizonte (atrás do inimigo e dos lados).
        for (var i = 0; i < 14; i++)
        {
            var angulo = Random.Range(-110f, 110f);
            var dir = Quaternion.Euler(0f, angulo, 0f) * eixo;
            var pos = centro + dir * Random.Range(raio * 3.5f, raio * 6.5f) + Vector3.up * Random.Range(-raio * 0.5f, raio * 1.2f);
            var rot = Quaternion.LookRotation(centro - pos) * Quaternion.Euler(0f, 0f, Random.Range(50f, 130f));
            var comprimento = Random.Range(raio * 3f, raio * 6f);
            Objeto("Trelica", pos, rot, Trelica(comprimento, raio * Random.Range(0.08f, 0.14f), Vigas[i % Vigas.Length]), _linhas);
        }
        // Quadradinhos de dados soltos.
        for (var i = 0; i < 60; i++)
        {
            var pos = PontoNoVazio(centro, raio * 1.3f, raio * 4f);
            var d = new Desenho(0f);
            var s = Random.Range(0.06f, 0.18f) * raio;
            d.Quadrado(Vector2.zero, s, Cabines[Random.Range(0, Cabines.Length)]);
            var go = Objeto("Dado", pos, Random.rotation, d.Gerar(), _linhas);
            Girar(go.transform, Random.Range(15f, 50f), raio * 0.04f, Random.onUnitSphere);
        }
        // Faixas de bits no horizonte (acima e abaixo da linha do chão).
        Faixa(centro + Vector3.up * raio * 0.15f, raio * 7f, raio * 0.05f, 1.5f);
        Faixa(centro + Vector3.down * raio * 0.35f, raio * 7.2f, raio * 0.04f, -1f);
    }

    /// <summary>AR: poucos desenhos, pequenos, flutuando logo em volta do chão (o resto da tela é o mundo real).</summary>
    private void Perto(Vector3 centro, float raio)
    {
        for (var i = 0; i < 10; i++)
        {
            var pos = PontoEmVolta(centro, raio * 1.25f, raio * 1.7f, raio * 0.15f, raio * 0.9f);
            var go = Objeto("Roda", pos, OlhandoParaCentro(pos, centro, 20f), Roda(raio * Random.Range(0.12f, 0.22f)), _linhas);
            Girar(go.transform, Random.Range(6f, 16f) * (Random.value < 0.5f ? -1f : 1f), 0f);
        }
        for (var i = 0; i < 5; i++)
        {
            var pos = PontoEmVolta(centro, raio * 1.2f, raio * 1.6f, raio * 0.2f, raio * 0.8f);
            var cor = i % 3 == 0 ? Ciano : i % 3 == 1 ? Rosa : Lilas;
            var go = Objeto("Circulo", pos, OlhandoParaCentro(pos, centro, 15f), Glifo(raio * Random.Range(0.12f, 0.2f), cor), _linhas);
            Girar(go.transform, Random.Range(3f, 8f) * (Random.value < 0.5f ? -1f : 1f), 0f);
        }
        for (var i = 0; i < 24; i++)
        {
            var pos = PontoEmVolta(centro, raio * 0.9f, raio * 1.5f, raio * 0.1f, raio * 0.7f);
            var d = new Desenho(0f);
            d.Quadrado(Vector2.zero, Random.Range(0.03f, 0.07f) * raio, Cabines[Random.Range(0, Cabines.Length)]);
            var go = Objeto("Dado", pos, Random.rotation, d.Gerar(), _linhas);
            Girar(go.transform, Random.Range(15f, 50f), raio * 0.03f, Random.onUnitSphere);
        }
        Faixa(centro + Vector3.up * raio * 0.06f, raio * 1.12f, raio * 0.025f, 4f);
    }

    /// <summary>Ponto em volta da arena (anel horizontal entre min e max, numa altura entre baixo e alto).</summary>
    private static Vector3 PontoEmVolta(Vector3 centro, float min, float max, float baixo, float alto)
    {
        var a = Random.Range(0f, Mathf.PI * 2f);
        return centro + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Random.Range(min, max) + Vector3.up * Random.Range(baixo, alto);
    }

    /// <summary>Ponto ao redor da arena, longe do chão, mais nas laterais e acima/abaixo do horizonte.</summary>
    private static Vector3 PontoNoVazio(Vector3 centro, float min, float max)
    {
        var dir = Random.onUnitSphere;
        dir.y *= 0.6f; // achata: mais coisas na altura do horizonte
        if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
        return centro + dir.normalized * Random.Range(min, max);
    }

    private static Quaternion OlhandoParaCentro(Vector3 pos, Vector3 centro, float inclinacao) =>
        Quaternion.LookRotation(pos - centro) *
        Quaternion.Euler(Random.Range(-inclinacao, inclinacao), Random.Range(-inclinacao, inclinacao), Random.Range(0f, 360f));

    private void Faixa(Vector3 centro, float raio, float altura, float velocidade)
    {
        // Um anel de "bits": tracinhos coloridos lado a lado, olhando para dentro.
        var d = new Desenho(0f);
        const int quantidade = 700;
        for (var i = 0; i < quantidade; i++)
        {
            if (Random.value < 0.15f) continue;
            var a0 = i / (float)quantidade * Mathf.PI * 2f;
            var a1 = a0 + Mathf.PI * 2f / quantidade * Random.Range(0.4f, 0.85f);
            var h = altura * Random.Range(0.4f, 1f);
            var y = Random.Range(-altura, altura) * 0.6f;
            var p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * raio;
            var p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * raio;
            d.Quad(p0 + Vector3.up * (y - h * 0.5f), p1 + Vector3.up * (y - h * 0.5f), p1 + Vector3.up * (y + h * 0.5f), p0 + Vector3.up * (y + h * 0.5f),
                Cabines[Random.Range(0, Cabines.Length)]);
        }
        var go = Objeto("FaixaDeBits", centro, Quaternion.identity, d.Gerar(), _linhas);
        Girar(go.transform, velocidade, 0f, Vector3.up);
    }

    // ------------------------------------------------------------ Desenhos

    private static Mesh Roda(float r)
    {
        var d = new Desenho(r * 0.004f);
        var aro = Random.value < 0.5f ? Lilas : Random.value < 0.5f ? Cinza : Ciano;
        var raios = Random.Range(14, 30);
        for (var i = 0; i < raios; i++)
        {
            var a = i / (float)raios * Mathf.PI * 2f;
            d.Linha(Vector2.zero, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, r * 0.008f, aro);
        }
        d.Arco(Vector2.zero, r * 0.55f, 0f, 360f, r * 0.01f, aro);
        d.Arco(Vector2.zero, r, 0f, 360f, r * 0.03f, aro);
        d.Arco(Vector2.zero, r * 0.16f, 0f, 360f, r * 0.02f, aro);
        d.Disco(Vector2.zero, r * 0.06f, Cabines[Random.Range(0, Cabines.Length)], 16);
        // Cabines em volta do aro (metade colorida, como gôndolas).
        var cabines = Random.Range(8, 16);
        var c1 = Cabines[Random.Range(0, Cabines.Length)];
        var c2 = Cabines[Random.Range(0, Cabines.Length)];
        for (var i = 0; i < cabines; i++)
        {
            var a = i / (float)cabines * Mathf.PI * 2f;
            var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 1.09f;
            d.Disco(p, r * 0.075f, i % 2 == 0 ? c1 : c2, 14);
            d.Arco(p, r * 0.075f, 0f, 360f, r * 0.012f, aro);
        }
        return d.Gerar();
    }

    private static Mesh Glifo(float r, Color cor)
    {
        var d = new Desenho(r * 0.004f);
        var giro = Random.Range(0f, 360f);
        d.Arco(Vector2.zero, r, giro, giro + Random.Range(230f, 300f), r * 0.13f, cor);
        var giro2 = giro + Random.Range(90f, 200f);
        d.Arco(Vector2.zero, r * 0.58f, giro2, giro2 + Random.Range(150f, 220f), r * 0.09f, cor);
        d.Linha(Vector2.zero, new Vector2(0f, -r * 1.4f), r * 0.06f, cor);
        d.Linha(new Vector2(-r * 0.12f, -r * 1.25f), new Vector2(r * 0.12f, -r * 1.25f), r * 0.05f, cor);
        if (Random.value < 0.5f)
            for (var i = 0; i < 3; i++)
            {
                var a = (giro + i * 120f) * Mathf.Deg2Rad;
                d.Linha(Vector2.zero, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.58f, r * 0.04f, cor);
            }
        d.Disco(Vector2.zero, r * 0.15f, cor, 20);
        return d.Gerar();
    }

    private static Mesh Trelica(float comprimento, float largura, Color cor)
    {
        var d = new Desenho(largura * 0.01f);
        var meio = comprimento * 0.5f;
        var w = largura * 0.5f;
        d.Linha(new Vector2(-meio, w), new Vector2(meio, w), largura * 0.12f, cor);
        d.Linha(new Vector2(-meio, -w), new Vector2(meio, -w), largura * 0.12f, cor);
        var passos = Mathf.Max(2, Mathf.RoundToInt(comprimento / largura));
        for (var i = 0; i < passos; i++)
        {
            var x0 = -meio + i * comprimento / passos;
            var x1 = x0 + comprimento / passos;
            d.Linha(new Vector2(x0, -w), new Vector2(x0, w), largura * 0.06f, cor);
            d.Linha(new Vector2(x0, i % 2 == 0 ? -w : w), new Vector2(x1, i % 2 == 0 ? w : -w), largura * 0.05f, cor);
        }
        return d.Gerar();
    }

    // ------------------------------------------------------------ Objetos e animação

    private GameObject Objeto(string nome, Vector3 pos, Quaternion rot, Mesh malha, Material material)
    {
        var go = new GameObject(nome);
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(pos, rot);
        // As malhas são feitas em unidades do mundo: desfaz a escala da arena do AR (que vem do prefab).
        go.transform.localScale = Vector3.one / Mathf.Max(1e-5f, transform.lossyScale.x);
        go.AddComponent<MeshFilter>().sharedMesh = malha;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    private void Girar(Transform t, float velocidade, float bob, Vector3? eixo = null) =>
        _giros.Add(new Giro { T = t, Eixo = eixo ?? Vector3.forward, Velocidade = velocidade, Base = t.localPosition, Bob = bob / Mathf.Max(1e-5f, transform.lossyScale.y), Fase = Random.Range(0f, 10f) });

    private void Update()
    {
        var dt = Time.deltaTime;
        var tempo = Time.time;
        foreach (var g in _giros)
        {
            if (g.T == null) continue;
            g.T.Rotate(g.Eixo, g.Velocidade * dt, Space.Self);
            if (g.Bob > 0f) g.T.localPosition = g.Base + Vector3.up * Mathf.Sin(tempo * 0.8f + g.Fase) * g.Bob;
        }
    }

    private void OnDestroy()
    {
        foreach (var f in GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) Destroy(f.sharedMesh);
        if (_linhas != null) Destroy(_linhas);
        EfeitosBatalha.FundoClaro = false;
    }

    // ------------------------------------------------------------ Materiais

    /// <summary>Sem luz, com a cor de cada vértice e as duas faces (o mesmo shader das partículas, já no build).</summary>
    private static Material MaterialLinhas() => MateriaisBuild.Copia("ArenaRede_Linhas", CriarMaterialLinhas);

    /// <summary>Monta o material das linhas do zero (usado para gerar o modelo salvo no editor).</summary>
    public static Material CriarMaterialLinhas()
    {
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) return Formas.MaterialSemLuz(Color.white);
        var m = new Material(shader) { name = "ArenaRede_Linhas" };
        if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 0f);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        return m;
    }

    private static Material MaterialChao()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader) { name = "ArenaRede_Chao" };
        var branco = new Color(0.97f, 0.97f, 0.98f);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", branco);
        m.color = branco;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.2f);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f); // as duas faces (a normal já aponta para cima)
        return m;
    }

    /// <summary>Monta uma malha de desenhos chapados (linhas, arcos, discos) no plano XY, com a cor em cada vértice.</summary>
    private class Desenho
    {
        private readonly List<Vector3> _v = new List<Vector3>();
        private readonly List<Color> _c = new List<Color>();
        private readonly List<int> _t = new List<int>();
        private readonly float _passo; // cada desenho fica um tiquinho na frente do anterior (sem piscar)
        private float _z;

        public Desenho(float passo) => _passo = passo;

        /// <summary>Altura da última camada (o quanto o desenho sobe somando todas).</summary>
        public float Altura => _z;

        private float Camada() { _z += _passo; return _z; }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color cor)
        {
            var i = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            for (var k = 0; k < 4; k++) _c.Add(cor);
            _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
            _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
        }

        public void Linha(Vector2 a, Vector2 b, float largura, Color cor)
        {
            var z = Camada();
            var n = (b - a).normalized;
            var p = new Vector2(-n.y, n.x) * largura * 0.5f;
            Quad(V(a - p, z), V(b - p, z), V(b + p, z), V(a + p, z), cor);
        }

        public void Quadrado(Vector2 c, float lado, Color cor)
        {
            var z = Camada();
            var h = lado * 0.5f;
            Quad(V(c + new Vector2(-h, -h), z), V(c + new Vector2(h, -h), z), V(c + new Vector2(h, h), z), V(c + new Vector2(-h, h), z), cor);
        }

        public void Arco(Vector2 c, float r, float de, float ate, float largura, Color cor)
        {
            var z = Camada();
            var segmentos = Mathf.Max(6, Mathf.RoundToInt(Mathf.Abs(ate - de) / 4f));
            float r0 = r - largura * 0.5f, r1 = r + largura * 0.5f;
            for (var i = 0; i < segmentos; i++)
            {
                var a0 = Mathf.Lerp(de, ate, i / (float)segmentos) * Mathf.Deg2Rad;
                var a1 = Mathf.Lerp(de, ate, (i + 1) / (float)segmentos) * Mathf.Deg2Rad;
                var d0 = new Vector2(Mathf.Cos(a0), Mathf.Sin(a0));
                var d1 = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
                Quad(V(c + d0 * r0, z), V(c + d1 * r0, z), V(c + d1 * r1, z), V(c + d0 * r1, z), cor);
            }
        }

        public void Disco(Vector2 c, float r, Color cor, int lados)
        {
            var z = Camada();
            var i0 = _v.Count;
            _v.Add(V(c, z)); _c.Add(cor);
            for (var i = 0; i <= lados; i++)
            {
                var a = i / (float)lados * Mathf.PI * 2f;
                _v.Add(V(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, z));
                _c.Add(cor);
            }
            for (var i = 0; i < lados; i++) { _t.Add(i0); _t.Add(i0 + i + 2); _t.Add(i0 + i + 1); }
        }

        // O Z local aponta para quem olha (para o centro da arena / para cima no chão).
        private static Vector3 V(Vector2 p, float z) => new Vector3(p.x, p.y, z);

        public Mesh Gerar(bool comNormais = false)
        {
            var m = new Mesh { name = "Desenho" };
            if (_v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(_v);
            m.SetColors(_c);
            m.SetTriangles(_t, 0);
            if (comNormais)
            {
                var normais = new Vector3[_v.Count];
                for (var i = 0; i < normais.Length; i++) normais[i] = Vector3.forward;
                m.SetNormals(normais);
            }
            m.RecalculateBounds();
            return m;
        }
    }
}
