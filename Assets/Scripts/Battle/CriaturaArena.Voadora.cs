using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Estilo Investida com forma=voadora: chute voador pegando fogo (Fire Rocket do Flamedramon).
/// 1. O corpo pega fogo (chamas presas nele) e ele agacha;
/// 2. pula alto num arco, subindo um pouco para trás;
/// 3. lá em cima inclina o corpo para a frente (pé na frente) e mergulha em linha reta no inimigo, deixando um rastro
///    de fogo;
/// 4. explode no impacto e volta para o chão num quique para trás.
/// Feito em código (o modelo é Generic: não dá para usar as animações humanoides do Mixamo). A animação do modelo
/// (coluna Animacao, ex.: attack02) toca por baixo. Cor = fogo; Cor2 = rastro.
/// </summary>
public partial class CriaturaArena
{
    private IEnumerator EstiloChuteVoador(Tecnica t, Color cor)
    {
        if (!InimigoVivo) yield break;
        var tam = _altura * FxTam(t);
        var corFogo = t.Cor ?? new Color(1f, 0.5f, 0.12f);
        var corRastro = t.Cor2 ?? new Color(1f, 0.8f, 0.3f);
        var chao = _arenaDefinida ? _chaoY : transform.position.y;
        var chamas = new List<ParticleSystem>();
        TrailRenderer rastro = null;
        GameObject meteoro = null; // brilho, miolo, sol de fogo e rastro do mergulho (como a bola do Pepper Breath)
        var corpo = animator != null && animator.transform != transform && animator.transform.IsChildOf(transform) ? animator.transform : null;
        var giroCorpo = corpo != null ? corpo.localRotation : Quaternion.identity;

        // Fim do meteoro (no acerto): some o brilho e o fogo em volta; o rastro termina de sumir sozinho.
        void ApagarMeteoro()
        {
            if (meteoro == null) return;
            foreach (var c in meteoro.GetComponentsInChildren<ParticleSystem>()) if (c != null) c.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            foreach (Transform filho in meteoro.transform) if (filho.GetComponent<ParticleSystem>() == null) Destroy(filho.gameObject);
            if (rastro != null) rastro.emitting = false;
            meteoro.transform.SetParent(null, true); // o rastro fica onde estava em vez de seguir o quique
            Destroy(meteoro, 0.5f);
            meteoro = null;
        }

        void Apagar()
        {
            ApagarMeteoro();
            foreach (var c in chamas) if (c != null) c.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (corpo != null) corpo.localRotation = giroCorpo;
            if (animator != null) animator.speed = 1f; // solta a animação congelada
            _noAr = false;
        }

        // Animação congelada num quadro (pausa=N): do começo ao quadro N durante o agacho e o pulo, parada nele no
        // mergulho até acertar, e o resto (o chute esticando) no impacto.
        var estadoAnim = !string.IsNullOrEmpty(t.Animacao) ? Animator.StringToHash(t.Animacao) : 0;
        var congela = t.QuadroPausa > 0 && animator != null && animator.isActiveAndEnabled && estadoAnim != 0 && animator.HasState(0, estadoAnim);
        var tempoPausa = 0f;
        var duracaoClipe = 1f;
        if (congela)
        {
            AnimationClip clipe = null;
            foreach (var c in animator.runtimeAnimatorController.animationClips)
                if (c != null && c.name == t.Animacao) { clipe = c; break; }
            if (clipe == null) congela = false;
            else
            {
                duracaoClipe = Mathf.Max(0.01f, clipe.length);
                tempoPausa = Mathf.Min(t.QuadroPausa / Mathf.Max(1f, clipe.frameRate), duracaoClipe);
                // Toca do começo, no ritmo certo para chegar no quadro N bem no alto do pulo.
                var ateOAlto = 0.22f * FxMultCarga(t) + 0.38f;
                animator.Play(estadoAnim, 0, 0f);
                animator.speed = tempoPausa / Mathf.Max(0.05f, ateOAlto);
            }
        }

        void Congelar()
        {
            if (!congela) return;
            animator.Play(estadoAnim, 0, tempoPausa / duracaoClipe);
            animator.speed = 0f;
        }

        void Soltar()
        {
            if (congela && animator != null) animator.speed = 1f;
        }

        void ParaFisica()
        {
            if (rb != null && !rb.isKinematic) rb.linearVelocity = Vector3.zero;
        }

        // ---- 1. Pega fogo (uma chama cartoon saindo dele, que acompanha o corpo) e agacha.
        var chamaCartoon = VfxBatalha.Tocar("fogo_corpo", transform.position, Quaternion.identity, tam, transform, t.Cor);
        if (chamaCartoon != null) chamas.AddRange(chamaCartoon.GetComponentsInChildren<ParticleSystem>());
        var baixo = transform.position;
        for (float k = 0; k < 0.22f * FxMultCarga(t) && Pronto(); k += Time.deltaTime)
        {
            ParaFisica();
            yield return null;
        }
        if (!Pronto()) { Apagar(); yield break; }

        // ---- 2. Pula alto (num arco, um pouco para trás).
        _noAr = true;
        EfeitosBatalha.Poeira(transform.position, _altura * 0.8f);
        var paraTras = transform.position - inimigo.transform.position;
        paraTras.y = 0f;
        paraTras = paraTras.sqrMagnitude > 1e-6f ? paraTras.normalized : -transform.forward;
        var alturaPulo = _altura * 2.6f;
        var topo = baixo + paraTras * _altura * 0.4f + Vector3.up * alturaPulo;
        const float subida = 0.38f;
        for (float k = 0; k < subida; k += Time.deltaTime)
        {
            if (!Vivo) { Apagar(); yield break; }
            var p = k / subida;
            var suave = 1f - (1f - p) * (1f - p); // sobe rápido e freia lá em cima
            var pos = Vector3.Lerp(baixo, topo, suave);
            pos.y = chao + alturaPulo * suave;
            MoverPara(pos);
            ParaFisica();
            OlharPara(inimigo.transform.position);
            yield return null;
        }

        // ---- 3. Inclina (pé na frente) e mergulha no inimigo, com rastro de fogo.
        Congelar(); // a pose do quadro N fica até acertar

        // Vira um meteoro: os mesmos efeitos da bola do Pepper Breath em volta dele (brilho, miolo claro, o sol de
        // fogo do Cartoon FX e faíscas) e o rastro de fogo amarelo → laranja → vermelho.
        meteoro = new GameObject("MeteoroVoadora");
        meteoro.transform.position = Centro();
        meteoro.transform.SetParent(transform, true);
        var raioMeteoro = _altura * 0.55f * FxTam(t);
        var brilho = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), new Color(corFogo.r, corFogo.g, corFogo.b, 0.95f), meteoro.transform.position, raioMeteoro * 3f, aditivo: true);
        brilho.transform.SetParent(meteoro.transform, true);
        var miolo = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_03"), EfeitosBatalha.FundoClaro ? EfeitosBatalha.Claro(corFogo, 1f) : new Color(1f, 1f, 1f, 0.8f), meteoro.transform.position, raioMeteoro * 1.3f, aditivo: true);
        miolo.transform.SetParent(meteoro.transform, true);
        var paraInimigo = inimigo.Centro() - meteoro.transform.position;
        var sol = VfxBatalha.Tocar("projetil_Fire", meteoro.transform.position, paraInimigo.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(paraInimigo) : Quaternion.identity, raioMeteoro * 2f, meteoro.transform, t.Cor);
        if (sol != null) chamas.AddRange(sol.GetComponentsInChildren<ParticleSystem>());
        chamas.Add(EfeitosBatalha.Emitir("RastroMeteoro", meteoro.transform.position, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = corFogo, Tamanho = raioMeteoro * 0.7f, Vida = 0.3f, Velocidade = raioMeteoro * 0.5f, Taxa = 70f,
            Forma = ParticleSystemShapeType.Sphere, Raio = raioMeteoro * 0.3f, Duracao = 3f, Ruido = raioMeteoro * 0.5f,
            Textura = EfeitosBatalha.Tex("spark_04"), Giro = 200f
        }, meteoro.transform));
        rastro = meteoro.AddComponent<TrailRenderer>();
        rastro.time = 0.34f;
        rastro.startWidth = raioMeteoro * 1.6f * EfeitosBatalha.Escala;
        rastro.endWidth = 0f;
        rastro.minVertexDistance = 0.02f;
        rastro.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaRastro(), false);
        var amarelo = Color.Lerp(corRastro, new Color(1f, 0.92f, 0.45f), 0.6f);
        var vermelho = Color.Lerp(corFogo, new Color(0.85f, 0.15f, 0.05f), 0.5f);
        rastro.colorGradient = new Gradient
        {
            colorKeys = new[] { new GradientColorKey(amarelo, 0f), new GradientColorKey(corFogo, 0.4f), new GradientColorKey(vermelho, 1f) },
            alphaKeys = new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) }
        };
        rastro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rastro.receiveShadows = false;

        // Inclinação: o corpo tomba para a frente (como um chute voador) em 0,1 s.
        // (girofx = quanto o corpo inclina: 1 = 55°; 0 = não inclina, quando a animação já faz a pose do chute)
        var inclinacao = 55f * Mathf.Clamp(t.GiroFx, 0f, 2f);
        for (float k = 0; k < 0.1f && Vivo; k += Time.deltaTime)
        {
            if (corpo != null) corpo.localRotation = giroCorpo * Quaternion.Euler(inclinacao * (k / 0.1f), 0f, 0f);
            ParaFisica();
            yield return null;
        }
        if (!InimigoVivo) { Apagar(); yield break; }

        var inicio = transform.position;
        const float mergulho = 0.26f;
        var acertou = false;
        for (float k = 0; k < mergulho; k += Time.deltaTime)
        {
            if (!Vivo || !InimigoVivo) break;
            var p = k / mergulho;
            // Alvo: um pouco antes do centro do inimigo (o pé chega no peito dele).
            var chegada = inimigo.transform.position + (inicio - inimigo.transform.position).normalized * Perto * 0.5f;
            chegada.y = chao + _altura * 0.15f;
            var pos = Vector3.Lerp(inicio, chegada, p * p * (3f - 2f * p) * 0.4f + p * 0.6f);
            MoverPara(pos);
            ParaFisica();
            OlharPara(inimigo.transform.position);
            if (corpo != null) corpo.localRotation = giroCorpo * Quaternion.Euler(inclinacao, 0f, 0f);
            yield return null;
        }

        // ---- 4. Impacto: explosão de fogo, dano e volta para o chão num quique para trás.
        Soltar(); // a animação continua a partir do quadro N (o chute esticando)
        ApagarMeteoro(); // o meteoro estoura no impacto
        if (InimigoVivo && DistanciaAte(inimigo) <= Perto * 1.6f * FxArea(t))
        {
            Explosao(inimigo.Centro(), tam * 0.9f, corFogo);
            EfeitosBatalha.Emitir("FogoVoadora", inimigo.Centro(), Quaternion.identity, new EfeitosBatalha.Particulas
            {
                Cor = corFogo, Tamanho = tam * 0.35f, Vida = 0.5f, Velocidade = _altura * 2.5f, Rajada = 36,
                Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.2f, Duracao = 0.06f, Gravidade = -0.4f,
                Textura = EfeitosBatalha.Tex("flame_02"), Giro = 220f, EmPe = true
            });
            Acertar(inimigo, t, 1f);
            acertou = true;
        }
        if (!acertou && InimigoVivo) Errou(inimigo);

        // Quique para trás até o chão, endireitando o corpo.
        var de = transform.position;
        var volta = InimigoVivo ? transform.position - inimigo.transform.position : -transform.forward;
        volta.y = 0f;
        volta = volta.sqrMagnitude > 1e-6f ? volta.normalized : -transform.forward;
        var ate = de + volta * Perto * 1.2f;
        const float queda = 0.32f;
        for (float k = 0; k < queda && Vivo; k += Time.deltaTime)
        {
            var p = k / queda;
            var pos = Vector3.Lerp(de, ate, p);
            pos.y = Mathf.Lerp(de.y, chao, p) + _altura * 0.6f * 4f * p * (1f - p);
            MoverPara(pos);
            ParaFisica();
            if (corpo != null) corpo.localRotation = giroCorpo * Quaternion.Euler(inclinacao * (1f - p), 0f, 0f);
            yield return null;
        }
        var final = transform.position;
        final.y = chao;
        MoverPara(final);
        EfeitosBatalha.Poeira(final, _altura * 0.7f);
        Apagar();
    }

    /// <summary>Gira (só no plano) para olhar para um ponto.</summary>
    private void OlharPara(Vector3 ponto)
    {
        var d = ponto - transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
    }
}
