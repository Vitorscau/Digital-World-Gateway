using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Golpes que saem das mãos/armas do modelo:
/// - forma=balas (Rajada): metralhadora. Balas com rastro saem alternando do cano de cada braço (pontas dos dedos /
///   mão, na direção cotovelo → mão), com clarão no cano, cápsulas caindo e faíscas onde batem (Gargo Pellets).
///   Quantidade = balas (padrão 14; o dano se divide). Cor = bala; Cor2 = rastro.
/// - forma=uppercut (Golpe): as mãos pegam fogo enquanto ele avança e o soco sobe com uma labareda (Bunny Pummel).
///   Cor = fogo (padrão verde).
/// </summary>
public partial class CriaturaArena
{
    private List<(Transform[] ponta, Transform cotovelo)> _maos;

    /// <summary>As mãos do modelo: os dedos (ou a mão/pulso) de cada lado e o cotovelo, para saber para onde o braço aponta.</summary>
    private List<(Transform[] ponta, Transform cotovelo)> Maos()
    {
        if (_maos != null) return _maos;
        _maos = new List<(Transform[], Transform)>();
        var ossos = GetComponentsInChildren<Transform>(true);
        foreach (var lado in new[] { "l", "r" })
        {
            bool DoLado(Transform o)
            {
                var n = o.name.ToLowerInvariant();
                return n.EndsWith(lado) || n.Contains("_" + lado + "_");
            }
            bool Tem(Transform o, string parte) => o.name.ToLowerInvariant().Contains(parte);
            var dedos = ossos.Where(o => Tem(o, "finger") && DoLado(o)).ToArray();
            if (dedos.Length == 0) dedos = ossos.Where(o => (Tem(o, "hand") || Tem(o, "wrist")) && DoLado(o)).ToArray();
            var cotovelo = ossos.FirstOrDefault(o => Tem(o, "elbow") && DoLado(o)) ?? (dedos.Length > 0 ? dedos[0].parent : null);
            if (dedos.Length > 0) _maos.Add((dedos, cotovelo));
        }
        return _maos;
    }

    private static Vector3 Media(Transform[] ts)
    {
        var s = Vector3.zero;
        foreach (var t in ts) s += t.position;
        return s / Mathf.Max(1, ts.Length);
    }

    /// <summary>Cano da arma do braço <paramref name="i"/> (alterna entre os braços) e para onde ele aponta.</summary>
    private Vector3 Cano(int i, out Vector3 dir)
    {
        var maos = Maos();
        if (maos.Count == 0)
        {
            dir = transform.forward;
            return Boca() + transform.right * ((i % 2 == 0 ? -1f : 1f) * _altura * 0.2f);
        }
        var (ponta, cotovelo) = maos[i % maos.Count];
        var boca = Media(ponta);
        dir = cotovelo != null ? boca - cotovelo.position : transform.forward;
        dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : transform.forward;
        return boca + dir * (_altura * 0.04f);
    }

    /// <summary>Os braços estão apontando para a frente (cotovelo → mão quase na direção em que ele olha)?</summary>
    private bool BracosParaFrente()
    {
        var maos = Maos();
        if (maos.Count == 0) return true;
        foreach (var (ponta, cotovelo) in maos)
        {
            if (cotovelo == null) continue;
            var dir = (Media(ponta) - cotovelo.position).normalized;
            if (Vector3.Dot(dir, transform.forward) < 0.85f) return false;
        }
        return true;
    }

    // ------------------------------------------------------------ Metralhadora (Gargo Pellets)

    private IEnumerator EstiloBalas(Tecnica t, Color cor)
    {
        // Só atira com os braços apontados para a frente (no attack02 do Gargomon é só o meio da animação, 33%–59%).
        // A animação do ataque começa só aqui (o Agir não toca ela antes, senão ela corria durante a cena do especial
        // e a janela dos braços passava antes das balas). Uma vez só.
        AnimarTecnica(t);
        yield return null;
        // Espera os braços chegarem na frente (olhando a direção deles a cada quadro). Se não chegarem, não atira.
        var limite = Time.time + 1.5f;
        while (Time.time < limite && Pronto() && !BracosParaFrente()) yield return null;
        if (!Pronto()) yield break;
        if (!BracosParaFrente()) { Errou(inimigo); yield break; }
        var alvo = inimigo;
        var n = FxQtd(t, 14);
        var corBala = t.Cor ?? new Color(1f, 0.86f, 0.4f);
        var corRastro = t.Cor2 ?? new Color(1f, 0.6f, 0.2f);
        // Todas as balas cabem na janela dos braços para a frente (~25% da animação).
        var janela = 0.5f;
        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
        {
            var st = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (st.fullPathHash != _estadoBase && st.length > 0.05f) janela = st.length * 0.2f; // um pouco menos que a janela (folga)
        }
        var intervalo = Mathf.Clamp(janela / Mathf.Max(1, n), 0.015f, 0.12f) / Mathf.Max(0.1f, FxVel(t));
        for (var i = 0; i < n && Pronto(); i++)
        {
            var boca = Cano(i, out var dir);
            // Clarão no cano (rápido) e a cápsula pulando para fora e caindo.
            var flash = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), corBala, boca, _altura * 0.24f * FxTam(t), aditivo: true);
            Destroy(flash, 0.05f);
            var estrela = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("star_04"), Color.Lerp(corBala, Color.white, 0.5f), boca, _altura * 0.2f * FxTam(t), aditivo: true);
            Destroy(estrela, 0.04f);
            EfeitosBatalha.Emitir("Capsula", boca, Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up).normalized + Vector3.up * 0.6f), new EfeitosBatalha.Particulas
            {
                Cor = new Color(0.95f, 0.75f, 0.3f), Tamanho = _altura * 0.025f, Vida = 0.5f, Velocidade = _altura * 0.9f, Rajada = 1,
                Forma = ParticleSystemShapeType.Cone, Angulo = 20f, Raio = 0.001f, Duracao = 0.05f, Gravidade = 1.5f, Quadrado = true
            });
            StartCoroutine(VoarBala(t, alvo, boca, corBala, corRastro, 1f / n, i == n - 1));
            // Os braços já baixaram (a janela acabou antes): as balas que faltam saem na hora, sem esperar.
            if (BracosParaFrente()) yield return new WaitForSeconds(intervalo);
        }
        yield return new WaitForSeconds(0.2f);
    }

    /// <summary>Uma bala: risca reto e rápido até perto do centro do alvo (com um pouco de espalhamento) e solta faíscas.</summary>
    private IEnumerator VoarBala(Tecnica t, CriaturaArena alvo, Vector3 inicio, Color cor, Color corRastro, float fracao, bool ultima)
    {
        var bala = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), cor, inicio, _altura * 0.07f * FxTam(t), aditivo: true);
        _disparos.Add(bala);
        var rastro = bala.AddComponent<TrailRenderer>();
        rastro.time = 0.06f * Mathf.Clamp(t.RastroComprimento, 0.05f, 5f);
        rastro.startWidth = _altura * 0.035f * FxTam(t) * Mathf.Min(t.Rastro, 5f) * EfeitosBatalha.Escala;
        rastro.endWidth = 0f;
        rastro.minVertexDistance = 0.005f;
        rastro.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaRastro(), true);
        rastro.colorGradient = new Gradient
        {
            colorKeys = new[] { new GradientColorKey(Color.Lerp(corRastro, Color.white, 0.5f), 0f), new GradientColorKey(corRastro, 1f) },
            alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
        };
        rastro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var mira = alvo != null ? alvo.Centro() + Random.insideUnitSphere * (alvo._altura * 0.18f) : inicio + transform.forward * Perto * 5f;
        var tempo = Mathf.Max(0.04f, Vector3.Distance(inicio, mira) / (Perto * 26f * FxVel(t)));
        for (float k = 0f; k < tempo && bala != null; k += Time.deltaTime)
        {
            bala.transform.position = Vector3.Lerp(inicio, mira, k / tempo);
            yield return null;
        }
        if (bala != null)
        {
            bala.transform.position = mira;
            _disparos.Remove(bala);
            foreach (var r in bala.GetComponentsInChildren<Renderer>()) if (!(r is TrailRenderer)) r.enabled = false;
            Destroy(bala, rastro.time + 0.02f);
        }
        EfeitosBatalha.Emitir("FaiscaBala", mira, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = _altura * 0.03f, Vida = 0.2f, Velocidade = _altura * 1.3f, Rajada = 5,
            Forma = ParticleSystemShapeType.Sphere, Raio = 0.01f, Duracao = 0.05f, Gravidade = 1f, Esticar = 0.05f
        });
        if (alvo != null && alvo.Vivo && Vivo && alvo._estado != Estado.Esquivando) Acertar(alvo, t, fracao);
        else if (ultima) Errou(alvo);
    }

    // ------------------------------------------------------------ Uppercut de fogo (Bunny Pummel)

    /// <summary>Quanto dura o pulo para trás depois de um golpe de perto (o uppercut volta mais devagar).</summary>
    private float _duracaoRecuo = 0.25f;

    private IEnumerator EstiloUppercut(Tecnica t, Color cor)
    {
        var corFogo = t.Cor ?? new Color(0.35f, 1f, 0.3f);
        var chamas = new List<ParticleSystem>();
        var maos = Maos();
        // O braço do soco é o direito (o último da lista: l, r); o esquerdo só com um fogo pequeno.
        var direita = maos.Count > 0 ? maos[maos.Count - 1] : default;
        ParticleSystem Fogo(string nome, Transform osso, float tam, float taxa, float raio) =>
            EfeitosBatalha.Emitir(nome, osso.position, Quaternion.identity, new EfeitosBatalha.Particulas
            {
                Cor = corFogo, Tamanho = _altura * tam * FxTam(t), Vida = 0.4f, Velocidade = _altura * 0.5f, Taxa = taxa,
                Forma = ParticleSystemShapeType.Sphere, Raio = _altura * raio, Duracao = 4f, Gravidade = -0.7f,
                Textura = EfeitosBatalha.Tex("flame_02"), Giro = 160f, EmPe = true
            }, osso);
        TrailRenderer rastro = null;
        if (direita.ponta != null)
        {
            var punho = direita.ponta[direita.ponta.Length / 2];
            chamas.Add(Fogo("FogoPunho", punho, 0.28f, 140f, 0.08f));                      // punho em chamas (grande)
            chamas.Add(Fogo("FogoBrilhoPunho", punho, 0.14f, 90f, 0.03f));                  // miolo mais denso
            if (direita.cotovelo != null) chamas.Add(Fogo("FogoAntebraco", direita.cotovelo, 0.2f, 80f, 0.07f)); // o antebraço todo
            // Rastro de fogo do punho (aparece no soco subindo).
            var ponto = new GameObject("RastroPunho");
            ponto.transform.SetParent(punho, false);
            rastro = ponto.AddComponent<TrailRenderer>();
            rastro.time = 0.25f;
            rastro.startWidth = _altura * 0.22f * FxTam(t) * EfeitosBatalha.Escala;
            rastro.endWidth = 0f;
            rastro.minVertexDistance = 0.01f;
            rastro.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaRastro(), true);
            rastro.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.Lerp(corFogo, Color.white, 0.5f), 0f), new GradientColorKey(corFogo, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
            };
            rastro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (maos.Count > 1)
        {
            var esquerda = maos[0].ponta;
            chamas.Add(Fogo("FogoMaoEsq", esquerda[esquerda.Length / 2], 0.12f, 40f, 0.04f));
        }
        void Apagar()
        {
            foreach (var c in chamas) if (c != null) c.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (rastro != null) { rastro.emitting = false; Destroy(rastro.gameObject, rastro.time + 0.05f); }
        }

        // Chega perto e espera o soco subir (no special01 do Gargomon, ~56% da animação).
        yield return Investida(0.3f * FxMultCarga(t), 0.8f);
        if (!Pronto()) { Apagar(); yield break; }
        yield return EsperarAnimacao(0.56f, 0.5f);
        if (!Pronto()) { Apagar(); yield break; }
        if (DistanciaAte(inimigo) <= Perto * 1.5f * FxArea(t))
        {
            // O soco sobe: labareda verde subindo do alvo, estouro do punho e clarão.
            EfeitosBatalha.Impacto(inimigo.Centro(), _altura * 0.7f * FxTam(t), corFogo, true);
            EfeitosBatalha.Emitir("FogoUppercut", inimigo.transform.position, Quaternion.Euler(-90f, 0f, 0f), new EfeitosBatalha.Particulas
            {
                Cor = corFogo, Tamanho = _altura * 0.38f * FxTam(t), Vida = 0.55f, Velocidade = _altura * 3.2f, Rajada = 32,
                Forma = ParticleSystemShapeType.Cone, Angulo = 12f, Raio = _altura * 0.2f, Duracao = 0.1f, Gravidade = -0.5f,
                Textura = EfeitosBatalha.Tex("flame_02"), Giro = 200f, EmPe = true
            });
            if (direita.ponta != null)
                EfeitosBatalha.Emitir("EstouroPunho", Media(direita.ponta), Quaternion.identity, new EfeitosBatalha.Particulas
                {
                    Cor = corFogo, Tamanho = _altura * 0.25f * FxTam(t), Vida = 0.35f, Velocidade = _altura * 1.6f, Rajada = 18,
                    Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.05f, Duracao = 0.05f, Gravidade = -0.3f,
                    Textura = EfeitosBatalha.Tex("flame_02"), Giro = 200f, EmPe = true
                });
            Acertar(inimigo, t, 1f);
        }
        else Errou(inimigo);

        // A animação termina com o braço lá em cima (não volta sozinha): segura a pose um instante e volta para o
        // parado devagar, e o pulo para trás fica mais lento.
        yield return EsperarAnimacao(0.8f, 0.4f);
        Apagar();
        if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null && _estadoBase != 0)
            animator.CrossFadeInFixedTime(_estadoBase, 0.45f);
        yield return new WaitForSeconds(0.3f);
        _duracaoRecuo = 0.5f; // volta para o normal depois do recuo (CriaturaArena.UsarTecnica)
    }
}
