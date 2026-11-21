using System.Collections;
using UnityEngine;

/// <summary>
/// Cortes e socos com mais "peso" visual:
/// - Estilo Corte: cada corte é um traço de lâmina desenhado rápido de ponta a ponta (fino nas pontas, largo no meio,
///   brilho branco no miolo), virado para a câmera, com faíscas saindo no sentido do corte e um clarão no fim.
///   forma=x        → corte em X (duas diagonais cruzando, com estouro no cruzamento);
///   forma=diagonal → cortes diagonais (de cima/esquerda para baixo/direita, alternando o lado);
///   forma=vertical → cortes de cima para baixo (com faíscas batendo no chão);
///   sem forma      → sequência variada (diagonal, diagonal invertida, vertical, horizontal).
///   Quantidade = número de cortes (padrão 2; 3 nas técnicas com poder 90+). Cor = lâmina; Cor2 = miolo.
/// - Estilo Golpe com forma=soco: socos com rastro saindo do punho (ou da frente do peito, se o modelo não tiver
///   mãos), um empurrão do braço para a frente e onda de choque no impacto. Quantidade = socos (padrão 1; 3 com
///   poder 90+), alternando as mãos. Cor = rastro/impacto.
/// </summary>
public partial class CriaturaArena
{
    // ------------------------------------------------------------ Corte

    private IEnumerator EstiloCorteNovo(Tecnica t, Color cor)
    {
        yield return Investida(0.25f * FxMultCarga(t), 0.85f);
        if (!Pronto()) yield break;
        var alvo = inimigo.Centro();
        var acertou = DistanciaAte(inimigo) <= Perto * 1.5f * FxArea(t);
        var tam = _altura * FxTam(t);

        // Ângulos (no plano da câmera; 0 = da esquerda para a direita, -90 = de cima para baixo).
        float[] angulos;
        switch (t.Forma)
        {
            case "x": angulos = new[] { -40f, -140f }; break;
            case "diagonal":
            {
                var n = FxQtd(t, t.Poder >= 90 ? 3 : 2);
                angulos = new float[n];
                for (var i = 0; i < n; i++) angulos[i] = i % 2 == 0 ? -40f : -140f;
                break;
            }
            case "vertical":
            {
                var n = FxQtd(t, t.Poder >= 90 ? 3 : 1);
                angulos = new float[n];
                for (var i = 0; i < n; i++) angulos[i] = -90f + (i - (n - 1) / 2f) * 6f;
                break;
            }
            default:
            {
                var n = FxQtd(t, t.Poder >= 90 ? 3 : 2);
                float[] ciclo = { -40f, -140f, -90f, 0f };
                angulos = new float[n];
                for (var i = 0; i < n; i++) angulos[i] = ciclo[i % ciclo.Length];
                break;
            }
        }

        var desloca = t.Forma == "vertical" && angulos.Length > 1 ? tam * 0.22f : 0f; // verticais lado a lado
        for (var i = 0; i < angulos.Length; i++)
        {
            var lado = (i - (angulos.Length - 1) / 2f) * desloca;
            var centro = alvo + EixosCamera(alvo).direita * lado;
            StartCoroutine(TracoDeLamina(centro, angulos[i], tam * 1.35f, tam * 0.2f, cor, t.Cor2 ?? Color.white));
            if (t.Forma == "vertical") EfeitosBatalha.Poeira(inimigo.transform.position, _altura * 0.5f);
            yield return new WaitForSeconds(t.Forma == "x" ? 0.09f : 0.12f);
        }

        // Fim: clarão (no X, estouro grande no cruzamento) e o corte pronto do elemento.
        yield return new WaitForSeconds(0.06f);
        var forte = t.Forma == "x" || angulos.Length >= 3;
        EfeitosBatalha.Impacto(alvo, tam * (forte ? 0.75f : 0.5f), Color.Lerp(cor, Color.white, 0.35f), forte);
        var chaveCorte = VfxBatalha.Tem("corte_" + t.Atributo) ? "corte_" + t.Atributo : "corte";
        var paraCamera = Camera.main != null ? Quaternion.LookRotation(Camera.main.transform.position - alvo) : Quaternion.identity;
        if (t.Forma == "x") VfxBatalha.Tocar(chaveCorte, alvo, paraCamera, tam);
        if (acertou && InimigoVivo) Acertar(inimigo, t, 1f); else Errou(inimigo);
    }

    /// <summary>Direita/cima/frente da câmera vistos do ponto (os cortes ficam de frente para quem joga).</summary>
    private (Vector3 direita, Vector3 cima, Vector3 paraCamera) EixosCamera(Vector3 ponto)
    {
        var cam = Camera.main;
        if (cam == null) return (transform.right, Vector3.up, -transform.forward);
        var para = cam.transform.position - ponto;
        return (cam.transform.right, cam.transform.up, para.sqrMagnitude > 1e-6f ? para.normalized : -cam.transform.forward);
    }

    /// <summary>
    /// Um traço de lâmina: desenhado da ponta inicial à final em ~0,07 s (um pouco curvo), fino nas pontas e largo no
    /// meio, com um miolo claro por cima; depois some. Faíscas saem no sentido do corte.
    /// </summary>
    private IEnumerator TracoDeLamina(Vector3 centro, float angulo, float comprimento, float largura, Color cor, Color miolo)
    {
        var (direita, cima, paraCamera) = EixosCamera(centro);
        var a = angulo * Mathf.Deg2Rad;
        var dir = direita * Mathf.Cos(a) + cima * Mathf.Sin(a);
        var perp = -direita * Mathf.Sin(a) + cima * Mathf.Cos(a);
        centro += paraCamera * _altura * 0.45f; // na frente do alvo (não some dentro do modelo)

        const int n = 16;
        var pontos = new Vector3[n];
        for (var i = 0; i < n; i++)
        {
            var s = i / (n - 1f) - 0.5f;
            pontos[i] = centro + dir * s * comprimento + perp * comprimento * 0.18f * (0.25f - s * s); // leve curva
        }

        var forma = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.45f, 1f), new Keyframe(1f, 0.05f));
        var linha = CriarLinha("Lamina", largura, cor, forma);
        var brilho = CriarLinha("LaminaMiolo", largura * 0.35f, miolo, forma);

        // Desenha (a ponta corre pela linha).
        const float desenho = 0.07f;
        for (float k = 0; k < desenho; k += Time.deltaTime)
        {
            var visiveis = Mathf.Clamp(Mathf.CeilToInt(k / desenho * n), 2, n);
            Definir(linha, pontos, visiveis);
            Definir(brilho, pontos, visiveis);
            yield return null;
        }
        Definir(linha, pontos, n);
        Definir(brilho, pontos, n);

        // Faíscas no sentido do corte, saindo do meio.
        EfeitosBatalha.Emitir("FaiscasCorte", centro, Quaternion.LookRotation(dir), new EfeitosBatalha.Particulas
        {
            Cor = Color.Lerp(cor, Color.white, 0.4f), Tamanho = _altura * 0.07f, Vida = 0.3f, Velocidade = _altura * 4f, Rajada = 16,
            Forma = ParticleSystemShapeType.Cone, Angulo = 18f, Raio = _altura * 0.05f, Duracao = 0.06f, Gravidade = 0.6f,
            Textura = EfeitosBatalha.Tex("spark_01"), Esticar = 0.06f
        });

        // Some (afina e apaga).
        const float some = 0.28f;
        for (float k = 0; k < some && linha != null; k += Time.deltaTime)
        {
            var p = k / some;
            var c = cor; c.a = cor.a * (1f - p);
            var m = miolo; m.a = 1f - p;
            linha.startColor = linha.endColor = c;
            brilho.startColor = brilho.endColor = m;
            linha.widthMultiplier = largura * (1f - 0.6f * p);
            brilho.widthMultiplier = largura * 0.35f * (1f - p);
            yield return null;
        }
        if (linha != null) Destroy(linha.gameObject);
        if (brilho != null) Destroy(brilho.gameObject);
    }

    private static LineRenderer CriarLinha(string nome, float largura, Color cor, AnimationCurve forma)
    {
        var l = new GameObject("Linha_" + nome).AddComponent<LineRenderer>();
        l.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaRastro(), true);
        l.widthMultiplier = largura;
        l.widthCurve = forma;
        l.numCapVertices = 2;
        l.startColor = l.endColor = cor;
        l.alignment = LineAlignment.View;
        l.textureMode = LineTextureMode.Stretch;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false;
        l.positionCount = 0;
        return l;
    }

    private static void Definir(LineRenderer l, Vector3[] pontos, int quantos)
    {
        if (l == null) return;
        l.positionCount = quantos;
        for (var i = 0; i < quantos; i++) l.SetPosition(i, pontos[i]);
    }

    // ------------------------------------------------------------ Soco com rastro

    private IEnumerator EstiloSoco(Tecnica t, Color cor)
    {
        var socos = FxQtd(t, t.Poder >= 90 ? 3 : 1);
        var maos = Maos();
        var tam = _altura * FxTam(t);
        var corRastro = t.Cor2 ?? Color.Lerp(cor, Color.white, 0.35f);
        var acertos = 0;
        for (var i = 0; i < socos; i++)
        {
            // Punho: a mão do modelo (alternando) ou um ponto na frente do peito que "estica" no soco.
            Transform punho = null;
            if (maos.Count > 0)
            {
                var m = maos[(maos.Count - 1 + i) % maos.Count].ponta; // começa pela direita
                if (m != null && m.Length > 0) punho = m[m.Length / 2];
            }
            var ponto = new GameObject("RastroSoco").transform;
            var semMao = punho == null;
            if (semMao)
            {
                ponto.SetParent(transform, false);
                ponto.position = transform.position + Vector3.up * _altura * 0.55f + transform.right * _altura * (i % 2 == 0 ? 0.18f : -0.18f);
            }
            else ponto.SetParent(punho, false);
            var rastro = ponto.gameObject.AddComponent<TrailRenderer>();
            rastro.time = 0.2f;
            rastro.startWidth = tam * 0.24f * EfeitosBatalha.Escala;
            rastro.endWidth = 0f;
            rastro.minVertexDistance = 0.005f;
            rastro.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaRastro(), true);
            rastro.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(corRastro, 0.35f), new GradientColorKey(cor, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) }
            };
            rastro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Bote (o primeiro chega perto; os seguintes são jabs curtos) e o braço "estica" para a frente.
            var duracao = (i == 0 ? 0.26f : 0.16f) * FxMultCarga(t);
            var inicioLocal = ponto.localPosition;
            var bote = StartCoroutine(Investida(duracao, i == 0 ? 0.85f : 0.35f));
            if (semMao)
                for (float k = 0; k < duracao && Pronto(); k += Time.deltaTime)
                {
                    var p = k / duracao;
                    var estica = p < 0.55f ? 0f : Mathf.Sin((p - 0.55f) / 0.45f * Mathf.PI * 0.5f);
                    ponto.localPosition = inicioLocal + Vector3.forward * (_altura * 0.75f * estica / Mathf.Max(0.0001f, transform.lossyScale.z));
                    yield return null;
                }
            else yield return new WaitForSeconds(duracao);
            if (bote != null) StopCoroutine(bote);
            if (!Pronto()) { rastro.emitting = false; Destroy(ponto.gameObject, rastro.time + 0.05f); yield break; }

            if (DistanciaAte(inimigo) <= Perto * 1.5f * FxArea(t))
            {
                var onde = inimigo.Centro() + (transform.position - inimigo.transform.position).normalized * _altura * 0.2f;
                var ultimo = i == socos - 1;
                EfeitosBatalha.Impacto(onde, tam * (ultimo ? 0.7f : 0.45f), cor, ultimo);
                OndaDeChoque(onde, tam * (ultimo ? 0.9f : 0.55f), corRastro);
                // Linhas de velocidade saindo pelas costas do alvo (no sentido do soco).
                var sentido = inimigo.transform.position - transform.position;
                sentido.y = 0f;
                if (sentido.sqrMagnitude < 1e-6f) sentido = transform.forward;
                EfeitosBatalha.Emitir("LinhasSoco", onde, Quaternion.LookRotation(sentido.normalized), new EfeitosBatalha.Particulas
                {
                    Cor = corRastro, Tamanho = _altura * 0.06f, Vida = 0.25f, Velocidade = _altura * 5f, Rajada = ultimo ? 22 : 12,
                    Forma = ParticleSystemShapeType.Cone, Angulo = 25f, Raio = _altura * 0.1f, Duracao = 0.05f, Gravidade = 0f,
                    Textura = EfeitosBatalha.Tex("spark_01"), Esticar = 0.12f
                });
                Acertar(inimigo, t, 1f / socos);
                acertos++;
            }
            rastro.emitting = false;
            Destroy(ponto.gameObject, rastro.time + 0.05f);
            if (i < socos - 1) yield return new WaitForSeconds(0.06f);
        }
        if (acertos == 0) Errou(inimigo);
    }

    /// <summary>Anel que se abre rápido no ponto do impacto, de frente para a câmera.</summary>
    private void OndaDeChoque(Vector3 ponto, float tamanho, Color cor) => StartCoroutine(AnimarOnda(ponto, tamanho, cor));

    private IEnumerator AnimarOnda(Vector3 ponto, float tamanho, Color cor)
    {
        const int n = 28;
        var (direita, cima, _) = EixosCamera(ponto);
        var anel = CriarLinha("OndaSoco", tamanho * 0.08f, cor, AnimationCurve.Constant(0f, 1f, 1f));
        anel.loop = true;
        anel.positionCount = n;
        const float dur = 0.22f;
        for (float k = 0; k < dur && anel != null; k += Time.deltaTime)
        {
            var p = k / dur;
            var r = tamanho * 0.5f * Mathf.Lerp(0.2f, 1f, 1f - (1f - p) * (1f - p));
            for (var i = 0; i < n; i++)
            {
                var a = i * Mathf.PI * 2f / n;
                anel.SetPosition(i, ponto + (direita * Mathf.Cos(a) + cima * Mathf.Sin(a)) * r);
            }
            var c = cor; c.a = 1f - p;
            anel.startColor = anel.endColor = c;
            anel.widthMultiplier = tamanho * 0.08f * (1f - 0.7f * p);
            yield return null;
        }
        if (anel != null) Destroy(anel.gameObject);
    }
}
