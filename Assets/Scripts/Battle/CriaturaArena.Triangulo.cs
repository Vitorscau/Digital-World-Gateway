using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Golpes do Rapidmon:
/// - forma=maos (Missil): um míssil sai de cada mão/canhão (J_weapon_l/r; sem eles, das mãos) — Rapid Fire.
/// - forma=triangulo (Raio): uma bola de energia em cada mão e uma nos pés; uma linha liga uma à outra até fechar
///   o triângulo e sai um laser com o corte em triângulo até o inimigo (Tri-Beam). Cor = energia; Cor2 = miolo.
/// </summary>
public partial class CriaturaArena
{
    /// <summary>
    /// Golpes que tocam a animação dentro do próprio efeito (depois da cena do especial), para o efeito sair
    /// na pose certa: metralhadora (braços para a frente), mísseis das mãos e o triângulo (braços abertos).
    /// </summary>
    private static bool AnimaNoEfeito(Tecnica t) => t.Forma == "balas" || t.Forma == "maos" || t.Forma == "triangulo"
        || (t.Forma == "voadora" && t.QuadroPausa > 0); // chute voador congelado: a animação começa junto com o pulo (não duas vezes)

    /// <summary>Toca a animação da técnica (a da tabela, a especial ou a padrão) — usado pelos golpes de <see cref="AnimaNoEfeito"/>.</summary>
    private void AnimarTecnica(Tecnica t)
    {
        if (!TocarEstado(t.Animacao) && !TocarEstado(AnimacaoEspecial(t))) Animar(nomeAnimacaoEspecial);
    }

    /// <summary>A arma de cada braço: o osso "weapon" (canhão do Rapidmon) ou, sem ele, a mão. Esquerda e direita.</summary>
    private List<Transform> ArmasDosBracos()
    {
        var lista = new List<Transform>();
        foreach (var lado in new[] { "_l", "_r" })
        {
            var osso = AcharOsso("J_weapon" + lado);
            if (osso == null)
            {
                var maos = Maos();
                var i = lado == "_l" ? 0 : maos.Count - 1;
                if (i >= 0 && i < maos.Count) osso = maos[i].ponta[maos[i].ponta.Length / 2];
            }
            if (osso != null && !lista.Contains(osso)) lista.Add(osso);
        }
        return lista;
    }

    // ------------------------------------------------------------ Um míssil de cada mão (Rapid Fire)

    private IEnumerator EstiloMisseisDasMaos(Tecnica t, Color cor)
    {
        // A animação começa aqui; os mísseis saem quando os braços vão para a frente (~20% do attack02 do Rapidmon).
        AnimarTecnica(t);
        yield return null;
        yield return EsperarAnimacao(0.2f, 0.4f);
        if (!Pronto()) yield break;
        var armas = ArmasDosBracos();
        var n = Mathf.Max(armas.Count, 1);
        for (var i = 0; i < n && Pronto(); i++)
        {
            Vector3? saida = i < armas.Count ? armas[i].position : (Vector3?)null;
            if (saida.HasValue)
                EfeitosBatalha.Impacto(saida.Value, _altura * 0.25f * FxTam(t), new Color(1f, 0.75f, 0.35f), false); // clarão no lançador
            StartCoroutine(VoarTorpedo(t, n, true, saida));
            yield return new WaitForSeconds(0.08f);
        }
        yield return new WaitForSeconds(0.3f);
    }

    // ------------------------------------------------------------ Laser triangular (Tri-Beam)

    /// <summary>Os três cantos do triângulo: mão esquerda, mão direita e os pés (no meio dos dois).</summary>
    private Vector3[] CantosDoTriangulo()
    {
        var armas = ArmasDosBracos();
        var pe1 = AcharOsso("J_foot_l") ?? AcharOsso("J_toe_l");
        var pe2 = AcharOsso("J_foot_r") ?? AcharOsso("J_toe_r");
        var pes = pe1 != null && pe2 != null ? (pe1.position + pe2.position) * 0.5f
            : pe1 != null ? pe1.position : transform.position + Vector3.up * (_altura * 0.08f);
        var esq = armas.Count > 0 ? armas[0].position : Centro() - transform.right * (_altura * 0.35f);
        var dir = armas.Count > 1 ? armas[armas.Count - 1].position : Centro() + transform.right * (_altura * 0.35f);
        // Um pouco à frente do corpo (as bolas e o laser não ficam dentro dele).
        var frente = transform.forward * (_altura * 0.18f);
        return new[] { esq + frente, dir + frente, pes + frente };
    }

    private IEnumerator EstiloTriangulo(Tecnica t, Color cor)
    {
        if (!Pronto()) yield break;
        // A animação começa aqui e o triângulo só nasce com os braços abertos (no special01 do Rapidmon, de 40% até o
        // fim; antes as mãos ficam juntas). Depois que o laser sai, os cantos ficam parados (a pose pode acabar).
        AnimarTecnica(t);
        yield return null;
        yield return EsperarAnimacao(0.38f, 0.9f);
        if (!Pronto()) yield break;
        var corEnergia = t.Cor ?? new Color(0.4f, 1f, 0.4f);
        var corMiolo = t.Cor2 ?? Color.Lerp(corEnergia, Color.white, 0.7f);
        var tam = _altura * 0.13f * FxTam(t);
        var criados = new List<GameObject>();
        Mesh malha = null;

        // 1) Uma bola de energia em cada canto (mãos e pés), crescendo e acompanhando o corpo.
        var bolas = new GameObject[3];
        for (var i = 0; i < 3; i++)
        {
            var b = new GameObject("BolaTriangulo");
            var brilho = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), corEnergia, Vector3.zero, tam * 3.2f, aditivo: true);
            brilho.transform.SetParent(b.transform, false);
            var miolo = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_03"), corMiolo, Vector3.zero, tam * 1.3f, aditivo: true);
            miolo.transform.SetParent(b.transform, false);
            bolas[i] = b;
            criados.Add(b);
            _disparos.Add(b);
        }
        void Seguir(Vector3[] cantos, float escala)
        {
            for (var i = 0; i < 3; i++)
                if (bolas[i] != null)
                {
                    bolas[i].transform.position = cantos[i];
                    bolas[i].transform.localScale = Vector3.one * escala;
                }
        }
        var carga = Mathf.Max(0.15f, 0.45f * FxMultCarga(t));
        for (float k = 0f; k < carga; k += Time.deltaTime)
        {
            if (!Pronto()) { Limpar(); yield break; }
            Seguir(CantosDoTriangulo(), Mathf.SmoothStep(0.1f, 1f, k / carga) * (1f + Mathf.Sin(k * 30f) * 0.08f));
            yield return null;
        }

        // 2) As arestas vão se ligando, uma depois da outra, até fechar o triângulo.
        var mat = EfeitosBatalha.MaterialDe(TexturaRastro(), true);
        var reto = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        var arestas = new LineRenderer[3];
        for (var i = 0; i < 3; i++)
        {
            arestas[i] = CriarTraco("ArestaTriangulo", tam * 0.55f, corEnergia, reto, mat, 3);
            arestas[i].positionCount = 2;
            criados.Add(arestas[i].gameObject);
        }
        var ligar = Mathf.Max(0.18f, 0.45f * FxMultCarga(t));
        for (float k = 0f; k <= ligar; k += Time.deltaTime)
        {
            if (!Pronto()) { Limpar(); yield break; }
            var c = CantosDoTriangulo();
            Seguir(c, 1f + Mathf.Sin(k * 30f) * 0.08f);
            var p = k / ligar * 3f; // 0..3: aresta 0 (0..1), 1 (1..2), 2 (2..3)
            for (var i = 0; i < 3; i++)
            {
                var f = Mathf.Clamp01(p - i);
                var a = c[i];
                var b = c[(i + 1) % 3];
                arestas[i].SetPosition(0, a);
                arestas[i].SetPosition(1, Vector3.Lerp(a, b, f));
                arestas[i].enabled = f > 0.001f;
            }
            yield return null;
        }

        // 3) Laser com o corte em triângulo: um prisma do triângulo até além do inimigo.
        var cantos = CantosDoTriangulo();
        var centro = (cantos[0] + cantos[1] + cantos[2]) / 3f;
        var mira = inimigo.Centro() + new Vector3(inimigo._velocidade.x, 0f, inimigo._velocidade.z) * 0.1f * EspertezaLonge;
        var direcao = (mira - centro);
        direcao = direcao.sqrMagnitude > 1e-6f ? direcao.normalized : transform.forward;
        var comprimento = Vector3.Distance(centro, mira) + _altura * 1.2f;
        var raioTri = 0f;
        foreach (var v in cantos) raioTri = Mathf.Max(raioTri, Vector3.Distance(v, centro));

        var prisma = new GameObject("LaserTriangulo");
        criados.Add(prisma);
        _disparos.Add(prisma);
        malha = new Mesh { name = "LaserTriangulo" };
        prisma.AddComponent<MeshFilter>().sharedMesh = malha;
        var r = prisma.AddComponent<MeshRenderer>();
        var matPrisma = EfeitosBatalha.MaterialDe(Texture2D.whiteTexture, true);
        if (matPrisma.HasProperty("_Cull")) matPrisma.SetFloat("_Cull", 0f);
        if (matPrisma.HasProperty("_CullMode")) matPrisma.SetFloat("_CullMode", 0f);
        r.sharedMaterial = matPrisma;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Arestas compridas do prisma (as linhas brilhantes do laser) e o miolo no meio.
        var linhas = new LineRenderer[4];
        for (var i = 0; i < 4; i++)
        {
            linhas[i] = CriarTraco(i < 3 ? "ArestaLaser" : "MioloLaser", i < 3 ? tam * 0.45f : tam * 1.1f, i < 3 ? corMiolo : corEnergia, reto, mat, 4);
            linhas[i].positionCount = 2;
            criados.Add(linhas[i].gameObject);
        }
        EfeitosBatalha.Impacto(centro, _altura * 0.5f * FxTam(t), corEnergia, true);

        void MontarPrisma(float alcance, float pulso, float alfa)
        {
            var perto = new Vector3[3];
            var longe = new Vector3[3];
            for (var i = 0; i < 3; i++)
            {
                perto[i] = centro + (cantos[i] - centro) * pulso;
                longe[i] = perto[i] + direcao * alcance;
            }
            // 3 lados (2 triângulos cada) + as duas tampas.
            var v = new List<Vector3>();
            var tri = new List<int>();
            for (var i = 0; i < 3; i++)
            {
                var j = (i + 1) % 3;
                var b0 = v.Count;
                v.Add(perto[i]); v.Add(perto[j]); v.Add(longe[i]); v.Add(longe[j]);
                tri.AddRange(new[] { b0, b0 + 2, b0 + 1, b0 + 1, b0 + 2, b0 + 3 });
            }
            var t0 = v.Count;
            v.AddRange(perto);
            tri.AddRange(new[] { t0, t0 + 1, t0 + 2 });
            malha.Clear();
            malha.SetVertices(v);
            malha.SetTriangles(tri, 0);
            malha.RecalculateBounds();
            matPrisma.color = new Color(corEnergia.r, corEnergia.g, corEnergia.b, 0.45f * alfa);
            for (var i = 0; i < 3; i++)
            {
                linhas[i].SetPosition(0, perto[i]);
                linhas[i].SetPosition(1, longe[i]);
                var c = corMiolo; c.a = alfa; linhas[i].startColor = linhas[i].endColor = c;
                // A aresta do triângulo na boca do laser continua acesa.
                arestas[i].SetPosition(0, perto[i]);
                arestas[i].SetPosition(1, perto[(i + 1) % 3]);
                arestas[i].startColor = arestas[i].endColor = c;
            }
            linhas[3].SetPosition(0, centro);
            linhas[3].SetPosition(1, centro + direcao * alcance);
            var cm = corEnergia; cm.a = 0.8f * alfa; linhas[3].startColor = linhas[3].endColor = cm;
        }

        // Sai do triângulo até o alvo bem rápido, segura um instante pulsando e some.
        var acertou = false;
        const float sair = 0.12f, segurar = 0.45f, sumir = 0.2f;
        for (float k = 0f; k < sair + segurar + sumir; k += Time.deltaTime)
        {
            var alcance = comprimento * Mathf.Clamp01(k / sair);
            var pulso = 1f + Mathf.Sin(k * 40f) * 0.06f;
            var alfa = k < sair + segurar ? 1f : 1f - (k - sair - segurar) / sumir;
            MontarPrisma(alcance, pulso, alfa);
            if (!acertou && k >= sair)
            {
                acertou = true;
                if (InimigoVivo && inimigo._estado != Estado.Esquivando &&
                    DistanciaAoSegmento(inimigo.Centro(), centro, centro + direcao * comprimento) <= (raioTri + inimigo._altura * 0.35f) * FxArea(t))
                {
                    EfeitosBatalha.Impacto(inimigo.Centro(), _altura * 0.6f * FxTam(t), corEnergia, true);
                    Acertar(inimigo, t, 1f);
                }
                else Errou(inimigo);
            }
            yield return null;
        }
        Limpar();

        void Limpar()
        {
            foreach (var g in criados)
                if (g != null) { _disparos.Remove(g); Destroy(g); }
            if (malha != null) Destroy(malha);
        }
    }
}
