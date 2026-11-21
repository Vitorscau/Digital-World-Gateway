using UnityEngine;

/// <summary>
/// Funil de tornado (estilo dos tornados de VFX de jogo): três camadas de cone torcido, estreitas embaixo e largas em
/// cima, cada uma girando numa velocidade, com listras de vento correndo para cima pela textura. O eixo do funil
/// balança (a ponta de cima serpenteia) e ele nasce crescendo e some encolhendo.
/// - núcleo: mais escuro e opaco, gira rápido;
/// - meio: na cor da técnica;
/// - fora: claro, somado (brilho), mais largo e lento.
/// Usado pelo estilo Tornado com "forma=funil" (Terrier Tornado).
/// </summary>
public class FunilTornado : MonoBehaviour
{
    private const int Aneis = 18, Lados = 28;

    private sealed class Camada
    {
        public Transform Raiz;
        public Mesh Malha;
        public Material Mat;
        public Vector3[] Vertices;
        public float R0, R1, Altura, Giro, SobeV, Fase, Alfa;
        public Color Cor;
    }

    private Camada[] _camadas;
    private float _tamanho, _nasceu, _some = -1f, _duracaoSumir = 0.4f;

    private static Texture2D _texVento;

    /// <summary>Monta o funil afinando para baixo (tornado solto). <paramref name="tamanho"/> = altura do funil (mundo).</summary>
    public void Montar(Color cor, Color cor2, float tamanho) => Montar(cor, cor2, tamanho, tamanho * 0.05f, tamanho * 0.27f);

    /// <summary>
    /// Monta o funil com as medidas (mundo): <paramref name="raioBase"/> e <paramref name="raioTopo"/> são os da camada
    /// do meio (a de dentro é ~0,63x, a de fora ~1,37x). <paramref name="nucleo"/>: a camada escura de dentro (sem ela dá
    /// para ver o Digimon girando lá dentro). <paramref name="opacidade"/> e <paramref name="giro"/>: 1 = normal.
    /// </summary>
    public void Montar(Color cor, Color cor2, float tamanho, float raioBase, float raioTopo, bool nucleo = true, float opacidade = 1f, float giro = 1f)
    {
        _tamanho = Mathf.Max(0.001f, tamanho);
        _nasceu = Time.time;
        var b = raioBase / _tamanho;
        var t = raioTopo / _tamanho;
        var escuro = Color.Lerp(cor, Color.black, 0.45f);
        var lista = new System.Collections.Generic.List<Camada>();
        if (nucleo) lista.Add(Criar("Nucleo", escuro, Mathf.Clamp01(1f * opacidade), false, b * 0.63f, t * 0.63f, 0.95f, 620f * giro, 1.6f, 0f));
        lista.Add(Criar("Meio", cor, Mathf.Clamp01(0.95f * opacidade), false, b, t, 1f, 430f * giro, 1.25f, 1.7f));
        lista.Add(Criar("Fora", Color.Lerp(cor2, Color.white, 0.25f), Mathf.Clamp01(0.7f * opacidade), true, b * 1.37f, t * 1.37f, 1.05f, 280f * giro, 0.9f, 3.1f));
        _camadas = lista.ToArray();
        AtualizarMalhas(0f);
    }

    /// <summary>Prévia (ferramentas): mostra o funil como estaria depois de <paramref name="segundos"/>.</summary>
    public void Avancar(float segundos)
    {
        _nasceu -= segundos;
        AtualizarMalhas(Time.time - _nasceu);
    }

    /// <summary>Encolhe e some (destrói o objeto no fim).</summary>
    public void Sumir(float duracao = 0.4f)
    {
        if (_some >= 0f) return;
        _some = Time.time;
        _duracaoSumir = Mathf.Max(0.05f, duracao);
        Destroy(gameObject, _duracaoSumir + 0.05f);
    }

    private Camada Criar(string nome, Color cor, float alfa, bool aditivo, float r0, float r1, float altura, float giro, float sobe, float fase)
    {
        var go = new GameObject("Funil" + nome);
        go.transform.SetParent(transform, false);
        var malha = new Mesh { name = "Funil" + nome };
        malha.MarkDynamic();
        var v = new Vector3[Aneis * (Lados + 1)];
        var uv = new Vector2[v.Length];
        var tri = new int[(Aneis - 1) * Lados * 6];
        var k = 0;
        for (var i = 0; i < Aneis; i++)
            for (var j = 0; j <= Lados; j++)
                uv[i * (Lados + 1) + j] = new Vector2(j / (float)Lados + i / (float)(Aneis - 1) * 0.9f, i / (float)(Aneis - 1)); // torcido: as listras sobem em espiral quando giram
        for (var i = 0; i < Aneis - 1; i++)
            for (var j = 0; j < Lados; j++)
            {
                int a = i * (Lados + 1) + j, b = a + 1, c = a + Lados + 1, d = c + 1;
                tri[k++] = a; tri[k++] = c; tri[k++] = b;
                tri[k++] = b; tri[k++] = c; tri[k++] = d;
            }
        malha.vertices = v;
        malha.uv = uv;
        malha.triangles = tri;
        go.AddComponent<MeshFilter>().sharedMesh = malha;
        var r = go.AddComponent<MeshRenderer>();
        var c0 = new Color(cor.r, cor.g, cor.b, alfa);
        var mat = aditivo ? EfeitosBatalha.MaterialDe(TexturaVento(), true) : Formas.MaterialSemLuz(c0, TexturaVento(), true);
        if (aditivo) mat.color = c0;
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);       // os dois lados (vê o de dentro pela abertura)
        if (mat.HasProperty("_CullMode")) mat.SetFloat("_CullMode", 0f);
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return new Camada
        {
            Raiz = go.transform, Malha = malha, Mat = mat, Vertices = v, R0 = r0, R1 = r1, Altura = altura,
            Giro = giro, SobeV = sobe, Fase = fase, Cor = cor, Alfa = alfa,
        };
    }

    private void Update()
    {
        if (_camadas == null) return;
        AtualizarMalhas(Time.time - _nasceu);
        var dt = Time.deltaTime;
        foreach (var c in _camadas)
        {
            // Gira em volta do eixo e as listras de vento sobem pela textura.
            c.Raiz.localRotation *= Quaternion.Euler(0f, -c.Giro * dt, 0f);
            var o = c.Mat.mainTextureOffset;
            // (só gira em u: a textura é torcida na malha, então as listras parecem subir; v fica parado para o
            //  esmaecer das pontas, que está na textura, ficar sempre nas pontas)
            o.x += c.Giro / 720f * c.SobeV * dt;
            c.Mat.mainTextureOffset = o;
            if (c.Mat.HasProperty("_BaseMap")) c.Mat.SetTextureOffset("_BaseMap", o);
        }
    }

    /// <summary>Monta os anéis: raio abrindo para cima (curva), eixo serpenteando e o crescer/sumir.</summary>
    private void AtualizarMalhas(float tempo)
    {
        var nascer = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(tempo / 0.3f));
        var sumir = _some >= 0f ? 1f - Mathf.Clamp01((Time.time - _some) / _duracaoSumir) : 1f;
        var escala = nascer * sumir;
        foreach (var c in _camadas)
        {
            var h = c.Altura * _tamanho * Mathf.Lerp(0.2f, 1f, escala);
            for (var i = 0; i < Aneis; i++)
            {
                var t = i / (float)(Aneis - 1);
                var raio = Mathf.Lerp(c.R0, c.R1, Mathf.Pow(t, 1.8f)) * _tamanho * Mathf.Max(0.05f, escala);
                // Eixo torto que balança: mais na ponta de cima.
                var curva = t * t * _tamanho * 0.16f;
                var centro = new Vector3(Mathf.Sin(t * 2.6f + tempo * 2.2f + c.Fase) * curva, t * h, Mathf.Cos(t * 2.1f + tempo * 1.7f + c.Fase) * curva);
                // Borda irregular: o raio pulsa um pouco por anel.
                raio *= 1f + 0.08f * Mathf.Sin(t * 9f - tempo * 6f + c.Fase);
                for (var j = 0; j <= Lados; j++)
                {
                    var a = j / (float)Lados * Mathf.PI * 2f;
                    c.Vertices[i * (Lados + 1) + j] = centro + new Vector3(Mathf.Cos(a) * raio, 0f, Mathf.Sin(a) * raio);
                }
            }
            c.Malha.vertices = c.Vertices;
            c.Malha.RecalculateBounds();
            var cor = c.Mat.color;
            cor.a = c.Alfa * Mathf.Clamp01(sumir * 1.5f);
            c.Mat.color = cor;
            if (c.Mat.HasProperty("_BaseColor")) c.Mat.SetColor("_BaseColor", cor);
        }
    }

    /// <summary>
    /// Listras de vento: faixas finas na horizontal (dão a volta no funil) que se rasgam ao longo da volta, com um
    /// véu fraco entre elas. Branca, para tingir. Repete na volta (u) sem emenda.
    /// </summary>
    private static Texture2D TexturaVento()
    {
        if (_texVento != null) return _texVento;
        const int w = 256, h = 128;
        _texVento = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, name = "VentoTornado" };
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var u = x / (float)w * Mathf.PI * 2f;
                var v = y / (float)h;
                // Periódico em u (seno/cosseno) para não ter emenda. Varia muito rápido em v e devagar em u:
                // listras finas e compridas dando a volta (vento), quebradas em pedaços pelo "rasgo".
                var faixa = Mathf.PerlinNoise(v * 40f + Mathf.Sin(u) * 0.35f + 5f, Mathf.Cos(u) * 0.35f + 9f);
                var rasgo = Mathf.PerlinNoise(Mathf.Sin(u) * 0.9f + 20f, Mathf.Cos(u) * 0.9f + v * 2.5f + 2f);
                var listra = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 0.7f, faixa));
                var a = listra * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.5f, rasgo));
                a = Mathf.Max(a, 0.42f * Mathf.Lerp(0.7f, 1f, rasgo)); // véu entre as listras (o funil não fica vazado demais)
                // Some nas pontas: embaixo afina no chão, em cima se desfaz (sem borda dura de "vaso").
                a *= Mathf.SmoothStep(0f, 1f, v / 0.12f) * Mathf.SmoothStep(0f, 1f, (1f - v) / 0.3f);
                var tom = Mathf.Lerp(0.75f, 1f, listra);
                _texVento.SetPixel(x, y, new Color(tom, tom, tom, Mathf.Clamp01(a)));
            }
        _texVento.Apply();
        return _texVento;
    }

    private void OnDestroy()
    {
        if (_camadas == null) return;
        foreach (var c in _camadas)
        {
            if (c.Malha != null) Destroy(c.Malha);
            if (c.Mat != null) Destroy(c.Mat);
        }
    }
}
