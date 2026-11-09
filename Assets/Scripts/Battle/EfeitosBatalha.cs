using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Efeitos visuais dos golpes na arena, feitos com placas que sempre olham para a câmera (brilhos e anéis):
/// carga de energia antes do disparo, explosão no impacto, escudo da guarda, aura do suporte e poeira do passo.
/// Não usa a escala dos Digimon: cada efeito é um objeto solto na cena, com o tamanho em unidades do mundo.
/// </summary>
public class EfeitosBatalha : MonoBehaviour
{
    private static EfeitosBatalha _instancia;

    private static EfeitosBatalha I
    {
        get
        {
            if (_instancia == null) _instancia = new GameObject("EfeitosBatalha").AddComponent<EfeitosBatalha>();
            return _instancia;
        }
    }

    // ------------------------------------------------------------ Texturas de efeito
    // Kenney "Particle Pack" e "Smoke Particles" (CC0, domínio público) em Resources/VFX/Kenney: faíscas, estrelas,
    // magia, brilhos, anéis, cortes, chamas e fumaça, mais duas folhas 3x3 (explosao_atlas e poeira_atlas).

    private static readonly Dictionary<string, Texture2D> _texturas = new Dictionary<string, Texture2D>();
    private static readonly Dictionary<Texture, Material> _matAditivo = new Dictionary<Texture, Material>();
    private static readonly Dictionary<Texture, Material> _matFumaca = new Dictionary<Texture, Material>();

    /// <summary>Textura de efeito pelo nome (ex.: "spark_01", "star_06", "magic_02"). Sem ela, o brilho redondo de sempre.</summary>
    public static Texture2D Tex(string nome)
    {
        if (!_texturas.TryGetValue(nome, out var t))
        {
            t = Resources.Load<Texture2D>("VFX/Kenney/" + nome);
            _texturas[nome] = t;
        }
        return t != null ? t : Formas.Brilho().texture;
    }

    /// <summary>Material de partícula com esta textura: aditivo (energia, luz) ou mistura normal (fumaça, poeira).</summary>
    public static Material MaterialDe(Texture tex, bool aditivo)
    {
        if (tex == null) return MaterialParticula();
        if (FundoClaro) aditivo = false; // luz somada some no fundo branco
        var cache = aditivo ? _matAditivo : _matFumaca;
        if (cache.TryGetValue(tex, out var m) && m != null) return m;
        m = new Material(MaterialBase(aditivo)) { name = (aditivo ? "Luz_" : "Fumaca_") + tex.name };
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        m.mainTexture = tex;
        cache[tex] = m;
        return m;
    }

    // ------------------------------------------------------------ Partículas e linhas (ataques especiais)

    /// <summary>
    /// Fundo claro (a arena branca sem AR): luz somada (aditivo) não aparece sobre branco, então os efeitos usam
    /// mistura normal (cor por cima). No AR, com o mundo real de fundo, o brilho somado fica bonito.
    /// A ArenaRede liga isto ao montar a arena sem AR.
    /// </summary>
    public static bool FundoClaro;

    /// <summary>Tamanho dos efeitos: na arena sem AR a câmera fica longe (vista isométrica), então eles crescem.</summary>
    public static float Escala => FundoClaro ? 1.7f : 1f;

    /// <summary>
    /// Versão "acesa" da cor de um efeito. No escuro (AR) clareia em direção ao branco; no fundo branco o branco some,
    /// então em vez disso a cor fica mais viva e um pouco mais escura (aparece sobre o branco).
    /// </summary>
    public static Color Claro(Color cor, float quanto)
    {
        if (!FundoClaro) return Color.Lerp(cor, Color.white, quanto);
        Color.RGBToHSV(cor, out var h, out var s, out var v);
        var viva = Color.HSVToRGB(h, Mathf.Min(1f, s * 1.25f + 0.15f), Mathf.Clamp01(v * 0.92f));
        viva.a = cor.a;
        return viva;
    }

    private static Material _baseAditivo, _baseAlfa;

    /// <summary>
    /// Material de partícula (brilho de energia), com o shader de partículas do URP — o mesmo do Ripple dos Digimon,
    /// então ele já entra no build. Usa a cor de cada partícula / linha. Aditivo, menos no fundo claro.
    /// </summary>
    public static Material MaterialParticula() => MaterialBase(!FundoClaro);

    private static Material MaterialBase(bool aditivo)
    {
        var cache = aditivo ? _baseAditivo : _baseAlfa;
        if (cache != null) return cache;
        // Cópia do modelo salvo (as variações de shader dele vão no build do celular).
        var m = MateriaisBuild.Copia(aditivo ? "ParticulaBatalha" : "ParticulaBatalhaAlfa", () => CriarMaterialBase(aditivo));
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Formas.Brilho().texture);
        m.mainTexture = Formas.Brilho().texture;
        if (aditivo) _baseAditivo = m; else _baseAlfa = m;
        return m;
    }

    /// <summary>Monta o material de partícula do zero (usado para gerar o modelo salvo no editor).</summary>
    public static Material CriarMaterialBase(bool aditivo)
    {
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
        Material m;
        if (shader == null) m = Formas.CriarSemLuz(true);
        else
        {
            m = new Material(shader) { name = aditivo ? "ParticulaBatalha" : "ParticulaBatalhaAlfa" };
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", aditivo ? 2f : 0f); // 2 = aditivo, 0 = alfa
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)(aditivo ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        return m;
    }

    private static Material _materialQuadrado;

    /// <summary>Igual ao de partícula, mas com textura lisa: cada partícula vira um quadradinho.</summary>
    public static Material MaterialQuadrado()
    {
        if (_materialQuadrado != null) return _materialQuadrado;
        _materialQuadrado = new Material(MaterialBase(false)) { name = "ParticulaQuadrada" }; // cor por cima (aparece em qualquer fundo)
        if (_materialQuadrado.HasProperty("_BaseMap")) _materialQuadrado.SetTexture("_BaseMap", Texture2D.whiteTexture);
        _materialQuadrado.mainTexture = Texture2D.whiteTexture;
        return _materialQuadrado;
    }

    /// <summary>Configuração de um sistema de partículas criado por código.</summary>
    public struct Particulas
    {
        public Color Cor;
        public float Tamanho;           // tamanho de cada partícula (mundo)
        public float Vida;              // segundos
        public float Velocidade;        // mundo/s
        public float Taxa;              // partículas por segundo (0 = só a rajada)
        public int Rajada;              // partículas de uma vez no começo
        public ParticleSystemShapeType Forma;
        public float Raio;              // raio da forma (esfera/círculo/cone)
        public float Angulo;            // abertura do cone (graus)
        public float Duracao;           // quanto tempo emite
        public float Gravidade;         // >0 cai, <0 sobe
        public bool Crescer;            // cresce em vez de encolher ao longo da vida
        public float Ruido;             // tremidinha (fogo, faíscas)
        public bool Quadrado;           // quadradinhos sólidos (dados digitais) em vez de brilho redondo
        public Texture Textura;         // textura da partícula (EfeitosBatalha.Tex); null = brilho redondo
        public bool Fumaca;             // mistura normal (fumaça, poeira) em vez de luz somada
        public float Esticar;           // >0: risco esticado no sentido do movimento (faíscas, estilhaços)
        public int Atlas;               // >1: a textura é uma folha Atlas x Atlas; cada partícula pega um quadro
        public float Giro;              // graus por segundo que cada partícula gira (sorteado entre -Giro e +Giro)
        public bool EmPe;               // sem rotação inicial sorteada (chamas sempre com a ponta para cima)
    }

    /// <summary>Cria, configura e solta um sistema de partículas (some sozinho quando termina).</summary>
    public static ParticleSystem Emitir(string nome, Vector3 pos, Quaternion rot, Particulas p, Transform seguir = null)
    {
        var go = new GameObject("Particulas_" + nome);
        go.transform.SetPositionAndRotation(pos, rot);
        if (seguir != null) go.transform.SetParent(seguir, true);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = Mathf.Max(0.05f, p.Duracao);
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(p.Vida * 0.6f, p.Vida);
        main.startSpeed = new ParticleSystem.MinMaxCurve(p.Velocidade * 0.5f * Escala, p.Velocidade * Escala);
        main.startSize = new ParticleSystem.MinMaxCurve(p.Tamanho * 0.6f * Escala, p.Tamanho * Escala);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        if (p.EmPe) main.startRotation = 0f;
        var claro = Color.Lerp(p.Cor, Color.white, 0.45f);
        claro.a = p.Cor.a; // clareia só a cor, sem mexer na transparência pedida
        main.startColor = new ParticleSystem.MinMaxGradient(p.Cor, claro);
        main.gravityModifier = p.Gravidade;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emissao = ps.emission;
        emissao.rateOverTime = p.Taxa;
        if (p.Rajada > 0) emissao.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)p.Rajada) });

        var forma = ps.shape;
        forma.shapeType = p.Forma;
        forma.radius = Mathf.Max(0.0001f, p.Raio * Escala);
        forma.angle = p.Angulo;

        var cor = ps.colorOverLifetime;
        cor.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        cor.color = g;

        var tamanho = ps.sizeOverLifetime;
        tamanho.enabled = true;
        tamanho.size = new ParticleSystem.MinMaxCurve(1f, p.Crescer ? AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f) : AnimationCurve.Linear(0f, 1f, 1f, 0.1f));

        if (p.Ruido > 0f)
        {
            var ruido = ps.noise;
            ruido.enabled = true;
            ruido.strength = p.Ruido;
            ruido.frequency = 1.5f;
        }

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = p.Quadrado ? MaterialQuadrado() : p.Textura != null ? MaterialDe(p.Textura, !p.Fumaca) : MaterialParticula();
        if (p.Quadrado) main.startRotation = 0f; // quadradinhos alinhados, como pixels
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (p.Esticar > 0f)
        {
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = p.Esticar;
            r.lengthScale = 1.5f;
        }
        if (p.Atlas > 1)
        {
            var folha = ps.textureSheetAnimation;
            folha.enabled = true;
            folha.mode = ParticleSystemAnimationMode.Grid;
            folha.numTilesX = folha.numTilesY = p.Atlas;
            folha.animation = ParticleSystemAnimationType.WholeSheet;
            folha.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f); // um quadro sorteado por partícula
        }
        if (p.Giro != 0f)
        {
            var giro = ps.rotationOverLifetime;
            giro.enabled = true;
            giro.z = new ParticleSystem.MinMaxCurve(-p.Giro * Mathf.Deg2Rad, p.Giro * Mathf.Deg2Rad);
        }

        ps.Play();
        return ps;
    }

    /// <summary>Linha brilhante (raio, relâmpago, corte). Some sozinha depois de <paramref name="duracao"/>.</summary>
    public static LineRenderer Linha(string nome, Vector3[] pontos, float largura, Color cor, float duracao)
    {
        var go = new GameObject("Linha_" + nome);
        var l = go.AddComponent<LineRenderer>();
        l.sharedMaterial = MaterialParticula();
        l.positionCount = pontos.Length;
        l.SetPositions(pontos);
        l.widthMultiplier = largura;
        l.numCapVertices = 4;
        l.startColor = l.endColor = cor;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false;
        l.alignment = LineAlignment.View;
        I.StartCoroutine(I.SumirLinha(l, largura, cor, duracao));
        return l;
    }

    private IEnumerator SumirLinha(LineRenderer l, float largura, Color cor, float duracao)
    {
        for (float k = 0; k < duracao && l != null; k += Time.deltaTime)
        {
            var p = k / duracao;
            l.widthMultiplier = largura * (p < 0.15f ? p / 0.15f : 1f - (p - 0.15f) / 0.85f * 0.7f);
            var c = cor;
            c.a = cor.a * (1f - p * p);
            l.startColor = l.endColor = c;
            yield return null;
        }
        if (l != null) Destroy(l.gameObject);
    }

    /// <summary>Roda uma rotina de efeito que não depende de nenhum Digimon (continua mesmo se ele sumir).</summary>
    public static void Rodar(IEnumerator rotina) => I.StartCoroutine(rotina);

    /// <summary>Placa (brilho, anel, raios) solta na cena, virada para a câmera.</summary>
    public static GameObject PlacaSolta(Sprite sprite, Color cor, Vector3 pos, float tamanho, bool aditivo = false) =>
        Placa("Placa", sprite.texture, cor, pos, tamanho, aditivo);

    /// <summary>Placa solta com uma textura de efeito (EfeitosBatalha.Tex).</summary>
    public static GameObject PlacaSolta(Texture textura, Color cor, Vector3 pos, float tamanho, bool aditivo = false) =>
        Placa("Placa", textura, cor, pos, tamanho, aditivo);

    /// <summary>Faz uma placa abrir e sumir (onda, clarão).</summary>
    public static void AbrirESumirPlaca(GameObject go, float de, float para, float duracao) => I.StartCoroutine(I.AbrirESumir(go, de, para, duracao));

    // ------------------------------------------------------------ Efeitos

    /// <summary>Energia juntando no ponto do disparo (cresce enquanto o Digimon se prepara). Destrua ao disparar.</summary>
    public static GameObject Carga(Transform seguir, Vector3 deslocamento, float tamanho, Color cor, float duracao)
    {
        var brilho = Placa("Carga", Tex("light_01"), cor, seguir.position + seguir.rotation * deslocamento, 0.01f, aditivo: true);
        I.StartCoroutine(I.Crescer(brilho.transform, seguir, deslocamento, tamanho, duracao));
        // Círculo mágico girando e se fechando em volta da energia.
        var anel = Placa("CargaAnel", Tex("magic_03"), new Color(cor.r, cor.g, cor.b, 0.9f), brilho.transform.position, tamanho * 1.8f, aditivo: true);
        // Miolo branco no centro da carga.
        var miolo = Placa("CargaMiolo", Tex("light_03"), FundoClaro ? Claro(cor, 1f) : new Color(1f, 1f, 1f, 0.9f), brilho.transform.position, tamanho * 0.6f, aditivo: true);
        miolo.transform.SetParent(brilho.transform, true);
        anel.transform.SetParent(brilho.transform, true);
        I.StartCoroutine(I.Encolher(anel.transform, tamanho * 1.8f, tamanho * 0.35f, duracao, girar: 420f));
        // Faíscas sendo puxadas para o centro.
        var puxando = Emitir("CargaFaiscas", brilho.transform.position, Quaternion.identity, new Particulas
        {
            Cor = Claro(cor, 0.4f), Tamanho = tamanho * 0.25f, Vida = 0.3f, Velocidade = -tamanho * 3.5f,
            Taxa = 40f, Forma = ParticleSystemShapeType.Sphere, Raio = tamanho * 1.2f, Duracao = duracao, Textura = Tex("spark_04"), Giro = 200f
        });
        if (puxando != null) puxando.transform.SetParent(brilho.transform, true);
        return brilho;
    }

    /// <summary>Explosão no impacto: clarão + anel que se abre. Crítico e golpe forte são maiores.</summary>
    public static void Impacto(Vector3 ponto, float tamanho, Color cor, bool forte)
    {
        var f = forte ? 1.6f : 1f;
        // Clarão, estrela de impacto girando, onda e estilhaços de luz voando para fora.
        var clarao = Placa("Clarao", Tex("light_01"), Claro(cor, 0.55f), ponto, tamanho * f, aditivo: true);
        I.StartCoroutine(I.AbrirESumir(clarao, tamanho * 0.8f * f, tamanho * 2f * f, 0.2f));
        var estrela = Placa("Estrela", Tex(forte ? "star_06" : "star_04"), Claro(cor, 0.7f), ponto, tamanho * 0.6f * f, aditivo: true);
        I.StartCoroutine(I.AbrirESumir(estrela, tamanho * 0.6f * f, tamanho * 1.9f * f, forte ? 0.3f : 0.2f, girar: Random.value < 0.5f ? 200f : -200f));
        var anel = Placa("Onda", Tex("circle_05"), cor, ponto, tamanho * 0.4f, aditivo: true);
        I.StartCoroutine(I.AbrirESumir(anel, tamanho * 0.4f, tamanho * 2.6f * f, 0.35f));
        Emitir("Estilhacos", ponto, Quaternion.identity, new Particulas
        {
            Cor = Claro(cor, 0.5f), Tamanho = tamanho * 0.16f, Vida = 0.25f, Velocidade = tamanho * 8f,
            Rajada = forte ? 18 : 9, Forma = ParticleSystemShapeType.Sphere, Raio = tamanho * 0.05f, Duracao = 0.05f,
            Textura = Tex("spark_01"), Esticar = 0.05f
        });
        if (forte)
        {
            var raios = Placa("Raios", Tex("spark_06"), FundoClaro ? Claro(cor, 1f) : new Color(1f, 1f, 1f, 0.85f), ponto, tamanho, aditivo: true);
            I.StartCoroutine(I.AbrirESumir(raios, tamanho, tamanho * 2.4f, 0.3f, girar: 220f));
        }
    }

    /// <summary>Bolha de escudo enquanto ele se defende.</summary>
    public static void Escudo(Transform seguir, Vector3 deslocamento, float tamanho, float duracao)
    {
        var escudo = Placa("Escudo", Formas.Anel(), new Color(0.55f, 0.85f, 1f, 0.9f), seguir.position + deslocamento, tamanho);
        var miolo = Placa("EscudoMiolo", Formas.Brilho(), new Color(0.55f, 0.85f, 1f, 0.35f), seguir.position + deslocamento, tamanho);
        miolo.transform.SetParent(escudo.transform, true);
        I.StartCoroutine(I.Seguir(escudo, seguir, deslocamento, tamanho, duracao));
    }

    /// <summary>Aura subindo em volta do Digimon (técnica de suporte, ex.: Attack Charge).</summary>
    public static void Aura(Transform seguir, float altura, Color cor)
    {
        for (var i = 0; i < 3; i++)
            I.StartCoroutine(I.AnelSubindo(seguir, altura, cor, i * 0.15f));
    }

    /// <summary>Poeira no chão (investida e passo rápido).</summary>
    public static void Poeira(Vector3 pe, float tamanho, float alfa = 1f)
    {
        // Nuvenzinhas de poeira (folha de fumaça), abrindo para os lados e sumindo.
        Emitir("Poeira", pe + Vector3.up * tamanho * 0.12f, Quaternion.Euler(-90f, 0f, 0f), new Particulas
        {
            Cor = new Color(0.86f, 0.82f, 0.74f, Mathf.Clamp01(0.75f * alfa)), Tamanho = tamanho * 0.55f, Vida = 0.55f, Velocidade = tamanho * 1.3f,
            Rajada = 7, Forma = ParticleSystemShapeType.Circle, Raio = tamanho * 0.25f, Duracao = 0.05f, Gravidade = -0.05f,
            Crescer = true, Textura = Tex("poeira_atlas"), Atlas = 3, Fumaca = true, Giro = 90f
        });
    }

    // ------------------------------------------------------------ Peças

    private static GameObject Placa(string nome, Sprite sprite, Color cor, Vector3 pos, float tamanho, bool aditivo = false) =>
        Placa(nome, sprite.texture, cor, pos, tamanho, aditivo);

    private static GameObject Placa(string nome, Texture textura, Color cor, Vector3 pos, float tamanho, bool aditivo = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "Efeito_" + nome;
        Destroy(go.GetComponent<Collider>());
        var r = go.GetComponent<Renderer>();
        if (aditivo)
        {
            // Brilho de energia: soma luz (fica claro e "aceso" em vez de uma mancha de cor).
            var m = new Material(MaterialParticula());
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", textura);
            m.mainTexture = textura;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
            m.color = cor;
            r.material = m;
        }
        else r.material = Formas.MaterialSemLuz(cor, textura, true);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * Mathf.Max(0.0001f, tamanho * Escala);
        go.AddComponent<OlharCamera>();
        if (FundoClaro && aditivo) Contorno(go, textura, cor);
        return go;
    }

    /// <summary>
    /// Arena branca: uma cópia um pouco maior e escura da placa, atrás dela, para o efeito destacar do fundo
    /// (como o contorno de um desenho).
    /// </summary>
    private static void Contorno(GameObject placa, Texture textura, Color cor)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = "Contorno";
        Destroy(go.GetComponent<Collider>());
        var escuro = Color.Lerp(cor, Color.black, 0.35f);
        escuro.a = cor.a * 0.5f;
        var m = new Material(MaterialBase(false));
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", textura);
        m.mainTexture = textura;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", escuro);
        m.color = escuro;
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 1; // sempre atrás da placa
        var r = go.GetComponent<Renderer>();
        r.material = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        go.transform.SetParent(placa.transform, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one * 1.2f;
    }

    private static void Alfa(GameObject go, float a)
    {
        var m = go.GetComponent<Renderer>().material;
        var c = m.color;
        c.a = a;
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        // O contorno escuro some junto.
        var contorno = go.transform.Find("Contorno");
        if (contorno == null) return;
        var mc = contorno.GetComponent<Renderer>().material;
        var cc = mc.color;
        cc.a = a * 0.5f;
        mc.color = cc;
        if (mc.HasProperty("_BaseColor")) mc.SetColor("_BaseColor", cc);
    }

    private IEnumerator Crescer(Transform t, Transform seguir, Vector3 deslocamento, float tamanho, float duracao)
    {
        for (float k = 0; k < duracao && t != null; k += Time.deltaTime)
        {
            if (seguir != null) t.position = seguir.position + seguir.rotation * deslocamento;
            var pulso = 1f + Mathf.Sin(Time.time * 40f) * 0.08f;
            t.localScale = Vector3.one * Mathf.Lerp(tamanho * 0.15f, tamanho, k / duracao) * pulso * Escala;
            yield return null;
        }
    }

    private IEnumerator Encolher(Transform t, float de, float para, float duracao, float girar = 0f)
    {
        var olhar = t != null ? t.GetComponent<OlharCamera>() : null;
        for (float k = 0; k < duracao && t != null; k += Time.deltaTime)
        {
            t.localScale = Vector3.one * Mathf.Lerp(de, para, k / duracao);
            if (olhar != null) olhar.giro += girar * Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator AbrirESumir(GameObject go, float de, float para, float duracao, float girar = 0f)
    {
        var a0 = go.GetComponent<Renderer>().material.color.a;
        for (float k = 0; k < duracao && go != null; k += Time.deltaTime)
        {
            var p = k / duracao;
            go.transform.localScale = Vector3.one * Mathf.Lerp(de, para, 1f - (1f - p) * (1f - p)) * Escala;
            if (girar != 0f) go.GetComponent<OlharCamera>().giro += girar * Time.deltaTime;
            Alfa(go, a0 * (1f - p));
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    private IEnumerator Seguir(GameObject go, Transform seguir, Vector3 deslocamento, float tamanho, float duracao)
    {
        for (float k = 0; k < duracao && go != null; k += Time.deltaTime)
        {
            if (seguir != null) go.transform.position = seguir.position + deslocamento;
            var entrada = Mathf.Clamp01(k / 0.1f);
            var saida = Mathf.Clamp01((duracao - k) / 0.15f);
            go.transform.localScale = Vector3.one * tamanho * Mathf.Lerp(0.7f, 1f, entrada);
            Alfa(go, 0.9f * Mathf.Min(entrada, saida));
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    private IEnumerator AnelSubindo(Transform seguir, float altura, Color cor, float atraso)
    {
        yield return new WaitForSeconds(atraso);
        if (seguir == null) yield break;
        var anel = Placa("Aura", Formas.Anel(), cor, seguir.position, altura * 0.9f);
        Destroy(anel.GetComponent<OlharCamera>());
        anel.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // deitado no chão, subindo
        const float duracao = 0.6f;
        for (float k = 0; k < duracao && anel != null; k += Time.deltaTime)
        {
            var p = k / duracao;
            if (seguir != null) anel.transform.position = seguir.position + Vector3.up * altura * p;
            anel.transform.localScale = Vector3.one * altura * Mathf.Lerp(0.9f, 0.5f, p);
            Alfa(anel, 0.85f * (1f - p));
            yield return null;
        }
        if (anel != null) Destroy(anel);
    }
}
