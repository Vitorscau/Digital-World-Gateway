using UnityEngine;

/// <summary>
/// Rosto 3D animado de um Digimon, ao vivo, numa textura (para a foto do parceiro na HUD).
/// O modelo fica escondido bem longe do mapa, com uma câmera só dele enquadrando a cabeça.
/// </summary>
public class RetratoVivo : MonoBehaviour
{
    private const int Camada = 31;
    private static int _contador;

    public RenderTexture Textura { get; private set; }
    public DigimonBase Ficha { get; private set; }

    /// <summary>Animator do modelo (para tocar animações, ex.: o personagem gesticulando enquanto fala).</summary>
    public Animator Animador => _modelo != null ? _modelo.GetComponentInChildren<Animator>() : null;

    private Camera _cam;
    private Transform _suporte;
    private GameObject _modelo;
    private int _quadros;
    private bool _corpoInteiro;
    private bool _busto;
    private int _versaoAjuste;
    private Transform _rosto;
    private float _rostoAcima;

    /// <summary>Cria o retrato. Com <paramref name="corpoInteiro"/>, enquadra o Digimon todo (não só o rosto).
    /// Com <paramref name="busto"/>, enquadra da cabeça até a cintura, grande (personagem falando nos diálogos).</summary>
    public static RetratoVivo Criar(DigimonBase ficha, int tamanho = 256, bool corpoInteiro = false, bool busto = false)
    {
        if (ficha == null || ficha.Prefab == null) return null;
        var go = new GameObject("RetratoVivo_" + ficha.name);
        var r = go.AddComponent<RetratoVivo>();
        r._corpoInteiro = corpoInteiro;
        r._busto = busto;
        r.Montar(ficha, tamanho);
        return r;
    }

    private void Montar(DigimonBase ficha, int tamanho)
    {
        Ficha = ficha;
        // Cada retrato no seu canto, abaixo do mapa. Não muito longe: a precisão dos números cai
        // com a distância e os vértices começam a "pular" (modelo picotado).
        transform.position = new Vector3(40f * ++_contador, -1000f, 0f);

        _suporte = new GameObject("Suporte").transform;
        _suporte.SetParent(transform, false);
        _modelo = MontarModelo(ficha, _suporte, true);

        Textura = new RenderTexture(tamanho, tamanho, 24, RenderTextureFormat.ARGB32) { name = "RetratoVivo", antiAliasing = 2 };
        Textura.Create();
        _cam = NovaCamera(transform);
        _cam.targetTexture = Textura;
        // As outras câmeras não desenham a camada dos retratos.
        foreach (var c in Camera.allCameras)
            if (c != _cam && c.GetComponentInParent<RetratoVivo>() == null) // câmeras de outros retratos ficam como estão
                c.cullingMask &= ~(1 << Camada);
        _versaoAjuste = AjusteRetrato.Versao;
        Enquadrar();
    }

    /// <summary>Coloca o modelo da espécie no suporte, parado, na camada dos retratos e com altura 1.</summary>
    private static GameObject MontarModelo(DigimonBase ficha, Transform suporte, bool animado)
    {
        var modelo = Instantiate(ficha.Prefab, suporte, false);
        modelo.transform.localPosition = Vector3.zero;
        foreach (var mb in modelo.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
        foreach (var c in modelo.GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var rb in modelo.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
        foreach (var ps in modelo.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
        var anim = modelo.GetComponentInChildren<Animator>();
        if (anim != null)
        {
            anim.enabled = true;
            if (anim.runtimeAnimatorController == null && ficha.Animator != null)
                anim.runtimeAnimatorController = ficha.Animator.runtimeAnimatorController;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (!animado) anim.Update(0f); // pose parada (prévia)
        }
        foreach (var t in modelo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Camada;

        // Tamanho padrão (1 unidade de altura): alguns modelos têm só 1 cm e ficariam imprecisos.
        var b = RetratoDigimon.LimitesReais(modelo, out var ok);
        if (ok && b.size.y > 1e-6f) suporte.localScale = Vector3.one / b.size.y;
        return modelo;
    }

    private static Camera NovaCamera(Transform pai)
    {
        var cam = new GameObject("Camera").AddComponent<Camera>();
        cam.transform.SetParent(pai, false);
        cam.cullingMask = 1 << Camada;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0, 0, 0, 0);
        cam.fieldOfView = 24f;
        cam.allowHDR = false;
        cam.allowMSAA = true;
        return cam;
    }

    private void LateUpdate()
    {
        // A pose da animação muda o tamanho nos primeiros quadros: enquadra de novo.
        // Também reenquadra quando o ajuste da espécie muda (ferramenta Ajuste de Retrato, com o jogo rodando).
        if (_quadros < 6 || _versaoAjuste != AjusteRetrato.Versao)
        {
            _quadros++;
            _versaoAjuste = AjusteRetrato.Versao;
            Enquadrar();
        }
    }

    private void Enquadrar()
    {
        if (_cam == null || _modelo == null) return;
        var ajuste = _corpoInteiro ? AjusteRetrato.Corpo(Ficha) : AjusteRetrato.Rosto(Ficha);
        _suporte.localRotation = Quaternion.Euler(0, RetratoDigimon.Giro + ajuste.Giro, 0);
        if (_busto) EnquadrarBusto(_cam, _modelo, ajuste, ref _rosto, ref _rostoAcima);
        else Enquadrar(_cam, _modelo, _corpoInteiro, ajuste, ref _rosto, ref _rostoAcima);
    }

    /// <summary>Busto: da cabeça até mais ou menos a cintura, com o topo da cabeça perto da borda de cima.</summary>
    private static void EnquadrarBusto(Camera cam, GameObject modelo, AjusteRetrato.Valores ajuste, ref Transform rosto, ref float rostoAcima)
    {
        var b = RetratoDigimon.LimitesReais(modelo, out var ok);
        if (!ok) return;
        var h = b.size.y;
        if (rosto == null) rosto = RetratoDigimon.Rosto(modelo, out rostoAcima);
        // Centraliza no osso da cabeça (senão armas e braços abertos, ex.: o cajado do Jijimon, tiram o corpo do
        // centro). A largura considerada é a do corpo em volta da cabeça, sem deixar o cajado encolher o busto.
        var cx = rosto != null ? rosto.position.x : b.center.x;
        var largura = rosto != null ? Mathf.Min(b.size.x, 2f * Mathf.Min(b.max.x - cx, cx - b.min.x) + h * 0.3f) : b.size.x;
        var quadro = Mathf.Max(h * 0.66f, largura * 0.75f) / Mathf.Max(0.05f, ajuste.Zoom);
        // Altura visível = 1,24 x quadro: o topo da cabeça fica um pouco abaixo da borda de cima.
        var alvo = new Vector3(cx, b.max.y - quadro * 0.5f, b.center.z);
        alvo -= new Vector3(ajuste.X, ajuste.Y, 0f) * quadro * 1.24f;
        // Janela maior (MargemBusto x), com a borda de baixo no mesmo lugar: o personagem fica do mesmo tamanho na
        // tela, mas sobra espaço em cima e dos lados (chapéu, cajado e braços não são cortados).
        alvo.y += (MargemBusto - 1f) * quadro * 0.62f;
        var dist = MargemBusto * quadro * 0.62f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        cam.nearClipPlane = dist * 0.05f;
        cam.farClipPlane = dist * 6f + b.size.magnitude;
        cam.transform.position = alvo + new Vector3(0, quadro * 0.05f, -(dist + b.extents.z));
        cam.transform.LookAt(alvo);
    }

    /// <summary>Quanto a janela do busto é maior que o busto (a imagem na tela precisa ser maior na mesma proporção).</summary>
    public const float MargemBusto = 1.5f;

    /// <summary>
    /// Câmera na frente da cabeça (ou do corpo inteiro). Mede o modelo na pose de verdade (malha deformada pelos
    /// ossos) e mira no osso da cabeça quando o modelo tem um; sem ele, usa a parte de cima do modelo.
    /// Depois aplica o ajuste da espécie (zoom e deslocamento).
    /// </summary>
    private static void Enquadrar(Camera cam, GameObject modelo, bool corpoInteiro, AjusteRetrato.Valores ajuste,
        ref Transform rosto, ref float rostoAcima)
    {
        var b = RetratoDigimon.LimitesReais(modelo, out var ok);
        if (!ok) return;
        var h = b.size.y;
        var quadro = corpoInteiro ? Mathf.Max(h, b.size.x) * 0.72f : Mathf.Max(h * 0.55f, Mathf.Min(b.size.x, h) * 0.6f);
        Vector3 alvo;
        if (corpoInteiro) alvo = b.center;
        else
        {
            if (rosto == null) rosto = RetratoDigimon.Rosto(modelo, out rostoAcima);
            // Com o rosto marcado, o quadro fica mais justo (Digimon alto: o rosto é uma parte menor da altura).
            if (rosto != null) quadro = h * (h > b.size.x * 1.2f ? 0.3f : 0.45f);
            alvo = rosto != null
                ? new Vector3(rosto.position.x, rosto.position.y + quadro * rostoAcima, rosto.position.z)
                : new Vector3(b.center.x, b.max.y - quadro * 0.55f, b.center.z);
        }
        quadro /= Mathf.Max(0.05f, ajuste.Zoom);
        // O quadro visível tem 1,24 x quadro de altura; a câmera anda para o lado contrário do deslocamento.
        alvo -= new Vector3(ajuste.X, ajuste.Y, 0f) * quadro * 1.24f;
        var dist = quadro * 0.62f / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        cam.nearClipPlane = dist * 0.05f;
        cam.farClipPlane = dist * 6f + b.size.magnitude;
        cam.transform.position = alvo + new Vector3(0, quadro * 0.08f, -(dist + b.extents.z));
        cam.transform.LookAt(alvo);
    }

    /// <summary>
    /// Uma foto do rosto (como a da HUD) com o ajuste atual, para a prévia da ferramenta no Editor.
    /// Não mexe nas outras câmeras da cena. Quem chama destrói a textura.
    /// </summary>
    public static RenderTexture Foto(DigimonBase ficha, int tamanho, bool corpoInteiro = false)
    {
        if (ficha == null || ficha.Prefab == null) return null;
        var raiz = new GameObject("RetratoPrevia") { hideFlags = HideFlags.HideAndDontSave };
        raiz.transform.position = new Vector3(-40f, -1000f, 0f);
        try
        {
            var suporte = new GameObject("Suporte").transform;
            suporte.SetParent(raiz.transform, false);
            var modelo = MontarModelo(ficha, suporte, false);
            var ajuste = corpoInteiro ? AjusteRetrato.Corpo(ficha) : AjusteRetrato.Rosto(ficha);
            suporte.localRotation = Quaternion.Euler(0, RetratoDigimon.Giro + ajuste.Giro, 0);
            var cam = NovaCamera(raiz.transform);
            cam.enabled = false;
            Transform rosto = null;
            var acima = 0f;
            Enquadrar(cam, modelo, corpoInteiro, ajuste, ref rosto, ref acima);
            var rt = new RenderTexture(tamanho, tamanho, 24, RenderTextureFormat.ARGB32) { name = "RetratoPrevia", antiAliasing = 4 };
            rt.Create();
            cam.targetTexture = rt;
            var neblina = RenderSettings.fog;
            RenderSettings.fog = false;
            cam.Render();
            RenderSettings.fog = neblina;
            cam.targetTexture = null;
            return rt;
        }
        finally
        {
            DestroyImmediate(raiz);
        }
    }

    private void OnDestroy()
    {
        if (Textura != null) { Textura.Release(); Destroy(Textura); }
    }
}
