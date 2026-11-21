using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Cria o modelo de um Digimon pronto para lutar: tira os scripts do mapa, coloca física e animação
/// e ajusta o tamanho para uma altura certa (os prefabs têm escalas muito diferentes entre si).
/// </summary>
public static class DigimonVisual
{
    /// <summary>
    /// Fração da altura da luta para cada um, pelo tamanho da régua de tamanhos: o maior fica com a altura cheia (1)
    /// e o outro proporcionalmente menor. Assim a arena e a câmera continuam enquadradas para o maior.
    /// </summary>
    public static void FracaoPorTamanho(DigimonBase a, DigimonBase b, out float fa, out float fb)
    {
        var pa = TamanhoRegua(a);
        var pb = TamanhoRegua(b);
        var maior = Mathf.Max(pa, pb, 0.0001f);
        fa = pa / maior;
        fb = pb / maior;
    }

    // ------------------------------------------------------------ Tamanho da régua
    // A régua de tamanhos grava a altura de cada modelo (pose idle, escala do prefab) em
    // Resources/Digimons/altura_regua.txt, com a linha "_referencia" (o tamanho 1). O tamanho no jogo é
    // altura / referência x Ajuste: o mesmo que se vê na régua.

    private static Dictionary<string, float> _alturas;
    private static float _referencia;

    /// <summary>Tamanho do Digimon como na régua (1 = tamanho de referência). Já inclui o Ajuste.</summary>
    public static float TamanhoRegua(DigimonBase ficha)
    {
        if (ficha == null) return 1f;
        if (_alturas == null) CarregarAlturas();
        var rel = _referencia > 0f && _alturas.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var h) ? h / _referencia : 1f;
        return rel * Ajuste(ficha);
    }

    private static void CarregarAlturas()
    {
        _alturas = new Dictionary<string, float>();
        _referencia = 0f;
        var texto = Resources.Load<TextAsset>("Digimons/altura_regua");
        if (texto == null) return;
        foreach (var linha in texto.text.Split('\n'))
        {
            var l = linha.Trim();
            if (l.Length == 0 || l.StartsWith("#")) continue;
            var i = l.IndexOf('=');
            if (i <= 0) continue;
            if (!float.TryParse(l.Substring(i + 1).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var a) || a <= 0f) continue;
            var nome = l.Substring(0, i).Trim();
            if (nome == "_referencia") _referencia = a;
            else _alturas[CatalogoDigimon.Normalizar(nome)] = a;
        }
    }

    /// <param name="alturaVelocidade">Altura usada para a velocidade de andar (padrão: a própria). Na luta é a altura
    /// cheia, para o de estágio menor não ficar mais lento só por estar menor.</param>
    public static CriaturaArena Criar(DigimonBase ficha, GameObject modelo, Transform ponto, float altura, Transform pai = null, float alturaVelocidade = -1f)
    {
        var alturaAndar = (alturaVelocidade > 0f ? alturaVelocidade : altura) * Ajuste(ficha);
        var origem = modelo != null ? modelo : ficha != null ? ficha.Prefab : null;
        if (origem == null) return null;

        // O modelo fica dentro de um "suporte": a escala e o movimento vão no suporte, que nenhuma animação mexe.
        // (Clipes com curva de escala na raiz ou nos ossos sobrescreviam a escala aplicada no próprio modelo,
        // e o Digimon ficava gigante ou minúsculo assim que a animação começava.)
        var go = new GameObject((ficha != null ? ficha.Name.Trim() : origem.name) + "_Batalha");
        go.transform.SetPositionAndRotation(ponto.position, ponto.rotation);
        if (pai != null) go.transform.SetParent(pai, true);
        var corpo = Object.Instantiate(origem, go.transform);
        corpo.transform.localPosition = Vector3.zero;
        corpo.transform.localRotation = Quaternion.identity;

        // Scripts que só fazem sentido no mapa.
        foreach (var c in corpo.GetComponents<WildDigimon>()) Object.Destroy(c);
        foreach (var c in corpo.GetComponents<DigimonMapa>()) Object.Destroy(c);
        foreach (var c in corpo.GetComponents<MapDigimon>()) Object.Destroy(c);
        // O anel de partículas (Ripple) é do mapa: na batalha o modelo é ampliado e ele ficava gigante.
        foreach (var ps in corpo.GetComponentsInChildren<ParticleSystem>(true))
            if (ps.name.StartsWith("Ripple")) ps.gameObject.SetActive(false);
        // Física e luta ficam no suporte.
        foreach (var r in corpo.GetComponentsInChildren<Rigidbody>()) { r.isKinematic = true; Object.Destroy(r); }
        var original = corpo.GetComponent<CriaturaArena>(); // alguns prefabs trazem nomes de animação próprios

        // Animação: usa o controller da ficha se o modelo não tiver um.
        var animator = corpo.GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController == null && ficha != null && ficha.Animator != null)
            animator.runtimeAnimatorController = ficha.Animator.runtimeAnimatorController;
        if (animator != null)
        {
            TrocarAnimacoesQuebradas(animator);
            animator.applyRootMotion = false;
            animator.enabled = true;
            animator.Rebind();
            animator.Update(0f); // já na pose da animação: a medida abaixo é a do Digimon como ele aparece
        }
        // Limites que acompanham a animação (senão o Unity esconde partes ou mede errado).
        foreach (var s in corpo.GetComponentsInChildren<SkinnedMeshRenderer>()) s.updateWhenOffscreen = true;
        CorrigirLimitesInvalidos(corpo);
        // A malha não encolhe/estica na troca de animação (bug de mistura do Mecanim em objetos que não são ossos).
        TravaEscala.Aplicar(corpo);

        // Física: cinemática (anda por script, não cai nem empurra o outro).
        var rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        // (o Ajuste da régua já vem na altura pedida, pela FracaoPorTamanho)
        Normalizar(go, ponto.position, altura, animada: true);

        var criatura = go.AddComponent<CriaturaArena>();
        if (original != null)
        {
            criatura.nomeAnimacaoAtaque = original.nomeAnimacaoAtaque;
            criatura.nomeAnimacaoEspecial = original.nomeAnimacaoEspecial;
            criatura.chanceDeEspecial = original.chanceDeEspecial;
            criatura.tempoEntreAtaques = original.tempoEntreAtaques;
            Object.Destroy(original);
        }
        criatura.enabled = true;
        criatura.rb = rb;
        criatura.animator = animator;
        if (animator != null) animator.enabled = true;
        criatura.podeLutar = false;
        criatura.velocidadeMovimento = alturaAndar * 1.2f / Mathf.Max(0.0001f, go.transform.lossyScale.x);
        criatura.distanciaParada = altura * 0.9f / Mathf.Max(0.0001f, go.transform.lossyScale.x);
        return criatura;
    }

    // ------------------------------------------------------------ Ajuste de tamanho
    // Multiplicador por espécie em Resources/Digimons/ajuste_tamanho.txt (1 = tamanho normal; 1.5 = 50% maior;
    // 0.5 = metade). Vale no mapa (parceiro e selvagens), na batalha e na Care.

    private static Dictionary<string, float> _ajustes;

    /// <summary>Multiplicador de tamanho da espécie (ajuste_tamanho.txt). 1 se não estiver lá.</summary>
    public static float Ajuste(DigimonBase ficha)
    {
        if (ficha == null) return 1f;
        if (_ajustes == null) CarregarAjustes();
        return _ajustes.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var a) ? a : 1f;
    }

    private static void CarregarAjustes()
    {
        _ajustes = new Dictionary<string, float>();
        var texto = Resources.Load<TextAsset>("Digimons/ajuste_tamanho");
        if (texto == null) return;
        foreach (var linha in texto.text.Split('\n'))
        {
            var l = linha.Trim();
            if (l.Length == 0 || l.StartsWith("#")) continue;
            var i = l.IndexOf('=');
            if (i <= 0) continue;
            if (float.TryParse(l.Substring(i + 1).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var a) && a > 0f)
                _ajustes[CatalogoDigimon.Normalizar(l.Substring(0, i))] = a;
        }
    }

    // ------------------------------------------------------------ Animações quebradas
    // Em muitos FBX o clipe attack01 tem as curvas dos ossos duplicadas (um jogo em metros e outro em centímetros).
    // O Mecanim mistura as duas e o esqueleto "explode": o Digimon sobe/some ou fica gigante no golpe físico
    // (ex.: Heavy Strike do Dorumon). Os controllers afetados estão em Resources/Digimons/animacoes_quebradas.txt
    // (gerado no editor); na batalha o attack01 deles vira o attack02 (ou o special01, se não houver).

    private static HashSet<string> _quebrados;

    private static void TrocarAnimacoesQuebradas(Animator animator)
    {
        var ctrl = animator.runtimeAnimatorController;
        if (ctrl == null) return;
        if (_quebrados == null)
        {
            _quebrados = new HashSet<string>();
            var texto = Resources.Load<TextAsset>("Digimons/animacoes_quebradas");
            if (texto != null)
                foreach (var linha in texto.text.Split('\n'))
                {
                    var l = linha.Trim();
                    if (l.Length > 0 && !l.StartsWith("#")) _quebrados.Add(l);
                }
        }
        var nome = ctrl is AnimatorOverrideController o && o.runtimeAnimatorController != null ? o.runtimeAnimatorController.name : ctrl.name;
        if (!_quebrados.Contains(nome)) return;

        AnimationClip quebrado = null, substituto = null, especial = null;
        foreach (var c in ctrl.animationClips)
        {
            if (c == null) continue;
            if (c.name == "attack01") quebrado = c;
            else if (c.name == "attack02") substituto = c;
            else if (c.name == "special01") especial = c;
        }
        substituto = substituto != null ? substituto : especial;
        if (quebrado == null || substituto == null) return;
        var troca = new AnimatorOverrideController(ctrl);
        troca[quebrado] = substituto;
        animator.runtimeAnimatorController = troca;
    }

    /// <summary>Altura (em unidades do mundo) de um modelo, contando só as malhas.</summary>
    private static bool Valido(Bounds b) =>
        !(float.IsNaN(b.center.x) || float.IsNaN(b.center.y) || float.IsNaN(b.center.z) ||
          float.IsInfinity(b.extents.x) || float.IsInfinity(b.extents.y) || float.IsInfinity(b.extents.z) || b.extents.x < 0f);

    /// <summary>
    /// Peças que o modelo esconde zerando a escala de um osso (ShineGreymon: escudo e asas extras no idle) ficam com a
    /// caixa de limites inválida (NaN) quando ela acompanha a pose — o Unity enche o console de "Invalid AABB".
    /// Chame depois de posar o modelo: essas peças passam a usar uma caixa fixa (a do corpo todo, com folga) presa
    /// à raiz do esqueleto, que nunca encolhe. As outras não mudam.
    /// </summary>
    public static void CorrigirLimitesInvalidos(GameObject go)
    {
        if (go == null) return;
        var malhas = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        List<SkinnedMeshRenderer> ruins = null;
        var temCaixa = false;
        var caixa = new Bounds();
        foreach (var s in malhas)
        {
            var b = s.bounds;
            if (!Valido(b)) { (ruins ??= new List<SkinnedMeshRenderer>()).Add(s); continue; }
            if (b.size.sqrMagnitude <= 0f) continue;
            if (!temCaixa) { caixa = b; temCaixa = true; } else caixa.Encapsulate(b);
        }
        if (ruins == null || !temCaixa) return;
        caixa.Expand(caixa.size.magnitude * 0.5f); // folga: a peça escondida pode sair do corpo quando aparece
        foreach (var s in ruins)
        {
            // Raiz estável: sobe do osso atual até um que não esteja com escala zero (normalmente o J_root).
            var raiz = s.rootBone != null ? s.rootBone : s.transform;
            for (var t = raiz; t != null && t != go.transform.parent; t = t.parent)
                if (t.lossyScale.sqrMagnitude > 1e-12f && (t.name == "J_root" || t.parent == null || t.parent == go.transform)) { raiz = t; break; }
            while (raiz != null && raiz.lossyScale.sqrMagnitude <= 1e-12f) raiz = raiz.parent;
            if (raiz == null) raiz = go.transform;
            // Caixa do corpo (mundo) levada para o espaço da raiz: os 8 cantos.
            var local = new Bounds(raiz.InverseTransformPoint(caixa.min), Vector3.zero);
            for (var i = 0; i < 8; i++)
            {
                var canto = new Vector3((i & 1) == 0 ? caixa.min.x : caixa.max.x, (i & 2) == 0 ? caixa.min.y : caixa.max.y, (i & 4) == 0 ? caixa.min.z : caixa.max.z);
                local.Encapsulate(raiz.InverseTransformPoint(canto));
            }
            s.updateWhenOffscreen = false;
            s.rootBone = raiz;
            s.localBounds = local;
        }
    }

    public static float Altura(GameObject go)
    {
        var b = Limites(go, out var ok);
        return ok ? b.size.y : 0f;
    }

    private static void Normalizar(GameObject go, Vector3 chao, float altura, bool animada = false)
    {
        var b = animada ? LimitesAnimados(go, out var ok) : Limites(go, out ok);
        if (!ok || !Finito(b) || b.size.y <= 0.00001f) return;
        go.transform.localScale *= altura / b.size.y;
        b = animada ? LimitesAnimados(go, out _) : Limites(go, out _);
        // Pés no chão, centralizado no ponto.
        go.transform.position += new Vector3(chao.x - b.center.x, chao.y - b.min.y, chao.z - b.center.z);
    }

    /// <summary>
    /// Limites da malha na pose atual da animação (a malha deformada pelos ossos), não da pose de importação.
    /// Os limites comuns de um SkinnedMeshRenderer vêm do arquivo e não mudam com a escala dos ossos.
    /// </summary>
    /// <summary>Limites reais da malha na pose atual (em mundo), mesmo quando o modelo vem com os limites do arquivo errados.</summary>
    public static Bounds LimitesReais(GameObject go, out bool ok) => LimitesAnimados(go, out ok);

    private static Bounds LimitesAnimados(GameObject go, out bool ok)
    {
        ok = false;
        var b = new Bounds();
        var malha = new Mesh();
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is SkinnedMeshRenderer s && s.sharedMesh != null)
            {
                s.BakeMesh(malha, true);
                var m = s.transform.localToWorldMatrix; // testado no Unity: BakeMesh(true) + matriz completa = limites reais
                foreach (var v in malha.vertices)
                {
                    var p = m.MultiplyPoint3x4(v);
                    if (float.IsNaN(p.x + p.y + p.z) || float.IsInfinity(p.x + p.y + p.z)) continue;
                    if (!ok) { b = new Bounds(p, Vector3.zero); ok = true; }
                    else b.Encapsulate(p);
                }
            }
            else if (r is MeshRenderer && Finito(r.bounds))
            {
                if (!ok) { b = r.bounds; ok = true; }
                else b.Encapsulate(r.bounds);
            }
        }
        if (Application.isPlaying) Object.Destroy(malha);
        else Object.DestroyImmediate(malha);
        return b;
    }

    /// <summary>
    /// Tamanho do anel do mapa (Ripple) proporcional ao Digimon: 1 = o anel do Palmon, para um Digimon de tamanho 1
    /// da régua. Nos prefabs a escala do anel ficou aleatória (0,01 a 64) e ele usa só a própria escala.
    /// </summary>
    public static void AjustarRipple(GameObject go, DigimonBase ficha)
    {
        if (go == null) return;
        var t = Mathf.Clamp(TamanhoRegua(ficha), 0.4f, 3f);
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>(true))
            if (ps.name.StartsWith("Ripple")) ps.transform.localScale = Vector3.one * t;
    }

    /// <summary>Limites reais do modelo na pose atual (malha deformada pelos ossos). Funciona também no Editor.</summary>
    public static Bounds LimitesDaPose(GameObject go, out bool ok) => LimitesAnimados(go, out ok);

    /// <summary>
    /// Põe o modelo com os pés no chão e centralizado em <paramref name="ponto"/>, sem mudar a escala.
    /// </summary>
    public static void Assentar(Transform modelo, Vector3 ponto)
    {
        if (modelo == null) return;
        var b = LimitesAnimados(modelo.gameObject, out var ok);
        if (!ok || !Finito(b) || b.size.y <= 0.00001f) return;
        modelo.position += new Vector3(ponto.x - b.center.x, ponto.y - b.min.y, ponto.z - b.center.z);
    }

    private static Bounds Limites(GameObject go, out bool ok)
    {
        ok = false;
        var b = new Bounds();
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue; // ignora partículas e linhas
            if (!Finito(r.bounds)) continue; // malha com valores inválidos: não entra na medida
            if (!ok) { b = r.bounds; ok = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    /// <summary>Limites válidos (alguns modelos têm malhas ou ossos com valores NaN/infinitos).</summary>
    public static bool Finito(Bounds b) =>
        !float.IsNaN(b.center.x + b.center.y + b.center.z + b.size.x + b.size.y + b.size.z) &&
        !float.IsInfinity(b.center.x + b.center.y + b.center.z + b.size.x + b.size.y + b.size.z);
}
