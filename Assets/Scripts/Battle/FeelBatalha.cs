using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sensação de impacto na luta ("game feel"):
/// - congela o quadro por um instante quando o golpe acerta (hit stop), mais longo nos golpes fortes;
/// - a câmera treme (CameraArena.Tremer);
/// - o Digimon atingido pisca claro e "amassa" (achata e estica de volta);
/// - no nocaute: congela, câmera lenta por um segundo, tremida forte e vibração do celular;
/// - antes de um golpe especial, o atacante pulsa na cor da técnica (aviso);
/// - com o parceiro com pouca vida, a borda da tela pulsa em vermelho como um coração.
/// Tudo roda em tempo real (sem escala), então funciona mesmo com o jogo congelado.
/// </summary>
public class FeelBatalha : MonoBehaviour
{
    private static FeelBatalha _inst;

    private float _congelarAte, _lentoAte, _lentoEscala = 1f;
    private bool _mexeuNoTempo;

    private readonly Dictionary<Transform, Vector3> _escalaBase = new Dictionary<Transform, Vector3>();
    private readonly Dictionary<Transform, Coroutine> _amassando = new Dictionary<Transform, Coroutine>();
    private readonly Dictionary<Transform, Coroutine> _piscando = new Dictionary<Transform, Coroutine>();
    private static MaterialPropertyBlock _bloco;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    private static FeelBatalha Inst
    {
        get
        {
            if (_inst == null) _inst = new GameObject("FeelBatalha").AddComponent<FeelBatalha>();
            return _inst;
        }
    }

    // ------------------------------------------------------------ Chamadas da luta

    /// <summary>Um golpe acertou. forca: 0 (fraco) a 1 (muito forte).</summary>
    public static void Golpe(CriaturaArena alvo, float forca, bool critico, bool defendeu, Color cor)
    {
        if (alvo == null) return;
        forca = Mathf.Clamp01(forca);
        var f = Inst;
        if (defendeu)
        {
            f.Congelar(0.035f);
            CameraArena.Tremer(0.12f);
            f.Piscar(alvo, new Color(0.7f, 0.9f, 1f), 1.6f, 0.2f, Batida);
            f.Amassar(alvo, 0.35f);
            return;
        }
        f.Congelar(Mathf.Lerp(0.045f, 0.11f, forca) + (critico ? 0.05f : 0f));
        CameraArena.Tremer(Mathf.Lerp(0.18f, 0.55f, forca) + (critico ? 0.25f : 0f));
        f.Piscar(alvo, Color.Lerp(Color.white, cor, 0.25f), critico ? 3f : 2.4f, 0.2f, Batida);
        f.Amassar(alvo, Mathf.Lerp(0.6f, 1.2f, forca) + (critico ? 0.3f : 0f));
    }

    /// <summary>O Digimon foi nocauteado: o último golpe pesa mais.</summary>
    public static void Nocaute(CriaturaArena alvo)
    {
        var f = Inst;
        f.Congelar(0.16f);
        f._lentoAte = Mathf.Max(f._lentoAte, Time.unscaledTime + 0.16f + 1.1f);
        f._lentoEscala = 0.3f;
        f._mexeuNoTempo = true;
        CameraArena.Tremer(0.9f);
        if (alvo != null)
        {
            f.Piscar(alvo, Color.white, 3.2f, 0.2f, Batida);
            f.Amassar(alvo, 1.4f);
        }
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

    /// <summary>Aviso antes de um golpe especial: o atacante pulsa na cor da técnica (mais vezes se for forte).</summary>
    public static void Aviso(CriaturaArena atacante, Color cor, bool forte)
    {
        if (atacante == null) return;
        var pulsos = forte ? 3 : 2;
        var duracao = forte ? 0.55f : 0.4f;
        Inst.Piscar(atacante, Color.Lerp(cor, Color.white, 0.35f), 2.6f, duracao,
            k => Mathf.Pow(Mathf.Abs(Mathf.Sin(k / duracao * Mathf.PI * pulsos)), 1.5f));
    }

    /// <summary>Vida do parceiro (0 a 1). Abaixo de 30%, a borda da tela pulsa em vermelho; 1 ou 0 apaga.</summary>
    public static void VidaParceiro(float fracao)
    {
        if (_inst == null && (fracao <= 0f || fracao >= VidaBaixa)) return;
        Inst._vidaParceiro = fracao;
    }

    /// <summary>Batida forte no chão (o Digimon arremessado caindo).</summary>
    public static void Queda(float quanto) => CameraArena.Tremer(quanto);

    // ------------------------------------------------------------ Cena do especial

    /// <summary>Tempo mínimo (real) entre duas cenas de especial, para a luta não ficar parando toda hora.</summary>
    private const float IntervaloEntreCenas = 4f;
    private static float _ultimaCena = -100f;
    private bool _cinema;
    private RawImage _sombraCinema;
    private float _alfaSombra;

    /// <summary>Pode começar uma cena de especial agora (nenhuma rolando e já passou o intervalo).</summary>
    public static bool PodeCena => (_inst == null || !_inst._cinema) &&
        // (o relógio volta a zero ao recomeçar o jogo no editor: uma cena "no futuro" não bloqueia)
        (Time.unscaledTime - _ultimaCena > IntervaloEntreCenas || Time.unscaledTime < _ultimaCena);

    /// <summary>
    /// Começa a cena do especial: o tempo para (inimigo, arena e partículas congelam), só o atacante continua se
    /// mexendo com energia juntando em volta, e as bordas da tela escurecem. Retorna quanto tempo (real) dura; quem
    /// chamou espera isso e solta o golpe. A câmera não muda (funciona igual no AR).
    /// </summary>
    public static float Especial(CriaturaArena atacante, CriaturaArena alvo, Color cor, bool forte)
    {
        if (atacante == null) return 0f;
        var duracao = forte ? 1.3f : 1f;
        _ultimaCena = Time.unscaledTime;
        Inst.StartCoroutine(Inst.CenaEspecial(atacante, alvo, cor, duracao));
        return duracao;
    }

    private IEnumerator CenaEspecial(CriaturaArena atacante, CriaturaArena alvo, Color cor, float duracao)
    {
        _cinema = true;
        _mexeuNoTempo = true;
        Time.timeScale = 0f;
        // Só o atacante continua se mexendo.
        var animador = atacante.animator;
        var modoAntes = animador != null ? animador.updateMode : AnimatorUpdateMode.Normal;
        if (animador != null) animador.updateMode = AnimatorUpdateMode.UnscaledTime;

        // Energia em volta: pulsos de brilho, partículas subindo e anéis abrindo (tudo em tempo real).
        var claro = EfeitosBatalha.Claro(cor, 0.35f);
        var pulsos = Mathf.RoundToInt(duracao * 3f);
        Piscar(atacante, claro, 2.4f, duracao, k => 0.35f + 0.65f * Mathf.Pow(Mathf.Abs(Mathf.Sin(k / duracao * Mathf.PI * pulsos)), 1.5f));
        var h = atacante.Centro().y - atacante.transform.position.y; // metade da altura
        var particulas = EfeitosBatalha.Emitir("EnergiaEspecial", atacante.transform.position, Quaternion.Euler(-90f, 0f, 0f), new EfeitosBatalha.Particulas
        {
            Cor = claro, Tamanho = h * 0.16f, Vida = 0.8f, Velocidade = h * 2.6f, Taxa = 70f, Rajada = 20,
            Forma = ParticleSystemShapeType.Circle, Raio = h * 0.9f, Duracao = duracao, Gravidade = -0.3f,
            Textura = EfeitosBatalha.Tex("spark_04"), Giro = 220f
        });
        if (particulas != null)
        {
            var main = particulas.main;
            main.useUnscaledTime = true;
        }
        StartCoroutine(Aneis(atacante, cor, h, duracao));

        // O atacante fica parado no lugar (só a animação e a energia em volta se mexem).
        for (float t = 0; t < duracao; t += Time.unscaledDeltaTime)
        {
            if (atacante == null) break;
            Time.timeScale = 0f;
            yield return null;
        }

        if (animador != null) animador.updateMode = modoAntes;
        _cinema = false;
        Time.timeScale = 1f;
    }

    /// <summary>Anéis de energia abrindo em volta do atacante durante o tempo parado.</summary>
    private IEnumerator Aneis(CriaturaArena atacante, Color cor, float h, float duracao)
    {
        var intervalo = 0.32f;
        for (float t = 0; t < duracao - 0.2f && atacante != null; t += intervalo)
        {
            StartCoroutine(Anel(atacante.Centro(), cor, h));
            yield return new WaitForSecondsRealtime(intervalo);
        }
    }

    private IEnumerator Anel(Vector3 centro, Color cor, float h)
    {
        var anel = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("magic_05"), cor, centro, h * 0.6f, aditivo: true);
        if (anel == null) yield break;
        var r = anel.GetComponent<Renderer>();
        const float vida = 0.45f;
        for (float k = 0; k < vida && anel != null; k += Time.unscaledDeltaTime)
        {
            var p = k / vida;
            anel.transform.localScale = Vector3.one * Mathf.Lerp(h * 0.6f, h * 3.2f, p);
            if (r != null && r.material.HasProperty("_BaseColor"))
                r.material.SetColor("_BaseColor", new Color(cor.r, cor.g, cor.b, 1f - p));
            yield return null;
        }
        if (anel != null) Destroy(anel);
    }

    /// <summary>Bordas da tela escurecem enquanto o tempo está parado.</summary>
    private void AtualizarSombraCinema()
    {
        if (!_cinema && _sombraCinema == null) return;
        if (_sombraCinema == null)
        {
            var canvas = new GameObject("SombraEspecial", typeof(RectTransform)).AddComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 139;
            _sombraCinema = new GameObject("Sombra", typeof(RectTransform)).AddComponent<RawImage>();
            _sombraCinema.transform.SetParent(canvas.transform, false);
            var rt = _sombraCinema.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            _sombraCinema.raycastTarget = false;
            _sombraCinema.texture = TexturaBorda();
        }
        _alfaSombra = Mathf.MoveTowards(_alfaSombra, _cinema ? 0.75f : 0f, Time.unscaledDeltaTime * 4f);
        _sombraCinema.color = new Color(0.02f, 0.03f, 0.08f, _alfaSombra);
        _sombraCinema.enabled = _alfaSombra > 0.001f;
    }

    // ------------------------------------------------------------ Tempo

    private void Congelar(float duracao)
    {
        _congelarAte = Mathf.Max(_congelarAte, Time.unscaledTime + duracao);
        _mexeuNoTempo = true;
    }

    private void Update()
    {
        AtualizarBorda();
        AtualizarSombraCinema();
        if (_cinema) { Time.timeScale = 0f; return; } // cena do especial: tempo parado
        if (!_mexeuNoTempo) return;
        var agora = Time.unscaledTime;
        if (agora < _congelarAte) Time.timeScale = 0.02f;
        else if (agora < _lentoAte)
            Time.timeScale = Mathf.Lerp(1f, _lentoEscala, Mathf.Clamp01((_lentoAte - agora) / 0.3f)); // volta suave no fim
        else
        {
            Time.timeScale = 1f;
            _mexeuNoTempo = false;
        }
    }

    private void OnDestroy()
    {
        // Saiu da cena no meio de um congelamento: o jogo não pode ficar parado.
        if (_mexeuNoTempo) Time.timeScale = 1f;
        if (_inst == this) _inst = null;
    }

    // ------------------------------------------------------------ Amassar (squash & stretch)

    private void Amassar(CriaturaArena alvo, float quanto)
    {
        var t = alvo.transform;
        if (_amassando.TryGetValue(t, out var c) && c != null)
        {
            StopCoroutine(c);
            if (_escalaBase.TryGetValue(t, out var b)) t.localScale = b; // começa do tamanho normal
        }
        _escalaBase[t] = t.localScale;
        _amassando[t] = StartCoroutine(AmassarRotina(alvo, t, quanto));
    }

    private IEnumerator AmassarRotina(CriaturaArena alvo, Transform t, float quanto)
    {
        var baseEscala = _escalaBase[t];
        const float duracao = 0.4f;
        for (float k = 0; k < duracao; k += Time.unscaledDeltaTime)
        {
            if (t == null || alvo == null) yield break;
            // Mola: achata, estica um pouco e assenta.
            var s = Mathf.Exp(-k * 9f) * Mathf.Cos(k * 32f) * quanto;
            t.localScale = Vector3.Scale(baseEscala, new Vector3(1f + s * 0.14f, 1f - s * 0.18f, 1f + s * 0.14f));
            yield return null;
        }
        if (t != null) t.localScale = baseEscala;
        _amassando.Remove(t);
        _escalaBase.Remove(t);
    }

    // ------------------------------------------------------------ Piscar

    /// <summary>Pisca de golpe: cheio por 0,06 s e apaga em 0,14 s.</summary>
    private static float Batida(float k) => k < 0.06f ? 1f : 1f - (k - 0.06f) / 0.14f;

    private void Piscar(CriaturaArena alvo, Color cor, float brilho, float duracao, Func<float, float> curva)
    {
        var t = alvo.transform;
        if (_piscando.TryGetValue(t, out var c) && c != null) StopCoroutine(c);
        _piscando[t] = StartCoroutine(PiscarRotina(alvo, t, cor, brilho, duracao, curva));
    }

    private IEnumerator PiscarRotina(CriaturaArena alvo, Transform t, Color cor, float brilho, float duracao, Func<float, float> curva)
    {
        // Só a malha do Digimon (não os efeitos presos nele, como escudo e aura).
        var raiz = alvo.animator != null ? alvo.animator.transform : t;
        var lista = new List<Renderer>();
        foreach (var r in raiz.GetComponentsInChildren<Renderer>())
            if (r is SkinnedMeshRenderer || r is MeshRenderer) lista.Add(r);
        _bloco ??= new MaterialPropertyBlock();

        for (float k = 0; k < duracao; k += Time.unscaledDeltaTime)
        {
            if (alvo == null) yield break;
            Pintar(lista, Color.Lerp(Color.white, cor * brilho, Mathf.Clamp01(curva(k))));
            yield return null;
        }
        Limpar(lista);
        _piscando.Remove(t);
    }

    private static void Pintar(List<Renderer> lista, Color mult)
    {
        foreach (var r in lista)
        {
            if (r == null) continue;
            var mats = r.sharedMaterials;
            for (var i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || !m.HasProperty(BaseColor)) continue;
                var original = m.GetColor(BaseColor);
                _bloco.Clear();
                _bloco.SetColor(BaseColor, new Color(original.r * mult.r, original.g * mult.g, original.b * mult.b, original.a));
                r.SetPropertyBlock(_bloco, i);
            }
        }
    }

    private static void Limpar(List<Renderer> lista)
    {
        _bloco.Clear();
        foreach (var r in lista)
        {
            if (r == null) continue;
            for (var i = 0; i < r.sharedMaterials.Length; i++) r.SetPropertyBlock(_bloco, i);
        }
    }

    // ------------------------------------------------------------ Borda vermelha (vida baixa)

    private const float VidaBaixa = 0.3f;
    private float _vidaParceiro = 1f;
    private RawImage _borda;
    private float _alfaBorda, _faseCoracao;

    private void AtualizarBorda()
    {
        var ativa = _vidaParceiro > 0f && _vidaParceiro < VidaBaixa;
        if (!ativa && _borda == null) return;
        if (_borda == null) CriarBorda();
        // Quanto menos vida, mais forte e mais rápido o "coração".
        var perigo = ativa ? 1f - _vidaParceiro / VidaBaixa : 0f;
        _faseCoracao += Time.unscaledDeltaTime * Mathf.Lerp(1.1f, 2f, perigo);
        var c = _faseCoracao % 1f;
        // Batida dupla (tum-tum) e pausa.
        var segunda = c >= 0.22f ? 0.7f * Mathf.Exp(-(c - 0.22f) * 14f) : 0f;
        var batida = Mathf.Max(Mathf.Exp(-c * 14f), segunda);
        var alvo = ativa ? Mathf.Lerp(0.35f, 0.7f, perigo) * (0.55f + 0.45f * batida) : 0f;
        _alfaBorda = Mathf.MoveTowards(_alfaBorda, alvo, Time.unscaledDeltaTime * 3f);
        _borda.color = new Color(1f, 0.08f, 0.08f, _alfaBorda);
        _borda.enabled = _alfaBorda > 0.001f;
    }

    private void CriarBorda()
    {
        var canvas = new GameObject("BordaVidaBaixa", typeof(RectTransform)).AddComponent<Canvas>();
        canvas.transform.SetParent(transform, false);
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 140; // abaixo dos números de dano
        _borda = new GameObject("Borda", typeof(RectTransform)).AddComponent<RawImage>();
        _borda.transform.SetParent(canvas.transform, false);
        var rt = _borda.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        _borda.raycastTarget = false;
        _borda.texture = TexturaBorda();
    }

    /// <summary>Transparente no meio e opaca nas bordas (vinheta).</summary>
    private static Texture2D TexturaBorda()
    {
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "BordaVidaBaixa" };
        var px = new Color32[n * n];
        for (var y = 0; y < n; y++)
        for (var x = 0; x < n; x++)
        {
            var u = (x + 0.5f) / n * 2f - 1f;
            var v = (y + 0.5f) / n * 2f - 1f;
            // Distância "quadrada arredondada": segue o formato da tela.
            var dist = Mathf.Pow(Mathf.Pow(Mathf.Abs(u), 4f) + Mathf.Pow(Mathf.Abs(v), 4f), 0.25f);
            var a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.05f, dist));
            px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }
}
