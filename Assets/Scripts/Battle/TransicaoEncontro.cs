using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Transição ao tocar num Digimon do mapa para lutar: toca um bipe, aparece um círculo magenta pulsando no chão
/// embaixo dele, a câmera dá um zoom até ele, a tela escurece e o jogo vai para a cena de combate.
/// </summary>
public class TransicaoEncontro : MonoBehaviour
{
    private static readonly Color Magenta = new Color(1f, 0.15f, 0.75f);
    private const float DuracaoZoom = 1.0f;
    private const float InicioEscurecer = 0.6f;
    private const float DuracaoEscurecer = 0.45f;

    /// <summary>Uma transição está rolando (outro toque não começa outra batalha).</summary>
    public static bool Acontecendo { get; private set; }

    public static void Iniciar(Transform alvo, string cena)
    {
        if (Acontecendo) return;
        Acontecendo = true;
        var t = new GameObject("TransicaoEncontro").AddComponent<TransicaoEncontro>();
        t.StartCoroutine(t.Rodar(alvo, cena));
    }

    private void OnDestroy() => Acontecendo = false;

    private IEnumerator Rodar(Transform alvo, string cena)
    {
        // 1. Bipe.
        var som = Resources.Load<AudioClip>("Sons/encontro");
        if (som != null)
        {
            var fonte = gameObject.AddComponent<AudioSource>();
            fonte.playOnAwake = false;
            fonte.PlayOneShot(som);
        }

        // 2. Círculo magenta no chão embaixo do Digimon.
        // Medido na pose de verdade (os limites comuns da malha animada nem sempre batem com o corpo).
        var temMalha = false;
        var limites = alvo != null ? RetratoDigimon.LimitesReais(alvo.gameObject, out temMalha) : default;
        var centro = temMalha ? limites.center : (alvo != null ? alvo.position : Vector3.zero);
        var raio = temMalha ? Mathf.Clamp(Mathf.Max(limites.extents.x, limites.extents.z) * 2.2f, 3f, 30f) : 4f;
        // No chão: na base do Digimon no mapa (a raiz dele fica no chão), um tiquinho acima para não piscar.
        var baseY = alvo != null ? alvo.position.y : centro.y;
        var chao = new Vector3(centro.x, baseY + raio * 0.03f, centro.z);
        var anel = Placa("CirculoEncontro", Formas.Anel().texture, Magenta, chao);
        var brilho = Placa("BrilhoEncontro", Formas.Brilho().texture, new Color(Magenta.r, Magenta.g, Magenta.b, 0.8f), chao + Vector3.up * 0.01f);

        // 3. Zoom: a câmera do mapa para de seguir o jogador e vai até o Digimon.
        var cam = Camera.main;
        Vector3 posInicial = Vector3.zero, posFinal = Vector3.zero;
        Quaternion rotInicial = Quaternion.identity;
        if (cam != null)
        {
            foreach (var mb in cam.GetComponentsInParent<MonoBehaviour>())
                if (mb.GetType().Name == "OrbitCameraController") mb.enabled = false;
            posInicial = cam.transform.position;
            rotInicial = cam.transform.rotation;
            // Para 35% da distância, um pouco acima do Digimon.
            posFinal = Vector3.Lerp(centro, posInicial, 0.35f) + Vector3.up * raio * 0.3f;
        }

        // 4. Tela preta por cima de tudo.
        var preta = TelaPreta();
        // Passo limitado por quadro: um quadro travado (carregando algo) não pula a animação inteira.
        for (float t = 0; t < DuracaoZoom + 0.1f; t += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f))
        {
            var p = Mathf.Clamp01(t / DuracaoZoom);
            var suave = Mathf.SmoothStep(0f, 1f, p);
            if (cam != null && alvo != null)
            {
                cam.transform.position = Vector3.Lerp(posInicial, posFinal, suave);
                cam.transform.rotation = Quaternion.Slerp(rotInicial, Quaternion.LookRotation(centro - cam.transform.position), suave);
            }
            // Círculo pulsando e girando; o brilho cresce.
            var pulso = 1f + Mathf.Sin(t * 14f) * 0.08f;
            anel.transform.localScale = Vector3.one * raio * 2f * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(t / 0.25f)) * pulso;
            anel.transform.Rotate(0f, 0f, 120f * Mathf.Min(Time.unscaledDeltaTime, 1f / 30f), Space.Self);
            brilho.transform.localScale = Vector3.one * raio * 2.6f * Mathf.Lerp(0.4f, 1f, p);
            preta.color = new Color(0f, 0f, 0f, Mathf.Clamp01((t - InicioEscurecer) / DuracaoEscurecer));
            yield return null;
        }
        preta.color = Color.black;
        DontDestroyOnLoad(gameObject); // a tela fica preta até a cena de combate aparecer
        TelaCarregamento.Ir(cena);
        yield return new WaitForSecondsRealtime(1.5f);
        Destroy(gameObject);
    }

    /// <summary>Placa deitada no chão (sem luz, transparente).</summary>
    private GameObject Placa(string nome, Texture textura, Color cor, Vector3 pos)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = nome;
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(transform, true);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(90f, 0f, 0f));
        var r = go.GetComponent<Renderer>();
        r.material = Formas.MaterialSemLuz(cor, textura, true);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    private Image TelaPreta()
    {
        var go = new GameObject("TelaPreta", typeof(Canvas), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 2000;
        var img = new GameObject("Preto", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(go.transform, false);
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        img.color = new Color(0f, 0f, 0f, 0f);
        img.raycastTarget = true; // bloqueia toques durante a transição
        return img;
    }
}
