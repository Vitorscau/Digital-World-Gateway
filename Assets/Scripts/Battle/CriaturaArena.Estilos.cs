using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Os ataques especiais de cada Digimon na arena, pelo estilo da técnica (coluna "Estilo" do tecnicas.txt, escolhida
/// pela descrição real do ataque). Cada estilo tem preparação, partículas e um jeito de acertar — e quase todos dá
/// para evitar se mexendo: disparos voam em linha reta, raios e sopros acertam o que está na linha/cone, chuva e
/// pilar avisam no chão antes, ondas e tremores se espalham pelo chão.
/// </summary>
public partial class CriaturaArena
{
    /// <summary>Usa uma técnica agora (para testar e pré-visualizar os ataques no Editor).</summary>
    public void UsarTecnicaDeTeste(Tecnica t)
    {
        if (t == null || !Vivo || inimigo == null) return;
        StopCoroutine(nameof(Agir));
        _estado = Estado.Livre;
        _mp = Mathf.Max(_mp, t.CustoMP); // no teste o MP nunca acaba
        StartCoroutine(Agir(t));
    }

    /// <summary>Estilos que terminam de perto do inimigo (o Digimon pula de volta depois).</summary>
    private static bool TerminaDePerto(Tecnica t) => TerminaDePerto(t.Estilo) || (t.Estilo == EstiloTecnica.Tornado && t.Forma == "funil"); // tornado em volta dele: termina colado no alvo

    private static bool TerminaDePerto(EstiloTecnica e) =>
        e == EstiloTecnica.Golpe || e == EstiloTecnica.Corte || e == EstiloTecnica.Investida || e == EstiloTecnica.Espinhos || e == EstiloTecnica.Garras;

    private IEnumerator ExecutarEstilo(Tecnica t, Color cor)
    {
        // Som em loop (Vitrine): toca enquanto o efeito dura. No sopro ele começa e para junto com a partícula
        // (EstiloSopro); nos outros, do começo ao fim do estilo.
        SomLoop loop = null;
        if (!string.IsNullOrEmpty(t.SomLoop) && t.Estilo != EstiloTecnica.Sopro)
            loop = Sons.Loop(t.SomLoop, () => this != null && Vivo && _estado == Estado.Agindo);
        yield return ExecutarEstiloSemSom(t, cor);
        if (loop != null) loop.Parar();
    }

    private IEnumerator ExecutarEstiloSemSom(Tecnica t, Color cor)
    {
        switch (t.Estilo)
        {
            case EstiloTecnica.Projetil: yield return EstiloProjetil(t, cor); break;
            case EstiloTecnica.Rajada: yield return EstiloRajada(t, cor); break;
            case EstiloTecnica.EsferaGigante: yield return EstiloEsferaGigante(t, cor); break;
            case EstiloTecnica.Raio: yield return EstiloRaio(t, cor); break;
            case EstiloTecnica.Sopro: yield return EstiloSopro(t, cor); break;
            case EstiloTecnica.Relampago: yield return EstiloRelampago(t, cor); break;
            case EstiloTecnica.Bolhas: yield return EstiloBolhas(t, cor); break;
            case EstiloTecnica.Chuva: yield return EstiloChuva(t, cor); break;
            case EstiloTecnica.Tornado: yield return EstiloTornado(t, cor); break;
            case EstiloTecnica.Pilar: yield return EstiloPilar(t, cor); break;
            case EstiloTecnica.Onda: yield return EstiloOnda(t, cor); break;
            case EstiloTecnica.Corte: yield return EstiloCorte(t, cor); break;
            case EstiloTecnica.Investida: yield return EstiloInvestida(t, cor); break;
            case EstiloTecnica.Tremor: yield return EstiloTremor(t, cor); break;
            case EstiloTecnica.Espinhos: yield return EstiloEspinhos(t, cor); break;
            case EstiloTecnica.Torpedo: yield return EstiloTorpedo(t, cor); break;
            case EstiloTecnica.Garras: yield return EstiloGarras(t, cor); break;
            case EstiloTecnica.Congelante: yield return EstiloCongelante(t, cor); break;
            case EstiloTecnica.Missil: yield return EstiloMissil(t, cor); break;
            case EstiloTecnica.Lasers: yield return EstiloLasers(t, cor); break;
            case EstiloTecnica.Portal: yield return EstiloPortal(t, cor); break;
            case EstiloTecnica.SeteEsferas: yield return EstiloSeteEsferas(t, cor); break;
            case EstiloTecnica.Detonacao: yield return EstiloDetonacao(t, cor); break;
            case EstiloTecnica.Espiral: yield return EstiloEspiral(t, cor); break;
            case EstiloTecnica.Penas: yield return EstiloPenas(t, cor); break;
            case EstiloTecnica.Chicote: yield return EstiloChicote(t, cor); break;
            default: yield return EstiloGolpe(t, cor); break;
        }
    }

    // ------------------------------------------------------------ Disparos

    /// <summary>Uma bola de energia (Pepper Breath, Pyro Sphere...).</summary>
    private IEnumerator EstiloProjetil(Tecnica t, Color cor)
    {
        // Escala da técnica (coluna do tecnicas.txt): ex.: Pepper Breath 0,5 = bola de fogo pela metade.
        var escala = FxTam(t);
        // forma=chama: antes de disparar, uma chama cartoon sai da boca (Pepper Breath).
        ParticleSystem chama = null;
        if (t.Forma == "chama")
        {
            // Chama cartoon animada (folha 4x4) saindo da boca para a frente e um pouco para cima.
            var frente = (transform.forward * 0.85f + Vector3.up * 0.35f).normalized;
            chama = ChamaCartoon(PontoDaBoca(), frente, _altura * 0.28f * escala, transform, t.Cor);
            yield return new WaitForSeconds(0.4f);
        }
        var carga = EfeitosBatalha.Carga(transform, SaidaLocal(t), _altura * (0.22f + 0.18f * Forca(t)) * escala, cor, 0.4f);
        yield return FxCarga(t, 0.4f);
        if (carga != null) Destroy(carga);
        if (chama != null)
        {
            chama.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(chama.gameObject, 0.7f);
        }
        if (!Pronto()) yield break;
        var n = FxQtd(t, 1);
        for (var i = 0; i < n && Pronto(); i++)
        {
            StartCoroutine(Voar(t, inimigo, Saida(t), _altura * (0.18f + 0.14f * Forca(t)) * escala, Perto * 7f * FxVel(t), cor, 1f / n,
                desvioMira: n > 1 ? _altura * 0.15f : 0f));
            if (i < n - 1) yield return new WaitForSeconds(0.15f);
        }
        yield return new WaitForSeconds(0.2f);
    }

    /// <summary>Vários disparos pequenos em sequência (mísseis, agulhas, penas, flechas...).</summary>
    private IEnumerator EstiloRajada(Tecnica t, Color cor)
    {
        if (t.Forma == "balas") { yield return EstiloBalas(t, cor); yield break; } // metralhadora dos braços (Gargo Pellets)
        yield return EstiloRajadaNormal(t, cor);
    }

    private IEnumerator EstiloRajadaNormal(Tecnica t, Color cor)
    {
        var carga = EfeitosBatalha.Carga(transform, PontoDisparoLocal(), _altura * 0.2f * FxTam(t), cor, 0.3f * FxMultCarga(t));
        yield return FxCarga(t, 0.3f);
        if (carga != null) Destroy(carga);
        var tiros = FxQtd(t, 5);
        for (var i = 0; i < tiros && Pronto(); i++)
        {
            var lado = transform.right * (Random.Range(-0.25f, 0.25f) * _altura) + Vector3.up * (Random.Range(-0.1f, 0.15f) * _altura);
            StartCoroutine(Voar(t, inimigo, Boca() + lado, _altura * 0.08f * FxTam(t), Perto * 9f * FxVel(t), cor, 1.25f / tiros, desvioMira: _altura * 0.25f));
            yield return new WaitForSeconds(0.09f);
        }
        yield return new WaitForSeconds(0.15f);
    }

    /// <summary>Esfera enorme carregada acima da cabeça e arremessada (Terra Force, Gaia Force...).</summary>
    private IEnumerator EstiloEsferaGigante(Tecnica t, Color cor)
    {
        var acima = new Vector3(0f, _altura * (0.9f + 0.5f * FxTam(t)), _altura * 0.1f);
        // origem=boca (ex.: Nova Blast do Greymon): a bola junta e sai da boca, um pouco à frente do focinho.
        var daBoca = t.Origem == "boca";
        if (daBoca) acima = Quaternion.Inverse(transform.rotation) * (PontoDaBoca() - transform.position) + Vector3.forward * (_altura * 0.25f * FxTam(t));
        var carga = EfeitosBatalha.Carga(transform, acima, _altura * (daBoca ? 0.45f : 0.75f) * FxTam(t), cor, 0.9f * FxMultCarga(t));
        // Energia sendo puxada de volta para a esfera.
        EfeitosBatalha.Emitir("Juntando", transform.position + transform.rotation * acima, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = _altura * 0.1f, Vida = 0.5f, Velocidade = -_altura * 2.2f, Taxa = 90f,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * (daBoca ? 0.6f : 1.1f), Duracao = 0.8f
        });
        yield return FxCarga(t, 0.9f);
        if (carga != null) Destroy(carga);
        if (!Pronto()) yield break;
        StartCoroutine(Voar(t, inimigo, transform.position + transform.rotation * acima, _altura * 0.55f * FxTam(t), Perto * 4.5f * FxVel(t), cor, 1f,
            raioExtra: _altura * 0.35f * FxTam(t), explosao: true));
        yield return new WaitForSeconds(0.3f);
    }

    /// <summary>Bolhas lentas e balançando (bebês).</summary>
    private IEnumerator EstiloBolhas(Tecnica t, Color cor)
    {
        yield return FxCarga(t, 0.25f);
        // Cor da bolha: clarinha, puxando para a cor da técnica (sem cor própria = azul-bebê de sabão).
        var corBolha = t.Cor.HasValue ? Color.Lerp(t.Cor.Value, Color.white, 0.35f) : Color.Lerp(cor, new Color(0.75f, 0.92f, 1f), 0.7f);
        var n = FxQtd(t, 5);
        // Vaporzinho em volta da boca enquanto sopra: uma nuvenzinha no começo e névoa saindo para a frente.
        // Com Cor própria, o vapor fica dessa cor (um pouco mais clara); sem ela, quase branco puxando para a bolha.
        var corVapor = t.Cor2.HasValue ? t.Cor2.Value : t.Cor.HasValue ? Color.Lerp(t.Cor.Value, Color.white, 0.3f) : Color.Lerp(corBolha, Color.white, 0.8f);
        corVapor.a = 0.35f;
        var duracaoVapor = n * 0.11f + 0.15f;
        EfeitosBatalha.Emitir("VaporBolhas", Boca(), Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = corVapor, Tamanho = _altura * 0.09f * FxTam(t), Vida = 0.55f, Velocidade = _altura * 0.25f, Rajada = 5,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.08f, Duracao = 0.1f, Crescer = true, Gravidade = -0.04f,
            Textura = EfeitosBatalha.Tex("poeira_atlas"), Atlas = 3, Fumaca = true, Giro = 40f
        }, transform);
        EfeitosBatalha.Emitir("NevoaBolhas", Boca(), Quaternion.LookRotation(transform.forward), new EfeitosBatalha.Particulas
        {
            Cor = corVapor, Tamanho = _altura * 0.07f * FxTam(t), Vida = 0.45f, Velocidade = _altura * 0.5f, Taxa = 18f,
            Forma = ParticleSystemShapeType.Cone, Angulo = 30f, Raio = _altura * 0.05f, Duracao = duracaoVapor, Crescer = true,
            Gravidade = -0.05f, Textura = EfeitosBatalha.Tex("poeira_atlas"), Atlas = 3, Fumaca = true, Giro = 40f
        }, transform);
        // Sopradas em leque, de tamanhos variados, com bolhinhas pequenas no meio (só enfeite, não dão dano).
        for (var i = 0; i < n && Pronto(); i++)
        {
            var tamanho = _altura * Random.Range(0.11f, 0.19f) * FxTam(t);
            // Som de bolha a cada soprada (sem som escolhido na Vitrine), mais agudo nas bolhas pequenas.
            if (string.IsNullOrEmpty(t.Som)) Sons.Tocar(Sons.Bolha, 0.55f, Random.Range(1.05f, 1.35f));
            StartCoroutine(VoarBolha(t, inimigo, tamanho, corBolha, 1.1f / n, true));
            if (Random.value < 0.7f)
                StartCoroutine(VoarBolha(t, inimigo, tamanho * Random.Range(0.3f, 0.5f), corBolha, 0f, false));
            yield return new WaitForSeconds(Random.Range(0.08f, 0.14f));
        }
        yield return new WaitForSeconds(0.2f);
    }

    /// <summary>
    /// Uma bolha de sabão: sai da boca num leque, flutua devagar balançando e subindo de leve, "respira" (estica e
    /// encolhe) e estoura ao encostar no alvo ou no fim do caminho. <paramref name="fracao"/> 0 = só enfeite.
    /// </summary>
    private IEnumerator VoarBolha(Tecnica t, CriaturaArena alvo, float tamanho, Color cor, float fracao, bool conta)
    {
        if (alvo == null || !alvo.Vivo) yield break;
        var inicio = Boca();
        var bolha = EfeitosBatalha.PlacaSolta(TexturaBolha(), cor, inicio, tamanho * 2f);
        bolha.name = "Bolha_" + t.Nome;
        _disparos.Add(bolha);
        var olhar = bolha.GetComponent<OlharCamera>();
        if (olhar != null) olhar.giro = Random.Range(-25f, 25f);
        var escala = bolha.transform.localScale;

        // Leque: cada bolha sai um pouco para o lado e para cima; mira onde o alvo vai estar.
        var velocidade = Perto * Random.Range(2.6f, 3.6f) * FxVel(t);
        var tempoVoo = Vector3.Distance(inicio, alvo.Centro()) / Mathf.Max(0.0001f, velocidade);
        var mira = alvo.Centro() + new Vector3(alvo._velocidade.x, 0f, alvo._velocidade.z) * tempoVoo * EspertezaLonge;
        var direcao = (mira - inicio).normalized;
        var lado = Vector3.Cross(Vector3.up, direcao).normalized;
        var abertura = lado * Random.Range(-0.35f, 0.35f) + Vector3.up * Random.Range(0.05f, 0.3f);
        var alcance = Vector3.Distance(inicio, mira) + _altura * 1.5f;
        var raioAcerto = (tamanho * 0.6f + alvo._altura * 0.35f) * FxArea(t);
        var fase = Random.Range(0f, 10f);
        var balanco = _altura * Random.Range(0.08f, 0.16f);
        var andado = 0f;
        var acertou = false;
        var pos = inicio;
        for (float k = 0f; andado < alcance && bolha != null && alvo != null && alvo.Vivo; k += Time.deltaTime)
        {
            andado += velocidade * Time.deltaTime;
            var p = Mathf.Clamp01(andado / Mathf.Max(0.01f, Vector3.Distance(inicio, mira)));
            // O leque abre no começo e fecha chegando no alvo; balança e sobe de leve o caminho todo.
            var desvio = abertura * (_altura * 1.2f * Mathf.Sin(p * Mathf.PI));
            var onda = lado * (Mathf.Sin(k * 5f + fase) * balanco) + Vector3.up * (Mathf.Sin(k * 3.3f + fase) * balanco * 0.6f + k * _altura * 0.05f);
            pos = inicio + direcao * andado + desvio + onda;
            bolha.transform.position = pos;
            // "Respira": estica de um lado e encolhe do outro.
            var r = Mathf.Sin(k * 9f + fase) * 0.08f;
            bolha.transform.localScale = new Vector3(escala.x * (1f + r), escala.y * (1f - r), escala.z);
            if (fracao > 0f && (alvo.Centro() - pos).sqrMagnitude < raioAcerto * raioAcerto) { acertou = true; break; }
            yield return null;
        }
        if (bolha != null) { _disparos.Remove(bolha); Destroy(bolha); }
        EstourarBolha(pos, tamanho, cor);
        if (!conta) yield break;
        if (acertou) Acertar(alvo, t, fracao);
        else if (fracao >= 0.99f) Errou(alvo);
    }

    /// <summary>Estouro da bolha: um anel que abre rápido e gotinhas voando.</summary>
    private static void EstourarBolha(Vector3 pos, float tamanho, Color cor)
    {
        var anel = EfeitosBatalha.PlacaSolta(TexturaBolha(), new Color(1f, 1f, 1f, 0.9f), pos, tamanho * 2f);
        EfeitosBatalha.AbrirESumirPlaca(anel, tamanho * 2f, tamanho * 3.4f, 0.15f);
        EfeitosBatalha.Emitir("Gotinhas", pos, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = Color.Lerp(cor, Color.white, 0.5f), Tamanho = tamanho * 0.22f, Vida = 0.35f, Velocidade = tamanho * 6f, Rajada = 10,
            Forma = ParticleSystemShapeType.Sphere, Raio = tamanho * 0.5f, Duracao = 0.05f, Gravidade = 0.8f
        });
    }

    private static Texture2D _texBolha;

    /// <summary>Transição suave de 0 (antes de <paramref name="de"/>) a 1 (depois de <paramref name="ate"/>).</summary>
    private static float Borda(float de, float ate, float x)
    {
        var t = Mathf.Clamp01((x - de) / Mathf.Max(0.0001f, ate - de));
        return t * t * (3f - 2f * t);
    }

    /// <summary>
    /// Bolha de sabão desenhada: miolo quase transparente, borda clara com reflexo de arco-íris e dois brilhos de luz.
    /// Branca, para tingir com a cor da técnica.
    /// </summary>
    private static Texture2D TexturaBolha()
    {
        if (_texBolha != null) return _texBolha;
        const int n = 128;
        _texBolha = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Bolha" };
        var brilho1 = new Vector2(-0.38f, 0.4f);
        var brilho2 = new Vector2(0.3f, -0.42f);
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var p = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f);
                var r = p.magnitude;
                if (r > 1f) { _texBolha.SetPixel(x, y, new Color(1f, 1f, 1f, 0f)); continue; }
                // Borda: mais forte perto da beira (como o filme de sabão visto de lado).
                var borda = Borda(0.55f, 0.93f, r) * (1f - Borda(0.93f, 1f, r));
                var alfa = 0.1f + borda * 0.8f;
                // Reflexo de arco-íris fraquinho na borda (muda com o ângulo).
                var ang = Mathf.Atan2(p.y, p.x) / (Mathf.PI * 2f) + 0.5f;
                var arco = Color.HSVToRGB(Mathf.Repeat(ang + r * 0.4f, 1f), 0.35f * borda, 1f);
                var c = Color.Lerp(Color.white, arco, 0.6f);
                // Brilhos de luz (janelinha grande em cima, pontinho embaixo).
                var b1 = 1f - Borda(0.06f, 0.2f, (p - brilho1).magnitude);
                var b2 = 1f - Borda(0.02f, 0.08f, (p - brilho2).magnitude);
                var b = Mathf.Max(b1, b2 * 0.8f);
                c = Color.Lerp(c, Color.white, b);
                alfa = Mathf.Max(alfa, b * 0.95f);
                _texBolha.SetPixel(x, y, new Color(c.r, c.g, c.b, alfa));
            }
        _texBolha.Apply();
        return _texBolha;
    }

    /// <summary>
    /// Um disparo que vai em linha reta (mirando onde o alvo vai estar, pela Esperteza). Acerta se encostar no alvo.
    /// </summary>
    private IEnumerator Voar(Tecnica t, CriaturaArena alvo, Vector3 inicio, float tamanho, float velocidade, Color cor, float fracao,
        float ondulacao = 0f, float desvioMira = 0f, float raioExtra = 0f, bool explosao = false, bool bolha = false)
    {
        if (alvo == null || !alvo.Vivo) yield break;
        GameObject bola;
        OlharCamera giroMagia = null;
        var fogo = !bolha && t.Atributo == DigimonAttribute.Fire; // bola de fogo: sem o círculo mágico
        if (bolha)
        {
            // Bolha: esfera translúcida com brilho suave.
            bola = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(bola.GetComponent<Collider>());
            bola.transform.position = inicio; // antes de prender as peças (senão elas ficam deslocadas)
            bola.transform.localScale = Vector3.one * tamanho;
            var r = bola.GetComponent<Renderer>();
            r.material = Formas.MaterialSemLuz(new Color(cor.r, cor.g, cor.b, 0.45f), null, true);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var halo = EfeitosBatalha.PlacaSolta(Formas.Brilho(), new Color(cor.r, cor.g, cor.b, 0.4f), inicio, tamanho * 2.2f);
            halo.transform.SetParent(bola.transform, true);
        }
        else
        {
            // Energia: miolo quase branco + brilho na cor do ataque (aditivos, "acesos").
            // A bola já nasce no ponto do disparo: as peças são presas nela mantendo a posição no mundo, e se a bola
            // estivesse na origem elas ficariam deslocadas pela distância da arena até a origem (fora da tela).
            bola = new GameObject();
            bola.transform.position = inicio;
            var brilho = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), new Color(cor.r, cor.g, cor.b, 0.95f), inicio, tamanho * 3f, aditivo: true);
            brilho.transform.SetParent(bola.transform, true);
            if (!fogo)
            {
                // Círculo mágico girando (energia). A bola de fogo não tem: ela é só fogo.
                var magia = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("magic_02"), new Color(cor.r, cor.g, cor.b, 0.85f), inicio, tamanho * 2.2f, aditivo: true);
                magia.transform.SetParent(bola.transform, true);
                giroMagia = magia.GetComponent<OlharCamera>();
            }
            var miolo = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_03"), EfeitosBatalha.FundoClaro ? EfeitosBatalha.Claro(cor, 1f) : new Color(1f, 1f, 1f, 0.95f), inicio, tamanho * 1.3f, aditivo: true);
            miolo.transform.SetParent(bola.transform, true);
        }
        bola.name = "Disparo_" + t.Nome;
        // Projétil pronto do elemento voando junto com a bola (fogo: o sol de fogo do Cartoon FX = bola de fogo).
        if (!bolha && t.Projetil != "nenhum") VfxBatalha.Tocar(t.Projetil ?? "projetil_" + t.Atributo, inicio, Quaternion.LookRotation(alvo.Centro() - inicio), tamanho * 2f, bola.transform, t.Cor);
        _disparos.Add(bola);
        if (fogo && t.Rastro > 0.001f)
        {
            // Rastro de fogo atrás da bola: amarelo perto dela, laranja/vermelho sumindo para trás.
            var rastroFogo = bola.AddComponent<TrailRenderer>();
            rastroFogo.time = 0.28f * Mathf.Clamp(t.RastroComprimento, 0.05f, 5f);
            rastroFogo.startWidth = tamanho * 1.5f * Mathf.Min(t.Rastro, 5f) * EfeitosBatalha.Escala;
            rastroFogo.endWidth = 0f;
            rastroFogo.minVertexDistance = 0.02f;
            rastroFogo.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaRastro(), false);
            var corRastro = t.Cor2 ?? cor; // segunda cor = cor do rastro
            var amarelo = Color.Lerp(corRastro, new Color(1f, 0.92f, 0.45f), t.Cor2.HasValue ? 0.3f : 0.6f);
            var vermelho = Color.Lerp(corRastro, new Color(0.85f, 0.15f, 0.05f), t.Cor2.HasValue ? 0.2f : 0.5f);
            rastroFogo.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(amarelo, 0f), new GradientColorKey(corRastro, 0.4f), new GradientColorKey(vermelho, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) }
            };
            rastroFogo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            rastroFogo.receiveShadows = false;
        }
        else if (!bolha && t.Atributo == DigimonAttribute.Wind && t.Rastro > 0.001f)
        {
            // Rastro de ar: faixa larga e bem transparente + miolo fino um pouco mais visível (Boom Bubble...).
            var corAr = t.Cor2 ?? Color.Lerp(cor, Color.white, 0.6f); // segunda cor = cor do rastro
            var largo = tamanho * 2.2f * Mathf.Min(t.Rastro, 5f) * EfeitosBatalha.Escala;
            var duracaoAr = 0.4f * Mathf.Clamp(t.RastroComprimento, 0.05f, 5f);
            for (var camada = 0; camada < 2; camada++)
            {
                var dono = camada == 0 ? bola : new GameObject("MioloAr");
                if (camada == 1) { dono.transform.SetParent(bola.transform, false); dono.transform.localPosition = Vector3.zero; }
                var ar = dono.AddComponent<TrailRenderer>();
                ar.time = camada == 0 ? duracaoAr : duracaoAr * 0.7f;
                ar.startWidth = camada == 0 ? largo : largo * 0.3f;
                ar.endWidth = camada == 0 ? largo * 0.4f : 0f;
                ar.minVertexDistance = 0.02f;
                ar.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaRastro(), false);
                var alfa = camada == 0 ? 0.22f : 0.45f;
                ar.colorGradient = new Gradient
                {
                    colorKeys = new[] { new GradientColorKey(corAr, 0f), new GradientColorKey(corAr, 1f) },
                    alphaKeys = new[] { new GradientAlphaKey(alfa, 0f), new GradientAlphaKey(alfa * 0.5f, 0.5f), new GradientAlphaKey(0f, 1f) }
                };
                ar.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                ar.receiveShadows = false;
            }
        }
        if (!bolha)
            EfeitosBatalha.Emitir("Rastro", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
            {
                Cor = cor, Tamanho = tamanho * 0.7f, Vida = 0.3f, Velocidade = tamanho * 0.5f, Taxa = 70f,
                Forma = ParticleSystemShapeType.Sphere, Raio = tamanho * 0.3f, Duracao = 3f, Ruido = tamanho * 0.5f,
                Textura = EfeitosBatalha.Tex("spark_04"), Giro = 200f
            }, bola.transform);

        bola.transform.position = inicio;
        var tempoVoo = Vector3.Distance(inicio, alvo.Centro()) / Mathf.Max(0.0001f, velocidade);
        var mira = alvo.Centro() + new Vector3(alvo._velocidade.x, 0f, alvo._velocidade.z) * tempoVoo * EspertezaLonge
                   + Random.insideUnitSphere * desvioMira;
        var pulso = bola.transform.localScale;
        var direcao = (mira - inicio).normalized;
        var lado = Vector3.Cross(Vector3.up, direcao).normalized;
        var alcance = Vector3.Distance(inicio, mira) + _altura;
        // Parábola (ajuste "Curva" da técnica): sobe e desce no caminho até a mira; 0 = reta.
        var distMira = Mathf.Max(0.01f, Vector3.Distance(inicio, mira));
        var alturaArco = Mathf.Clamp(t.Arco, 0f, 2f) * distMira;
        var raioAcerto = (tamanho * 0.5f + alvo._altura * 0.35f + raioExtra) * FxArea(t);
        var acertou = false;
        var andado = 0f;
        while (andado < alcance && alvo != null && alvo.Vivo && bola != null)
        {
            andado += velocidade * Time.deltaTime;
            var onda = ondulacao > 0f ? lado * Mathf.Sin(andado / Mathf.Max(0.0001f, ondulacao) * 1.5f) * ondulacao * 0.6f : Vector3.zero;
            var pArco = Mathf.Clamp01(andado / distMira);
            bola.transform.position = inicio + direcao * andado + onda + Vector3.up * (alturaArco * 4f * pArco * (1f - pArco));
            if (!bolha) bola.transform.localScale = pulso * (1f + Mathf.Sin(Time.time * 35f) * 0.12f); // energia pulsando
            if (giroMagia != null) giroMagia.giro += 540f * Time.deltaTime;
            var perto = alvo.Centro() - bola.transform.position;
            if (perto.sqrMagnitude < raioAcerto * raioAcerto) { acertou = true; break; }
            yield return null;
        }
        var fim = bola != null ? bola.transform.position : mira;
        if (bola != null) { _disparos.Remove(bola); Destroy(bola); }
        if (explosao)
        {
            Explosao(fim, _altura * 1.1f, cor);
            AnelNoChao(new Vector3(fim.x, transform.position.y, fim.z), _altura * 0.3f, Perto * 4f, 0.45f, cor);
        }
        if (acertou) Acertar(alvo, t, fracao);
        else if (fracao >= 0.99f) Errou(alvo);
    }

    // ------------------------------------------------------------ Linha / cone

    /// <summary>Feixe contínuo em linha reta (Supreme Cannon, Hand of Fate...). Acerta quem estiver na linha.</summary>
    private IEnumerator EstiloRaio(Tecnica t, Color cor)
    {
        if (t.Forma == "triangulo") { yield return EstiloTriangulo(t, cor); yield break; } // laser triangular (Tri-Beam)
        yield return EstiloRaioNormal(t, cor);
    }

    private IEnumerator EstiloRaioNormal(Tecnica t, Color cor)
    {
        var carga = EfeitosBatalha.Carga(transform, PontoDisparoLocal(), _altura * 0.35f * FxTam(t), cor, 0.45f * FxMultCarga(t));
        yield return FxCarga(t, 0.45f);
        if (carga != null) Destroy(carga);
        if (!Pronto()) yield break;
        var a = Boca();
        var mira = inimigo.Centro() + new Vector3(inimigo._velocidade.x, 0f, inimigo._velocidade.z) * 0.1f * EspertezaLonge;
        var dir = (mira - a).normalized;
        var b = mira + dir * _altura;
        var largura = _altura * (0.18f + 0.12f * Forca(t)) * FxTam(t);
        EfeitosBatalha.Linha("Raio", new[] { a, b }, largura, cor, 0.5f);
        EfeitosBatalha.Linha("RaioMiolo", new[] { a, b }, largura * 0.35f, t.Cor2 ?? new Color(1f, 1f, 1f, 0.95f), 0.5f);
        EfeitosBatalha.Emitir("RaioFaiscas", b, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = _altura * 0.12f, Vida = 0.4f, Velocidade = _altura * 2.5f, Taxa = 120f, Rajada = 15,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.1f, Duracao = 0.4f
        });
        yield return new WaitForSeconds(0.08f);
        if (InimigoVivo && DistanciaAoSegmento(inimigo.Centro(), a, b) <= (largura * 0.5f + inimigo._altura * 0.35f) * FxArea(t)) Acertar(inimigo, t, 1f);
        else Errou(inimigo);
        yield return new WaitForSeconds(0.35f);
    }

    /// <summary>Jato em cone (Blue Blaster, sopros de fogo, gelo, gás). Acerta quem estiver dentro do cone.</summary>
    private IEnumerator EstiloSopro(Tecnica t, Color cor)
    {
        yield return FxCarga(t, 0.25f);
        if (!Pronto()) yield break;
        // Ponto de saída (ajustes "Altura da saída" / "Saída à frente" da Vitrine, em alturas do Digimon).
        var origem = Boca() + Vector3.up * (_altura * t.SaidaAltura) + transform.forward * (_altura * t.SaidaFrente);
        var dir = inimigo.Centro() - origem;
        var multAlcance = Mathf.Clamp(t.Alcance, 0.2f, 4f);
        var alcance = Mathf.Max(dir.magnitude + _altura, Perto * 3f) * multAlcance;
        dir.Normalize();
        // Labaredas mais curtas que o original (0,8 x 0,8 = 0,64 do tempo), com o mesmo alcance.
        const float duracao = 0.64f;
        var vel = FxVel(t);
        var velocidade = alcance / (0.45f * duracao);
        // Sopro pronto do elemento (fogo: Cartoon FX), apontado para o alvo; com a cor da técnica (Blue Blaster: azul)
        // e a largura dela (coluna Escala do tecnicas.txt: 0,36 = jato bem mais fino, mesmo alcance).
        var largura = FxTam(t);
        // O fogo sai enquanto dura a animação do ataque especial (o efeito pronto fica em loop até ser parado),
        // vezes o ajuste "Duração do jato".
        var jorro = Mathf.Clamp(RestoDaAnimacao(0.65f * duracao), 0.25f, 0.65f * duracao) * Mathf.Clamp(t.Duracao, 0.2f, 5f);
        // Alcance maior = efeito mais comprido (a largura fica a mesma); velocidade maior = chamas mais rápidas.
        var fx = VfxBatalha.Tocar("sopro_" + t.Atributo, origem, Quaternion.LookRotation(dir), _altura * multAlcance, null, t.Cor,
            largura / multAlcance, vel / duracao);
        var particulasSopro = EfeitosBatalha.Emitir("Sopro", origem, Quaternion.LookRotation(dir), new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = _altura * 0.28f * largura, Vida = 0.45f * duracao / vel, Velocidade = velocidade * vel, Taxa = 180f / duracao,
            Forma = ParticleSystemShapeType.Cone, Angulo = 12f * largura, Raio = _altura * 0.05f * largura, Duracao = jorro,
            Crescer = true, Ruido = _altura * 0.25f * largura
        });
        // Som em loop só enquanto o jato está saindo (para junto com a partícula).
        var loopSopro = Sons.Loop(t.SomLoop, () => this != null && Vivo, fx != null ? fx : particulasSopro != null ? particulasSopro.gameObject : null);
        // Sem fumaça (ajuste da Vitrine): desliga a fumaça do efeito pronto.
        if (t.SemFumaca && fx != null)
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>(true))
                if (ps.name.IndexOf("Smoke", System.StringComparison.OrdinalIgnoreCase) >= 0) ps.gameObject.SetActive(false);
        // Cores do fim do jato e da fumaça (Cor2 / Cor3 da Vitrine): o efeito pronto de fogo termina em vermelho escuro/preto.
        if (t.Cor2.HasValue || t.Cor3.HasValue)
        {
            if (fx != null)
                foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
                {
                    var fumaca = ps.name.IndexOf("Smoke", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    if (fumaca) { if (t.Cor3.HasValue) PintarAoLongo(ps, t.Cor3.Value, 0f); }
                    else if (t.Cor2.HasValue) PintarAoLongo(ps, t.Cor2.Value, 0.35f);
                }
            if (t.Cor2.HasValue) PintarAoLongo(particulasSopro, t.Cor2.Value, 0.35f);
        }
        // Espessura na boca e na ponta (ajustes "Tamanho inicial" / "Tamanho final" da Vitrine).
        var ini = Mathf.Clamp(t.SoproInicio, 0.05f, 5f);
        var fim = Mathf.Clamp(t.SoproFim, 0.05f, 5f);
        if (!Mathf.Approximately(ini, 1f) || !Mathf.Approximately(fim, 1f))
        {
            EspessuraAoLongo(particulasSopro, ini, fim);
            if (fx != null)
                foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>()) EspessuraAoLongo(ps, ini, fim);
        }
        // Acertos durante o jato (ajuste "Quantidade"): o dano se divide entre eles.
        var n = FxQtd(t, 1);
        var primeiro = Mathf.Min(0.35f * duracao / vel, jorro * 0.7f);
        var passo = n > 1 ? Mathf.Max(0.05f, (jorro - primeiro) / (n - 1)) : 0f;
        var gasto = 0f;
        var acertou = false;
        for (var i = 0; i < n; i++)
        {
            var espera = i == 0 ? primeiro : passo;
            yield return new WaitForSeconds(espera);
            gasto += espera;
            if (!InimigoVivo || !Vivo) break;
            var paraAlvo = inimigo.Centro() - origem;
            var dentro = paraAlvo.magnitude <= alcance && Vector3.Angle(dir, paraAlvo) <= Mathf.Min(80f, 22f * FxArea(t));
            if (dentro) { Acertar(inimigo, t, 1f / n); acertou = true; }
        }
        if (!acertou) Errou(inimigo);
        if (jorro > gasto) yield return new WaitForSeconds(jorro - gasto);
        // Fim do jato: para de soltar fogo; o que já saiu termina de sumir sozinho.
        if (fx != null)
            foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
                ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        yield return new WaitForSeconds(0.2f);
    }

    /// <summary>
    /// Troca a cor das partículas a partir de <paramref name="aPartirDe"/> da vida (0 = a vida toda) por <paramref name="cor"/>,
    /// mantendo a transparência. Usado para o fim do sopro (que vinha preto) e a fumaça.
    /// </summary>
    private static void PintarAoLongo(ParticleSystem ps, Color cor, float aPartirDe)
    {
        if (ps == null) return;
        var col = ps.colorOverLifetime;
        Gradient g = null;
        if (col.enabled)
        {
            var atual = col.color;
            g = atual.mode == ParticleSystemGradientMode.Gradient ? atual.gradient
                : atual.mode == ParticleSystemGradientMode.TwoGradients ? atual.gradientMax : null;
        }
        var alfas = g != null ? g.alphaKeys : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) };
        var chaves = new System.Collections.Generic.List<GradientColorKey>();
        const int amostras = 6;
        for (var i = 0; i <= amostras; i++)
        {
            var x = i / (float)amostras;
            var original = g != null ? g.Evaluate(x) : Color.white;
            var peso = aPartirDe <= 0f ? 1f : Mathf.Clamp01((x - aPartirDe) / Mathf.Max(0.01f, 1f - aPartirDe));
            var c = Color.Lerp(original, cor, peso);
            chaves.Add(new GradientColorKey(new Color(c.r, c.g, c.b), x));
        }
        var novo = new Gradient();
        novo.SetKeys(chaves.ToArray(), alfas);
        col.enabled = true;
        col.color = new ParticleSystem.MinMaxGradient(novo);
        // A cor inicial escura (ex.: fumaça) também clareia para a cor nova.
        if (aPartirDe <= 0f) { var main = ps.main; main.startColor = Color.white; }
    }

    /// <summary>Multiplica o tamanho das partículas ao longo da vida: <paramref name="ini"/> ao nascer (na boca), <paramref name="fim"/> ao morrer (na ponta).</summary>
    private static void EspessuraAoLongo(ParticleSystem ps, float ini, float fim)
    {
        if (ps == null) return;
        var sol = ps.sizeOverLifetime;
        var original = sol.enabled ? sol.size : new ParticleSystem.MinMaxCurve(1f);
        var mult = original.curveMultiplier > 0f ? original.curveMultiplier : 1f;
        var curva = new AnimationCurve();
        const int amostras = 8;
        for (var i = 0; i <= amostras; i++)
        {
            var x = i / (float)amostras;
            float y;
            switch (original.mode)
            {
                case ParticleSystemCurveMode.Curve: y = original.curve.Evaluate(x) * mult; break;
                case ParticleSystemCurveMode.TwoCurves: y = (original.curveMin.Evaluate(x) + original.curveMax.Evaluate(x)) * 0.5f * mult; break;
                case ParticleSystemCurveMode.TwoConstants: y = (original.constantMin + original.constantMax) * 0.5f; break;
                default: y = original.constant; break;
            }
            curva.AddKey(x, y * Mathf.Lerp(ini, fim, x));
        }
        var maior = 0f;
        foreach (var k in curva.keys) maior = Mathf.Max(maior, k.value);
        if (maior <= 0f) return;
        // A curva vai de 0 a 1 vezes o multiplicador (o Unity pede curvas normalizadas para tamanho).
        var normal = new AnimationCurve();
        foreach (var k in curva.keys) normal.AddKey(k.time, k.value / maior);
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(maior, normal);
    }

    /// <summary>
    /// Quanto falta para acabar a animação que o Digimon está fazendo agora (o ataque especial).
    /// Sem animação (ou em loop), devolve <paramref name="padrao"/>; se ela já acabou (voltou ao idle), 0.
    /// </summary>
    private float RestoDaAnimacao(float padrao)
    {
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null) return padrao;
        var st = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        if (st.fullPathHash == _estadoBase) return 0f;
        if (st.loop || st.length <= 0.01f) return padrao;
        var velocidade = Mathf.Max(0.01f, Mathf.Abs(animator.speed));
        return (1f - Mathf.Clamp01(st.normalizedTime)) * st.length / velocidade;
    }

    /// <summary>Descarga elétrica em zigue-zague (Super Shocker, ataques de trovão).</summary>
    private IEnumerator EstiloRelampago(Tecnica t, Color cor)
    {
        EfeitosBatalha.Emitir("Estalos", Centro(), Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = _altura * 0.08f, Vida = 0.2f, Velocidade = _altura * 1.5f, Taxa = 120f,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.55f, Duracao = 0.35f * FxMultCarga(t), Ruido = _altura
        });
        yield return FxCarga(t, 0.35f);
        if (!Pronto()) yield break;
        var alvoPonto = inimigo.Centro();
        for (var i = 0; i < FxQtd(t, 2); i++)
        {
            var pontos = Ziguezague(Boca(), alvoPonto, 9, _altura * 0.28f);
            EfeitosBatalha.Linha("Relampago", pontos, _altura * 0.1f * FxTam(t), cor, 0.22f);
            EfeitosBatalha.Linha("RelampagoMiolo", pontos, _altura * 0.035f * FxTam(t), t.Cor2 ?? Color.white, 0.22f);
            yield return new WaitForSeconds(0.07f);
        }
        VfxBatalha.Tocar("relampago", alvoPonto, Quaternion.identity, _altura);
        if (InimigoVivo && Vector3.Distance(inimigo.Centro(), alvoPonto) <= Perto * 1.2f * FxArea(t)) Acertar(inimigo, t, 1f);
        else Errou(inimigo);
        yield return new WaitForSeconds(0.25f);
    }

    // ------------------------------------------------------------ Área

    /// <summary>Coisas caindo do céu na área do alvo (meteoros, flechas, estrelas). Avisa no chão antes.</summary>
    private IEnumerator EstiloChuva(Tecnica t, Color cor)
    {
        EfeitosBatalha.Aura(transform, _altura, cor);
        if (!InimigoVivo) yield break;
        var centro = Chao(inimigo.transform.position + new Vector3(inimigo._velocidade.x, 0f, inimigo._velocidade.z) * 0.5f * EspertezaLonge);
        var raio = Perto * 1.6f * FxArea(t);
        AnelNoChao(centro, raio * 2f, raio * 2f, 0.8f, new Color(1f, 0.3f, 0.2f, 0.8f)); // aviso
        yield return FxCarga(t, 0.6f);
        var n = FxQtd(t, 6);
        for (var i = 0; i < n && Vivo; i++)
        {
            var destino = centro + Random.insideUnitSphere.Plano() * raio;
            EfeitosBatalha.Rodar(Cair(t, destino, cor, 1.32f / n));
            yield return new WaitForSeconds(0.1f);
        }
        yield return new WaitForSeconds(0.4f);
    }

    private IEnumerator Cair(Tecnica t, Vector3 destino, Color cor, float fracao)
    {
        var tamanho = _altura * 0.18f * FxTam(t);
        var inicio = destino + Vector3.up * _altura * 5f + transform.forward * _altura;
        var meteoro = EfeitosBatalha.PlacaSolta(Formas.Brilho(), Color.Lerp(cor, Color.white, 0.4f), inicio, tamanho * 2f);
        EfeitosBatalha.Emitir("Cauda", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = tamanho, Vida = 0.25f, Velocidade = 0f, Taxa = 80f,
            Forma = ParticleSystemShapeType.Sphere, Raio = tamanho * 0.2f, Duracao = 2f
        }, meteoro.transform);
        var duracao = 0.35f / FxVel(t);
        for (float k = 0; k < duracao && meteoro != null; k += Time.deltaTime)
        {
            meteoro.transform.position = Vector3.Lerp(inicio, destino, k / duracao);
            yield return null;
        }
        if (meteoro != null) Destroy(meteoro);
        Explosao(destino + Vector3.up * tamanho * 0.5f, _altura * 0.5f, cor);
        if (this != null && InimigoVivo && Dentro(inimigo, destino, Perto * 0.9f * Mathf.Max(FxTam(t), 0.5f))) Acertar(inimigo, t, fracao);
    }

    /// <summary>Redemoinho que vai até o alvo, curvando um pouco atrás dele (forma=funil: tornado em volta do próprio Digimon).</summary>
    private IEnumerator EstiloTornado(Tecnica t, Color cor)
    {
        if (t.Forma == "funil") { yield return EstiloTornadoGiro(t, cor); yield break; }
        yield return FxCarga(t, 0.3f);
        if (!Pronto()) yield break;
        var tornado = new GameObject("Tornado_" + t.Nome);
        _disparos.Add(tornado);
        tornado.transform.position = Chao(transform.position + transform.forward * Perto);
        EfeitosBatalha.Emitir("Tornado", tornado.transform.position, Quaternion.Euler(-90f, 0f, 0f), new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = _altura * 0.3f * FxTam(t), Vida = 0.6f, Velocidade = _altura * 2.2f * FxTam(t), Taxa = 140f,
            Forma = ParticleSystemShapeType.Cone, Angulo = 25f, Raio = _altura * 0.25f * FxTam(t), Duracao = 2.4f, Ruido = _altura * 0.6f, Crescer = true
        }, tornado.transform);
        var velocidade = Perto * 4.5f * FxVel(t);
        var acertou = false;
        for (float k = 0; k < 2.5f && InimigoVivo && tornado != null; k += Time.deltaTime)
        {
            var para = Chao(inimigo.transform.position) - tornado.transform.position;
            para.y = 0;
            var dir = Vector3.RotateTowards(transform.forward, para.normalized, 1f, 0f);
            tornado.transform.position += (k < 0.1f ? dir : para.normalized * 0.6f + dir * 0.4f).normalized * velocidade * Time.deltaTime;
            if (Dentro(inimigo, tornado.transform.position, _altura * 0.45f * FxArea(t))) { acertou = true; break; }
            yield return null;
        }
        if (tornado != null) { _disparos.Remove(tornado); Destroy(tornado, 0.6f); }
        if (acertou) Acertar(inimigo, t, 1f); else Errou(inimigo);
        yield return new WaitForSeconds(0.2f);
    }

    /// <summary>Girando no tornado: a FixedUpdate não vira ele para o inimigo (senão ele não gira).</summary>
    private bool _girandoNoTornado;

    /// <summary>
    /// Tornado em volta do Digimon (Terrier Tornado): o funil verde nasce em volta dele enquanto ele gira no lugar;
    /// depois ele avança rápido até o inimigo girando dentro do tornado e acerta ao colidir. Medidas (Vitrine):
    /// Altura do tornado (AlturaFx), Largura (Diametro), Largura embaixo/em cima (DiametroInicio/Fim), Giro (GiroFx),
    /// Opacidade, Velocidade (da investida), Tempo de preparação (girando no lugar), Área (distância do acerto).
    /// </summary>
    private IEnumerator EstiloTornadoGiro(Tecnica t, Color cor)
    {
        if (!Pronto()) yield break;
        var cor2 = t.Cor2 ?? Color.Lerp(cor, Color.white, 0.45f);
        var altura = _altura * 1.35f * t.AlturaFx * FxTam(t);
        var largura = _altura * t.Diametro * FxTam(t);
        var raioBase = largura * 0.45f * t.DiametroInicio;
        var raioTopo = largura * 0.75f * t.DiametroFim;
        var giro = Mathf.Max(0f, t.GiroFx);

        var tornado = new GameObject("Tornado_" + t.Nome);
        _disparos.Add(tornado);
        tornado.transform.position = Chao(transform.position);
        var funil = tornado.AddComponent<FunilTornado>();
        // Sem o miolo escuro: dá para ver o Digimon girando lá dentro.
        funil.Montar(cor, cor2, altura, raioBase, raioTopo, false, t.Opacidade, giro);
        EfeitosBatalha.Emitir("PoeiraTornado", tornado.transform.position, Quaternion.Euler(-90f, 0f, 0f), new EfeitosBatalha.Particulas
        {
            Cor = new Color(cor.r * 0.7f, cor.g * 0.7f, cor.b * 0.6f, 0.7f), Tamanho = largura * 0.35f, Vida = 0.6f, Velocidade = largura * 0.6f, Taxa = 50f,
            Forma = ParticleSystemShapeType.Circle, Raio = raioBase * 1.2f, Duracao = 10f, Gravidade = -0.05f, Textura = EfeitosBatalha.Tex("smoke_05"), Giro = 120f
        }, tornado.transform);
        EfeitosBatalha.Emitir("DetritosTornado", tornado.transform.position, Quaternion.Euler(-90f, 0f, 0f), new EfeitosBatalha.Particulas
        {
            Cor = Color.Lerp(cor, Color.white, 0.3f), Tamanho = largura * 0.05f, Vida = 0.7f, Velocidade = altura * 1.2f, Taxa = 50f,
            Forma = ParticleSystemShapeType.Cone, Angulo = 25f, Raio = raioBase, Duracao = 10f, Ruido = largura * 0.6f, Giro = 400f
        }, tornado.transform);

        var graus = 1440f * Mathf.Max(0.2f, giro); // giro do Digimon (graus/s)
        void Girar()
        {
            transform.Rotate(0f, graus * Time.deltaTime, 0f, Space.World);
            if (tornado != null) tornado.transform.position = Chao(transform.position); // o tornado vai com ele
        }

        _girandoNoTornado = true;
        try
        {
            // 1) Gira no lugar enquanto o tornado cresce em volta.
            var carga = Mathf.Max(0.15f, 0.45f * FxMultCarga(t));
            for (float k = 0f; k < carga && Vivo && _estado == Estado.Agindo; k += Time.deltaTime) { Girar(); yield return null; }
            if (!Pronto()) yield break;

            // 2) Avança girando até o inimigo, mais rápido que a investida, e acerta ao colidir.
            var dir = (inimigo.transform.position - transform.position).Plano();
            var distancia = dir.magnitude + Perto * 0.6f;
            dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : transform.forward;
            EfeitosBatalha.Poeira(transform.position, _altura * 0.7f);
            var velocidade = Perto * 18f * FxVel(t);
            var acertou = false;
            for (var andado = 0f; andado < distancia && Vivo && _estado == Estado.Agindo; andado += velocidade * Time.deltaTime)
            {
                MoverPara(transform.position + dir * velocidade * Time.deltaTime);
                Girar();
                if (!acertou && InimigoVivo && DistanciaAte(inimigo) <= Perto * 0.9f * FxArea(t))
                {
                    acertou = true;
                    EfeitosBatalha.Impacto(inimigo.Centro(), _altura * 0.6f, cor, true);
                    Acertar(inimigo, t, 1f);
                    break; // bateu: para ali (o recuo leva ele de volta)
                }
                yield return null;
            }
            if (!acertou) Errou(inimigo);

            // 3) Ainda gira um instante enquanto o tornado se desfaz.
            for (float k = 0f; k < 0.2f && Vivo; k += Time.deltaTime) { Girar(); yield return null; }
        }
        finally
        {
            _girandoNoTornado = false;
            if (tornado != null)
            {
                _disparos.Remove(tornado);
                foreach (var ps in tornado.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                funil.Sumir(0.45f);
            }
            if (InimigoVivo)
            {
                var encarar = (inimigo.transform.position - transform.position).Plano();
                if (encarar.sqrMagnitude > 1e-6f) transform.rotation = Quaternion.LookRotation(encarar); // volta a encarar o inimigo
            }
        }
    }

    /// <summary>Coluna que explode do chão embaixo do alvo (luz, fogo, trevas, gelo). Avisa no chão antes.</summary>
    private IEnumerator EstiloPilar(Tecnica t, Color cor)
    {
        EfeitosBatalha.Aura(transform, _altura, cor);
        if (!InimigoVivo) yield break;
        var centro = Chao(inimigo.transform.position + new Vector3(inimigo._velocidade.x, 0f, inimigo._velocidade.z) * 0.4f * EspertezaLonge);
        var raio = Perto * 1.1f * FxArea(t);
        AnelNoChao(centro, raio * 2f, raio * 1.6f, 0.55f, cor);
        yield return FxCarga(t, 0.55f);
        if (!Vivo) yield break;
        var topo = centro + Vector3.up * _altura * 5f * FxTam(t);
        EfeitosBatalha.Linha("Pilar", new[] { centro, topo }, raio * 1.6f, cor, 0.6f);
        EfeitosBatalha.Linha("PilarMiolo", new[] { centro, topo }, raio * 0.6f, new Color(1f, 1f, 1f, 0.9f), 0.6f);
        EfeitosBatalha.Emitir("PilarSubindo", centro, Quaternion.Euler(-90f, 0f, 0f), new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = _altura * 0.3f, Vida = 0.6f, Velocidade = _altura * 7f, Taxa = 240f, Rajada = 30,
            Forma = ParticleSystemShapeType.Cone, Angulo = 6f, Raio = raio * 0.6f, Duracao = 0.5f
        });
        AnelNoChao(centro, raio, raio * 3f, 0.4f, cor);
        VfxBatalha.Tocar("pilar", centro, Quaternion.identity, raio * 2f);
        if (InimigoVivo && Dentro(inimigo, centro, raio)) Acertar(inimigo, t, 1f); else Errou(inimigo);
        yield return new WaitForSeconds(0.4f);
    }

    /// <summary>Onda de choque que se espalha pelo chão a partir do Digimon (rugidos, ondas sonoras, energia).</summary>
    private IEnumerator EstiloOnda(Tecnica t, Color cor)
    {
        yield return FxCarga(t, 0.25f);
        if (!Pronto()) yield break;
        var centro = Chao(transform.position);
        var distancia = DistanciaAte(inimigo);
        var alcance = Mathf.Max(distancia + Perto, Perto * 3f) * FxArea(t);
        var duracao = 0.45f / FxVel(t);
        for (var i = 0; i < FxQtd(t, 3); i++) AnelNoChao(centro, _altura * 0.3f, alcance * 2f, duracao + i * 0.1f, cor);
        EfeitosBatalha.Emitir("Onda", centro + Vector3.up * _altura * 0.15f, Quaternion.Euler(90f, 0f, 0f), new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = _altura * 0.15f * FxTam(t), Vida = duracao, Velocidade = alcance / duracao, Rajada = 60,
            Forma = ParticleSystemShapeType.Circle, Raio = _altura * 0.2f, Duracao = 0.1f
        });
        yield return new WaitForSeconds(duracao * Mathf.Clamp01(distancia / alcance));
        if (InimigoVivo && inimigo._estado != Estado.Esquivando && DistanciaAte(inimigo) <= alcance) Acertar(inimigo, t, 1f);
        else Errou(inimigo);
        yield return new WaitForSeconds(0.25f);
    }

    // ------------------------------------------------------------ De perto

    /// <summary>Soco, chute, cabeçada, mordida: o bote com impacto forte.</summary>
    private IEnumerator EstiloGolpe(Tecnica t, Color cor)
    {
        if (t.Forma == "uppercut") { yield return EstiloUppercut(t, cor); yield break; } // soco subindo com fogo nas mãos (Bunny Pummel)
        if (t.Forma == "soco") { yield return EstiloSoco(t, cor); yield break; } // socos com rastro e onda de choque (CriaturaArena.Cortes.cs)
        yield return EstiloGolpeNormal(t, cor);
    }

    private IEnumerator EstiloGolpeNormal(Tecnica t, Color cor)
    {
        yield return Investida(0.3f * FxMultCarga(t), 0.8f);
        if (!Pronto()) yield break;
        if (DistanciaAte(inimigo) <= Perto * 1.5f * FxArea(t))
        {
            EfeitosBatalha.Impacto(inimigo.Centro(), _altura * 0.6f * FxTam(t), cor, true);
            Acertar(inimigo, t, 1f);
        }
        else Errou(inimigo);
    }

    /// <summary>Garra, espada, lâmina: traços de lâmina animados (X, diagonal, vertical): CriaturaArena.Cortes.cs.</summary>
    private IEnumerator EstiloCorte(Tecnica t, Color cor) => EstiloCorteNovo(t, cor);

    /// <summary>O corpo todo avança atravessando o alvo (chifradas, broca giratória).</summary>
    private IEnumerator EstiloInvestida(Tecnica t, Color cor)
    {
        if (t.Forma == "voadora") { yield return EstiloChuteVoador(t, cor); _duracaoRecuo = 0.05f; yield break; } // chute voador pegando fogo (CriaturaArena.Voadora.cs)
        EfeitosBatalha.Emitir("Impulso", transform.position, Quaternion.Euler(-90f, 0f, 0f), new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = _altura * 0.15f, Vida = 0.35f, Velocidade = _altura * 1.5f, Taxa = 90f,
            Forma = ParticleSystemShapeType.Circle, Raio = _altura * 0.5f, Duracao = 0.3f
        });
        yield return FxCarga(t, 0.3f);
        if (!Pronto()) yield break;
        var dir = inimigo.transform.position - transform.position;
        dir.y = 0;
        var distancia = dir.magnitude + Perto * 1.2f;
        dir = dir.sqrMagnitude > 1e-8f ? dir.normalized : transform.forward;
        EfeitosBatalha.Emitir("Rastro", Centro(), Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = _altura * 0.35f * FxTam(t), Vida = 0.3f, Velocidade = _altura * 0.3f, Taxa = 160f,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.3f, Duracao = 0.4f
        }, transform);
        EfeitosBatalha.Poeira(transform.position, _altura * 0.7f);
        var velocidade = Perto * 14f * FxVel(t);
        var acertou = false;
        for (var andado = 0f; andado < distancia && Vivo && _estado == Estado.Agindo; andado += velocidade * Time.deltaTime)
        {
            MoverPara(transform.position + dir * velocidade * Time.deltaTime);
            if (!acertou && InimigoVivo && DistanciaAte(inimigo) <= Perto * 0.9f * FxArea(t)) { acertou = true; Acertar(inimigo, t, 1f); }
            yield return null;
        }
        if (!acertou) Errou(inimigo);
    }

    /// <summary>Bate no chão: o chão treme em volta (quem estiver esquivando no alto escapa).</summary>
    private IEnumerator EstiloTremor(Tecnica t, Color cor)
    {
        yield return FxCarga(t, 0.35f);
        if (!Pronto()) yield break;
        var centro = Chao(transform.position + transform.forward * Perto * 0.6f);
        var raio = Perto * 4.5f * FxArea(t);
        AnelNoChao(centro, _altura * 0.3f, raio * 2f, 0.4f, cor);
        AnelNoChao(centro, _altura * 0.3f, raio * 1.4f, 0.3f, new Color(0.75f, 0.6f, 0.4f, 0.9f));
        EfeitosBatalha.Emitir("Pedras", centro, Quaternion.Euler(-90f, 0f, 0f), new EfeitosBatalha.Particulas
        {
            Cor = t.Cor2 ?? new Color(0.6f, 0.45f, 0.3f), Tamanho = _altura * 0.14f, Vida = 0.8f, Velocidade = _altura * 3f, Rajada = 40,
            Forma = ParticleSystemShapeType.Cone, Angulo = 40f, Raio = raio * 0.4f, Duracao = 0.1f, Gravidade = 1.5f
        });
        EfeitosBatalha.Poeira(centro, raio * 0.6f);
        VfxBatalha.Tocar("tremor", centro, Quaternion.identity, raio);
        yield return new WaitForSeconds(0.12f);
        if (InimigoVivo && inimigo._estado != Estado.Esquivando && Dentro(inimigo, centro, raio)) Acertar(inimigo, t, 1f);
        else Errou(inimigo);
        yield return new WaitForSeconds(0.25f);
    }

    /// <summary>
    /// Espinhos/agulhas disparados de todo o corpo para todos os lados (Needle Spray do Togemon): chega perto, se
    /// encolhe um instante e solta duas ondas de agulhas em volta. Acerta quem estiver no raio (metade do dano por onda).
    /// </summary>
    private IEnumerator EstiloEspinhos(Tecnica t, Color cor)
    {
        yield return Investida(0.3f, 0.6f);
        if (!Pronto()) yield break;
        // Tremidinha antes de soltar (o corpo "arrepia").
        var corAgulha = Color.Lerp(cor, new Color(1f, 0.95f, 0.7f), 0.55f);
        EfeitosBatalha.Emitir("Arrepio", Centro(), Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = corAgulha, Tamanho = _altura * 0.05f, Vida = 0.25f, Velocidade = _altura * 0.4f, Taxa = 80f,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.45f, Duracao = 0.2f * FxMultCarga(t), Ruido = 0.5f
        }, transform);
        yield return FxCarga(t, 0.2f);

        var raio = Mathf.Max(Perto * 2.2f, _altura * 1.4f) * FxArea(t);
        var acertou = false;
        var ondas = FxQtd(t, 2);
        for (var onda = 0; onda < ondas && Pronto(); onda++)
        {
            var centro = Centro();
            // Agulhas finas e esticadas saindo em círculo na altura do corpo + algumas para cima e em diagonal.
            EfeitosBatalha.Emitir("Agulhas", centro, Quaternion.Euler(90f, 0f, 0f), new EfeitosBatalha.Particulas
            {
                Cor = corAgulha, Tamanho = _altura * 0.05f * FxTam(t), Vida = 0.35f, Velocidade = raio / 0.3f, Rajada = 70,
                Forma = ParticleSystemShapeType.Circle, Raio = _altura * 0.3f, Duracao = 0.05f, Esticar = 0.06f
            });
            EfeitosBatalha.Emitir("AgulhasAlto", centro, Quaternion.identity, new EfeitosBatalha.Particulas
            {
                Cor = corAgulha, Tamanho = _altura * 0.045f * FxTam(t), Vida = 0.3f, Velocidade = raio / 0.35f, Rajada = 40,
                Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.35f, Duracao = 0.05f, Esticar = 0.06f, Gravidade = 0.5f
            });
            AnelNoChao(Chao(transform.position), _altura * 0.3f, raio * 2f, 0.3f, new Color(cor.r, cor.g, cor.b, 0.7f));
            yield return new WaitForSeconds(0.08f);
            if (InimigoVivo && inimigo._estado != Estado.Esquivando && Dentro(inimigo, Chao(transform.position), raio))
            {
                acertou = true;
                EfeitosBatalha.Impacto(inimigo.Centro(), _altura * 0.35f * FxTam(t), corAgulha, onda == ondas - 1);
                Acertar(inimigo, t, 1f / ondas);
            }
            yield return new WaitForSeconds(0.22f);
        }
        if (!acertou) Errou(inimigo);
    }

    // ------------------------------------------------------------ Garras (vários cortes paralelos cruzando)

    /// <summary>
    /// Garras (Wolf Claw...): avança e rasga com 4 garras paralelas e curvas; o segundo golpe cruza o primeiro em X.
    /// Cada garra tem miolo brilhante (Cor) e borda escura (Cor2; padrão = a cor escurecida). Quantidade = golpes.
    /// </summary>
    private IEnumerator EstiloGarras(Tecnica t, Color cor)
    {
        yield return Investida(0.25f * FxMultCarga(t), 0.85f);
        if (!Pronto()) yield break;
        var golpes = FxQtd(t, 2);
        var borda = t.Cor2 ?? Color.Lerp(cor, Color.black, 0.55f);
        var acertou = false;
        for (var g = 0; g < golpes && Pronto(); g++)
        {
            // Plano virado para a câmera (de lado as garras sumiriam).
            var cam = Camera.main;
            var direita = cam != null ? cam.transform.right : transform.right;
            var cima = cam != null ? cam.transform.up : Vector3.up;
            var paraCamera = cam != null ? (cam.transform.position - inimigo.Centro()).normalized : -transform.forward;
            var centro = inimigo.Centro() + paraCamera * (inimigo._altura * 0.3f);
            // Golpes alternados: de cima-esquerda para baixo-direita e depois o contrário (formam um X).
            var angulo = (g % 2 == 0 ? -1f : 1f) * Random.Range(32f, 42f);
            var dir = Quaternion.AngleAxis(angulo, paraCamera) * -cima;
            var lado = Vector3.Cross(dir, paraCamera).normalized;
            var comprimento = _altura * 1.1f * FxTam(t);
            // Não deixa as garras entrarem no chão (o chão cortava a parte de baixo).
            var minimo = transform.position.y + comprimento * 0.55f;
            if (centro.y < minimo) centro.y = minimo;
            var largura = _altura * 0.11f * FxTam(t) * EfeitosBatalha.Escala;
            const int garras = 4;
            for (var k = 0; k < garras; k++)
            {
                var desvio = (k - (garras - 1) * 0.5f) * comprimento * 0.13f;
                EfeitosBatalha.Rodar(RiscarGarra(centro + lado * desvio + dir * (comprimento * 0.05f * k), dir, lado, comprimento, largura, cor, borda, k * 0.018f));
            }
            EfeitosBatalha.Emitir("PedacosGarra", centro, Quaternion.identity, new EfeitosBatalha.Particulas
            {
                Cor = cor, Tamanho = _altura * 0.07f * FxTam(t), Vida = 0.5f, Velocidade = _altura * 2.2f, Rajada = 16,
                Forma = ParticleSystemShapeType.Sphere, Raio = comprimento * 0.3f, Duracao = 0.05f, Gravidade = 0.3f, Esticar = 0.04f
            });
            yield return new WaitForSeconds(0.06f);
            if (InimigoVivo && DistanciaAte(inimigo) <= Perto * 1.5f * FxArea(t))
            {
                EfeitosBatalha.Impacto(inimigo.Centro(), _altura * 0.45f * FxTam(t), cor, g == golpes - 1);
                Acertar(inimigo, t, 1f / golpes);
                acertou = true;
            }
            yield return new WaitForSeconds(0.12f);
        }
        if (!acertou) Errou(inimigo);
    }

    /// <summary>Uma garra: risca rápido uma curva fina nas pontas e grossa no meio (borda escura + miolo claro) e some.</summary>
    private static IEnumerator RiscarGarra(Vector3 meio, Vector3 dir, Vector3 lado, float comprimento, float largura, Color cor, Color borda, float atraso)
    {
        if (atraso > 0f) yield return new WaitForSeconds(atraso);
        const int pontos = 14;
        var curva = new Vector3[pontos];
        for (var i = 0; i < pontos; i++)
        {
            var s = i / (pontos - 1f);
            // Arco: barriga para o lado, como o golpe de uma pata.
            curva[i] = meio + dir * ((s - 0.5f) * comprimento) + lado * (Mathf.Sin(s * Mathf.PI) * comprimento * 0.12f);
        }
        var fino = new AnimationCurve(new Keyframe(0f, 0.05f), new Keyframe(0.45f, 1f), new Keyframe(1f, 0f));
        var fora = CriarTraco("GarraBorda", largura * 2.3f, borda, fino, EfeitosBatalha.MaterialDe(TexturaBordaFirme(), false), 0);
        var dentro = CriarTraco("GarraMiolo", largura, cor, fino, EfeitosBatalha.MaterialDe(TexturaRastro(), true), 1);
        // Risca do começo ao fim.
        const float riscar = 0.07f;
        for (float k = 0f; k < riscar; k += Time.deltaTime)
        {
            var n = Mathf.Clamp(Mathf.CeilToInt(k / riscar * pontos), 2, pontos);
            foreach (var l in new[] { fora, dentro })
            {
                if (l == null) continue;
                l.positionCount = n;
                for (var i = 0; i < n; i++) l.SetPosition(i, curva[i]);
            }
            yield return null;
        }
        foreach (var l in new[] { fora, dentro })
            if (l != null) { l.positionCount = pontos; l.SetPositions(curva); }
        yield return new WaitForSeconds(0.08f);
        // Some engrossando um pouco.
        const float sumir = 0.28f;
        for (float k = 0f; k < sumir; k += Time.deltaTime)
        {
            var p = k / sumir;
            if (fora != null) { var c = borda; c.a *= 1f - p; fora.startColor = fora.endColor = c; fora.widthMultiplier = largura * 2.3f * (1f + p * 0.3f); }
            if (dentro != null) { var c = cor; c.a *= 1f - p; dentro.startColor = dentro.endColor = c; dentro.widthMultiplier = largura * (1f + p * 0.3f); }
            yield return null;
        }
        if (fora != null) Destroy(fora.gameObject);
        if (dentro != null) Destroy(dentro.gameObject);
    }

    private static Texture2D _texBordaFirme;

    /// <summary>Faixa cheia com a borda bem curtinha (contorno escuro das garras, sem ficar borrado).</summary>
    private static Texture2D TexturaBordaFirme()
    {
        if (_texBordaFirme != null) return _texBordaFirme;
        const int alto = 32;
        _texBordaFirme = new Texture2D(4, alto, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "BordaFirme" };
        for (var y = 0; y < alto; y++)
        {
            var v = Mathf.Abs(y / (alto - 1f) * 2f - 1f);
            var a = 1f - Borda(0.78f, 1f, v);
            for (var x = 0; x < 4; x++) _texBordaFirme.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        _texBordaFirme.Apply();
        return _texBordaFirme;
    }

    private static LineRenderer CriarTraco(string nome, float largura, Color cor, AnimationCurve forma, Material material, int ordem)
    {
        var l = new GameObject("Linha_" + nome).AddComponent<LineRenderer>();
        l.sharedMaterial = material;
        l.positionCount = 0;
        l.widthCurve = forma;
        l.widthMultiplier = largura;
        l.numCapVertices = 2;
        l.startColor = l.endColor = cor;
        l.alignment = LineAlignment.View;
        l.sortingOrder = ordem;
        l.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        l.receiveShadows = false;
        return l;
    }

    // ------------------------------------------------------------ Congelante (raio de frio que congela)

    /// <summary>
    /// Raio congelante (Metal Wolf Claw): névoa gelada na boca, raio azul-gelo com flocos correndo por ele e, se
    /// acertar, cristais de gelo brotam do chão em volta do alvo e estilhaçam. Cor = raio; Cor2 = gelo.
    /// </summary>
    private IEnumerator EstiloCongelante(Tecnica t, Color cor)
    {
        var corGelo = t.Cor2 ?? Color.Lerp(cor, new Color(0.85f, 0.97f, 1f), 0.5f);
        var neblina = new Color(0.85f, 0.95f, 1f, 0.5f);
        EfeitosBatalha.Emitir("NevoaGelo", Boca(), Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = neblina, Tamanho = _altura * 0.12f * FxTam(t), Vida = 0.5f, Velocidade = -_altura * 0.6f, Taxa = 60f,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.35f, Duracao = 0.45f * FxMultCarga(t), Crescer = false,
            Textura = EfeitosBatalha.Tex("poeira_atlas"), Atlas = 3, Fumaca = true, Giro = 40f
        }, transform);
        var carga = EfeitosBatalha.Carga(transform, PontoDisparoLocal(), _altura * 0.3f * FxTam(t), cor, 0.45f * FxMultCarga(t));
        yield return FxCarga(t, 0.45f);
        if (carga != null) Destroy(carga);
        if (!Pronto()) yield break;
        var a = Boca();
        var mira = inimigo.Centro() + new Vector3(inimigo._velocidade.x, 0f, inimigo._velocidade.z) * 0.1f * EspertezaLonge;
        var dir = (mira - a).normalized;
        var b = mira + dir * _altura;
        var largura = _altura * (0.34f + 0.14f * Forca(t)) * FxTam(t);
        EfeitosBatalha.Linha("RaioGelo", new[] { a, b }, largura, new Color(cor.r, cor.g, cor.b, 0.85f), 0.6f);
        EfeitosBatalha.Linha("RaioGeloMiolo", new[] { a, b }, largura * 0.35f, new Color(1f, 1f, 1f, 0.95f), 0.6f);
        // Flocos e cristaizinhos correndo pelo raio.
        var distancia = Vector3.Distance(a, b);
        EfeitosBatalha.Emitir("FlocosRaio", a, Quaternion.LookRotation(dir), new EfeitosBatalha.Particulas
        {
            Cor = Color.Lerp(corGelo, Color.white, 0.4f), Tamanho = largura * 0.35f, Vida = 0.3f, Velocidade = distancia / 0.3f, Taxa = 160f,
            Forma = ParticleSystemShapeType.Cone, Angulo = 3f, Raio = largura * 0.4f, Duracao = 0.45f, Ruido = largura * 0.6f,
            Textura = EfeitosBatalha.Tex("star_06"), Giro = 300f
        });
        yield return new WaitForSeconds(0.08f);
        if (InimigoVivo && DistanciaAoSegmento(inimigo.Centro(), a, b) <= (largura * 0.5f + inimigo._altura * 0.35f) * FxArea(t))
        {
            Acertar(inimigo, t, 1f);
            EfeitosBatalha.Rodar(Congelar(inimigo.transform.position, inimigo._altura, corGelo, FxTam(t)));
        }
        else Errou(inimigo);
        yield return new WaitForSeconds(0.4f);
    }

    /// <summary>Cristais de gelo brotando do chão em volta de um ponto; ficam um instante e estilhaçam.</summary>
    private static IEnumerator Congelar(Vector3 pe, float altura, Color corGelo, float escala)
    {
        const int quantos = 7;
        var cristais = new GameObject[quantos];
        var tamanhos = new float[quantos];
        for (var i = 0; i < quantos; i++)
        {
            var ang = i / (float)quantos * 360f + Random.Range(-15f, 15f);
            var fora = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
            var pos = pe + fora * (altura * Random.Range(0.25f, 0.45f) * escala);
            tamanhos[i] = altura * Random.Range(0.8f, 1.35f) * escala;
            var c = CriarChifre(Color.Lerp(corGelo, Color.white, Random.Range(0.35f, 0.65f)), 0.001f);
            c.name = "CristalGelo";
            c.transform.position = pos;
            c.transform.rotation = Quaternion.LookRotation(Vector3.Slerp(Vector3.up, fora, Random.Range(0.25f, 0.45f)));
            cristais[i] = c;
        }
        EfeitosBatalha.Emitir("NevoaCongelar", pe + Vector3.up * altura * 0.3f, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = new Color(0.9f, 0.97f, 1f, 0.5f), Tamanho = altura * 0.35f * escala, Vida = 0.9f, Velocidade = altura * 0.4f, Rajada = 10,
            Forma = ParticleSystemShapeType.Sphere, Raio = altura * 0.4f * escala, Duracao = 0.1f, Crescer = true,
            Textura = EfeitosBatalha.Tex("poeira_atlas"), Atlas = 3, Fumaca = true, Giro = 30f
        });
        AnelNoChao(pe, altura * 0.3f, altura * 2.2f * escala, 0.5f, new Color(corGelo.r, corGelo.g, corGelo.b, 0.8f));
        // Brotam.
        const float crescer = 0.14f;
        for (float k = 0f; k < crescer; k += Time.deltaTime)
        {
            var p = k / crescer;
            for (var i = 0; i < quantos; i++)
                if (cristais[i] != null) cristais[i].transform.localScale = Vector3.one * (tamanhos[i] * (1f - (1f - p) * (1f - p)));
            yield return null;
        }
        for (var i = 0; i < quantos; i++) if (cristais[i] != null) cristais[i].transform.localScale = Vector3.one * tamanhos[i];
        yield return new WaitForSeconds(0.7f);
        // Estilhaçam.
        EfeitosBatalha.Emitir("CacosGelo", pe + Vector3.up * altura * 0.4f, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = Color.Lerp(corGelo, Color.white, 0.4f), Tamanho = altura * 0.1f * escala, Vida = 0.6f, Velocidade = altura * 3f, Rajada = 30,
            Forma = ParticleSystemShapeType.Sphere, Raio = altura * 0.4f * escala, Duracao = 0.05f, Gravidade = 1.2f,
            Textura = EfeitosBatalha.Tex("star_06"), Giro = 400f
        });
        for (var i = 0; i < quantos; i++) if (cristais[i] != null) Destroy(cristais[i]);
    }

    // ------------------------------------------------------------ Míssil

    /// <summary>Míssil de metal (Garuru Tomahawk): sai rápido numa parábola baixa, soltando fumaça, e explode em fogo.</summary>
    private IEnumerator EstiloMissil(Tecnica t, Color cor)
    {
        if (t.Forma == "maos") { yield return EstiloMisseisDasMaos(t, cor); yield break; } // um míssil de cada mão (Rapid Fire)
        yield return EstiloMissilNormal(t, cor);
    }

    private IEnumerator EstiloMissilNormal(Tecnica t, Color cor)
    {
        // O modelo já tem o míssil (MetalGarurumon: J_tomahawk na special02): ele mesmo voa até o inimigo.
        var ossoMissil = AcharOsso("J_tomahawk");
        if (ossoMissil != null) { yield return MissilDoModelo(t, ossoMissil); yield break; }
        yield return FxCarga(t, 0.3f);
        if (!Pronto()) yield break;
        var n = FxQtd(t, 1);
        for (var i = 0; i < n && Pronto(); i++)
        {
            StartCoroutine(VoarTorpedo(t, n, true));
            if (i < n - 1) yield return new WaitForSeconds(0.15f);
        }
        yield return new WaitForSeconds(0.25f);
    }

    private static readonly Dictionary<Color, Material> _matMetal = new Dictionary<Color, Material>();

    private static Material MaterialMetal(Color cor)
    {
        if (_matMetal.TryGetValue(cor, out var m) && m != null) return m;
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        m = new Material(shader) { name = "Metal", color = cor };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.6f);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.7f);
        _matMetal[cor] = m;
        return m;
    }

    /// <summary>Míssil 3D: a traseira fica na origem e a ponta em +Z (comprimento total ~1 x <paramref name="comprimento"/>).</summary>
    private static GameObject CriarMissil(Color cor, float comprimento)
    {
        var raiz = new GameObject("Missil");
        var corpo = MaterialMetal(cor);
        var escuro = MaterialMetal(Color.Lerp(cor, Color.black, 0.45f));
        var vermelho = MaterialMetal(new Color(0.75f, 0.12f, 0.1f));
        GameObject Peca(PrimitiveType tipo, Vector3 pos, Vector3 escala, Quaternion giro, Material mat)
        {
            var p = GameObject.CreatePrimitive(tipo);
            Destroy(p.GetComponent<Collider>());
            p.transform.SetParent(raiz.transform, false);
            p.transform.localPosition = pos;
            p.transform.localRotation = giro;
            p.transform.localScale = escala;
            var r = p.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return p;
        }
        var deitado = Quaternion.Euler(90f, 0f, 0f); // cilindro do Unity fica em pé (eixo Y)
        Peca(PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.38f), new Vector3(0.16f, 0.34f, 0.16f), deitado, corpo);
        Peca(PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.62f), new Vector3(0.165f, 0.03f, 0.165f), deitado, vermelho); // faixa
        // Ponta (cone) e bocal.
        var ponta = new GameObject("Ponta");
        ponta.transform.SetParent(raiz.transform, false);
        ponta.transform.localPosition = new Vector3(0f, 0f, 0.72f);
        ponta.transform.localScale = new Vector3(0.4f, 0.4f, 0.28f);
        ponta.AddComponent<MeshFilter>().sharedMesh = MalhaCone();
        var rp = ponta.AddComponent<MeshRenderer>();
        rp.sharedMaterial = escuro;
        rp.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Peca(PrimitiveType.Cylinder, new Vector3(0f, 0f, 0.03f), new Vector3(0.12f, 0.04f, 0.12f), deitado, escuro);
        // Quatro aletas atrás.
        for (var i = 0; i < 4; i++)
        {
            var giro = Quaternion.Euler(0f, 0f, 45f + i * 90f);
            Peca(PrimitiveType.Cube, giro * new Vector3(0f, 0.12f, 0.14f), new Vector3(0.015f, 0.12f, 0.18f), giro, escuro);
        }
        raiz.transform.localScale = Vector3.one * comprimento;
        return raiz;
    }

    private static Mesh _malhaCone;

    /// <summary>Cone reto de raio 0,2 e comprimento 1 (ponta em +Z), fechado na base.</summary>
    private static Mesh MalhaCone()
    {
        if (_malhaCone != null) return _malhaCone;
        const int lados = 18;
        var vs = new List<Vector3>();
        var tris = new List<int>();
        for (var j = 0; j <= lados; j++)
        {
            var a = j / (float)lados * Mathf.PI * 2f;
            vs.Add(new Vector3(Mathf.Cos(a) * 0.2f, Mathf.Sin(a) * 0.2f, 0f));
            vs.Add(new Vector3(0f, 0f, 1f));
        }
        for (var j = 0; j < lados; j++) tris.AddRange(new[] { j * 2, j * 2 + 2, j * 2 + 1 });
        var centro = vs.Count;
        vs.Add(Vector3.zero);
        for (var j = 0; j < lados; j++) tris.AddRange(new[] { centro, j * 2 + 2, j * 2 });
        _malhaCone = new Mesh { name = "Cone" };
        _malhaCone.SetVertices(vs);
        _malhaCone.SetTriangles(tris, 0);
        _malhaCone.RecalculateNormals();
        return _malhaCone;
    }

    // ------------------------------------------------------------ Ossos e tempo da animação

    /// <summary>Osso do modelo pelo nome exato (null se não tiver).</summary>
    private Transform AcharOsso(string nome)
    {
        foreach (var o in GetComponentsInChildren<Transform>(true))
            if (o.name == nome) return o;
        return null;
    }

    /// <summary>
    /// Espera a animação do ataque chegar em <paramref name="fracao"/> (0 a 1). Sem animação, espera
    /// <paramref name="padrao"/> segundos. Se ela já tiver acabado (voltou ao idle), segue na hora.
    /// </summary>
    private IEnumerator EsperarAnimacao(float fracao, float padrao)
    {
        if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
        {
            yield return new WaitForSeconds(padrao);
            yield break;
        }
        for (float k = 0f; k < padrao * 3f; k += Time.deltaTime)
        {
            var st = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            if (st.fullPathHash == _estadoBase) { if (k > 0.15f) yield break; }
            else if (st.normalizedTime >= fracao) yield break;
            yield return null;
        }
    }

    // ------------------------------------------------------------ Chicote (Poison Ivy)

    /// <summary>Alcance do Chicote: até onde as unhas/cipós esticados chegam (frente do Digimon + corpo do alvo).</summary>
    private float AlcanceChicote(Tecnica t) =>
        _altura * 1.4f * FxArea(t) + (inimigo != null ? inimigo._altura * 0.25f : 0f); // unhas da Palmon chegam a ~1,4x a altura à frente

    /// <summary>
    /// Chicote (Poison Ivy): golpe físico de longe. O Digimon fica parado na distância das unhas esticadas
    /// (special01 da Palmon estica os cipós J_*stuta*) e o golpe entra quando elas chegam no alvo, com veneno.
    /// Cor = golpe; Cor2 = veneno (padrão roxo). Área = alcance; Tempo de preparação = momento do acerto.
    /// </summary>
    private IEnumerator EstiloChicote(Tecnica t, Color cor)
    {
        if (!Pronto()) yield break;
        var alvo = inimigo;
        var corVeneno = t.Cor2 ?? new Color(0.62f, 0.25f, 0.85f);
        // Mãos de onde os cipós saem (Palmon: J_te_L/J_te_R); sem elas, da frente do corpo.
        var maos = new List<Transform>();
        foreach (var nome in new[] { "J_te_L", "J_te_R" }) { var o = AcharOsso(nome); if (o != null) maos.Add(o); }
        // Momento em que as unhas começam a esticar (Palmon: 38% da special01).
        var momento = Mathf.Clamp(0.38f * FxMultCarga(t), 0.05f, 0.95f);
        var alcance = AlcanceChicote(t);
        // Enquanto prepara, acerta a distância: chega ou recua até a ponta das unhas alcançar o alvo.
        for (float k = 0f; k < 3f; k += Time.deltaTime)
        {
            if (!Pronto() || alvo == null || !alvo.Vivo) yield break;
            if (animator != null && animator.isActiveAndEnabled)
            {
                var st = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
                if (st.fullPathHash != _estadoBase && st.normalizedTime >= momento) break;
                if (st.fullPathHash == _estadoBase && k > 0.4f) break;
            }
            else if (k >= 0.6f) break;
            Olhar(alvo.transform.position);
            var para = (alvo.transform.position - transform.position).Plano();
            var falta = para.magnitude - alcance * 0.85f;
            if (Mathf.Abs(falta) > 0.01f)
            {
                var passo = Mathf.Clamp(falta, -Velocidade() * 1.5f * Time.deltaTime, Velocidade() * 1.5f * Time.deltaTime);
                MoverPara(transform.position + para.normalized * passo);
            }
            yield return null;
        }
        if (!Pronto()) yield break;

        // Unhas desenhadas: 3 por mão (como as da Palmon), esticam em leque e em curva até o alvo, com a ponta
        // roxa e afiada; seguram e recolhem.
        const int porMao = 3;
        var nMaos = Mathf.Max(1, maos.Count);
        var nCipos = nMaos * porMao;
        var largura = _altura * 0.045f * FxTam(t) * EfeitosBatalha.Escala;
        var matCipo = EfeitosBatalha.MaterialDe(TexturaBordaFirme(), false);
        var corCipo = Color.Lerp(cor, new Color(0.25f, 0.6f, 0.2f), 0.35f);
        var cipos = new LineRenderer[nCipos];
        var garras = new LineRenderer[nCipos];
        for (var c = 0; c < nCipos; c++)
        {
            cipos[c] = CriarTraco("Cipo", largura, corCipo, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.7f)), matCipo, 4);
            cipos[c].numCapVertices = 3;
            garras[c] = CriarTraco("Garra", largura * 1.3f, corVeneno, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)), matCipo, 5);
            garras[c].positionCount = 2;
        }
        const int pontosCipo = 20;
        var fim = alvo != null ? alvo.Centro() : Centro() + transform.forward * alcance;
        void Desenhar(float estica)
        {
            if (alvo != null && alvo.Vivo) fim = alvo.Centro();
            for (var c = 0; c < nCipos; c++)
            {
                var mao = c / porMao;
                var leque = c % porMao - 1; // -1, 0, 1: as três unhas da mão abrem em leque
                var lado = nMaos == 1 ? 0f : (mao == 0 ? -1f : 1f);
                var inicio = maos.Count > mao ? maos[mao].position : Centro() + transform.right * (lado * _altura * 0.3f);
                var dir = (fim - inicio);
                var dist = dir.magnitude;
                var direita = Vector3.Cross(Vector3.up, dir.normalized);
                // Cada cipó faz um arco para o seu lado e para cima; chegam juntos no alvo.
                var tamAlvo = alvo != null ? alvo._altura : _altura;
                var chegada = fim + direita * (lado * tamAlvo * 0.12f + leque * tamAlvo * 0.07f) + Vector3.up * (leque * tamAlvo * 0.06f);
                var controle = Vector3.Lerp(inicio, chegada, 0.45f) + Vector3.up * (dist * (0.22f + leque * 0.06f)) + direita * (lado * dist * 0.18f + leque * dist * 0.07f);
                var l = cipos[c];
                var n = Mathf.Max(2, Mathf.CeilToInt(pontosCipo * estica));
                l.positionCount = n;
                Vector3 ponta = inicio, anterior = inicio;
                for (var i = 0; i < n; i++)
                {
                    var u = estica * i / (n - 1f);
                    var p = Bezier(inicio, controle, chegada, u);
                    // Ondulação leve (cipó vivo), mais forte no meio.
                    p += Vector3.up * (Mathf.Sin(u * Mathf.PI * 3f + Time.time * 14f + c * 1.7f) * Mathf.Sin(u * Mathf.PI) * _altura * 0.04f);
                    l.SetPosition(i, p);
                    anterior = ponta; ponta = p;
                }
                // Ponta da unha: roxa e afiada, seguindo a direção do cipó.
                var frente = (ponta - anterior).sqrMagnitude > 1e-8f ? (ponta - anterior).normalized : dir.normalized;
                var comprimentoGarra = _altura * 0.2f * FxTam(t) * Mathf.Clamp01(estica * 3f);
                garras[c].SetPosition(0, ponta - frente * (comprimentoGarra * 0.15f));
                garras[c].SetPosition(1, ponta + frente * comprimentoGarra);
            }
        }
        // Esticam rápido até o alvo.
        const float esticar = 0.14f;
        for (float k = 0f; k < esticar; k += Time.deltaTime)
        {
            Olhar(fim);
            Desenhar(Mathf.SmoothStep(0f, 1f, k / esticar));
            yield return null;
        }
        Desenhar(1f);
        var pontoAcerto = fim;
        EfeitosBatalha.Emitir("RiscoChicote", pontoAcerto, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = Color.Lerp(cor, Color.white, 0.3f), Tamanho = _altura * 0.06f * FxTam(t), Vida = 0.3f, Velocidade = _altura * 1.5f, Rajada = 12,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.08f, Duracao = 0.05f, Esticar = 0.05f, Textura = EfeitosBatalha.Tex("spark_01")
        });
        if (alvo != null && alvo.Vivo && Vivo && alvo._estado != Estado.Esquivando) // os cipós vão até o alvo: só a esquiva escapa
        {
            EfeitosBatalha.Impacto(alvo.Centro(), _altura * 0.4f * FxTam(t), cor, true);
            // Nuvem de veneno no alvo.
            EfeitosBatalha.Emitir("VenenoChicote", alvo.Centro(), Quaternion.identity, new EfeitosBatalha.Particulas
            {
                Cor = new Color(corVeneno.r, corVeneno.g, corVeneno.b, 0.7f), Tamanho = alvo._altura * 0.35f, Vida = 0.9f, Velocidade = alvo._altura * 0.4f, Rajada = 10,
                Forma = ParticleSystemShapeType.Sphere, Raio = alvo._altura * 0.25f, Duracao = 0.05f, Crescer = true, Gravidade = -0.05f,
                Textura = EfeitosBatalha.Tex("poeira_atlas"), Atlas = 3, Fumaca = true, Giro = 40f
            });
            EfeitosBatalha.Emitir("BolhasVeneno", alvo.Centro(), Quaternion.identity, new EfeitosBatalha.Particulas
            {
                Cor = Color.Lerp(corVeneno, Color.white, 0.3f), Tamanho = alvo._altura * 0.07f, Vida = 0.8f, Velocidade = alvo._altura * 0.6f, Rajada = 14,
                Forma = ParticleSystemShapeType.Sphere, Raio = alvo._altura * 0.3f, Duracao = 0.05f, Gravidade = -0.15f
            });
            Acertar(alvo, t, 1f);
        }
        else Errou(alvo);
        // Seguram no alvo enquanto a special01 mantém os braços esticados e depois recolhem.
        for (float k = 0f; k < 1.5f; k += Time.deltaTime)
        {
            if (animator == null || !animator.isActiveAndEnabled) { if (k > 0.4f) break; }
            else
            {
                var st = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
                if (st.fullPathHash == _estadoBase || st.normalizedTime >= 0.74f) break;
            }
            Desenhar(1f);
            yield return null;
        }
        const float recolher = 0.16f;
        for (float k = 0f; k < recolher; k += Time.deltaTime)
        {
            Desenhar(1f - Mathf.SmoothStep(0f, 1f, k / recolher));
            yield return null;
        }
        foreach (var linha in cipos) if (linha != null) Destroy(linha.gameObject);
        foreach (var linha in garras) if (linha != null) Destroy(linha.gameObject);
    }

    // ------------------------------------------------------------ Míssil que já está no modelo

    /// <summary>
    /// O míssil do próprio modelo (ex.: J_tomahawk do MetalGarurumon, que aparece na special02 e só desliza um pouco):
    /// quando ele está para fora, o código assume o osso e leva o míssil em parábola até o inimigo, soltando fumaça.
    /// </summary>
    private IEnumerator MissilDoModelo(Tecnica t, Transform osso)
    {
        yield return EsperarAnimacao(0.68f, 1.3f);
        if (!Pronto()) yield break;
        var alvo = inimigo;
        var malhas = GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach (var m in malhas) m.updateWhenOffscreen = true; // o osso vai longe: sem isso a malha some da câmera
        var guia = osso.GetComponent<OssoGuiado>();
        if (guia == null) guia = osso.gameObject.AddComponent<OssoGuiado>();
        guia.Escondido = false;
        // Nariz do míssil: o eixo Z do próprio osso (conferido na pose: a ponta com o "rosto" fica nesse eixo).
        // A cada quadro o nariz é alinhado com a trajetória.
        var nariz = osso.forward;
        var inicio = osso.position;
        var giroInicial = osso.rotation;
        guia.Posicao = inicio;
        guia.Rotacao = osso.rotation;
        guia.Escala = Vector3.one * FxTam(t);
        var comprimento = _altura * 0.6f * FxTam(t);

        var cauda = new GameObject("CaudaMissil").transform;
        cauda.position = inicio;
        var fumaca = t.SemFumaca ? null : EfeitosBatalha.Emitir("FumacaMissil", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = t.Cor2.HasValue ? new Color(t.Cor2.Value.r, t.Cor2.Value.g, t.Cor2.Value.b, 0.8f) : new Color(0.9f, 0.9f, 0.9f, 0.8f),
            Tamanho = comprimento * 0.45f, Vida = 0.7f, Velocidade = comprimento * 0.15f, Taxa = 75f,
            Forma = ParticleSystemShapeType.Sphere, Raio = comprimento * 0.06f, Duracao = 5f, Crescer = true, Gravidade = -0.03f,
            Textura = EfeitosBatalha.Tex("poeira_atlas"), Atlas = 3, Fumaca = true, Giro = 60f
        }, cauda);
        var chama = EfeitosBatalha.Emitir("ChamaMissil", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = new Color(1f, 0.72f, 0.3f), Tamanho = comprimento * 0.35f, Vida = 0.1f, Velocidade = 0f, Taxa = 70f,
            Forma = ParticleSystemShapeType.Sphere, Raio = comprimento * 0.03f, Duracao = 5f, Textura = EfeitosBatalha.Tex("flame_01")
        }, cauda);

        var tempo = Mathf.Clamp(Vector3.Distance(inicio, alvo.Centro()) / (Perto * 7f), 0.35f, 1.2f) / FxVel(t);
        var destino = alvo.transform.position + new Vector3(alvo._velocidade.x, 0f, alvo._velocidade.z) * tempo * EspertezaLonge
                      + Vector3.up * alvo._altura * 0.35f;
        var anterior = inicio;
        for (float k = 0f; k < tempo; k += Time.deltaTime)
        {
            // Reto até o alvo (como um míssil), corrigindo a mira se ele andar.
            if (alvo != null && alvo.Vivo) destino = alvo.Centro();
            var p = k / tempo;
            var pos = Vector3.Lerp(inicio, destino, p);
            var dir = pos - anterior;
            if (dir.sqrMagnitude > 1e-8f) guia.Rotacao = Quaternion.FromToRotation(nariz, dir.normalized) * giroInicial;
            guia.Posicao = pos;
            cauda.position = TraseiraDoMissil(osso, guia, pos - (dir.sqrMagnitude > 1e-8f ? dir.normalized : transform.forward) * comprimento * 0.4f);
            anterior = pos;
            yield return null;
        }
        var fim = guia.Posicao;
        guia.Escondido = true; // explodiu: não volta para o lançador
        foreach (var ps in new[] { fumaca, chama })
            if (ps != null)
            {
                ps.transform.SetParent(null, true);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        Destroy(cauda.gameObject, 2f);

        var corExplosao = t.Cor3 ?? new Color(1f, 0.55f, 0.15f);
        Explosao(fim, _altura * 1.3f * FxTam(t), corExplosao);
        EfeitosBatalha.Poeira(Chao(fim), _altura * 0.9f);
        AnelNoChao(Chao(fim), _altura * 0.3f, Perto * 2.5f * FxArea(t), 0.4f, corExplosao);
        if (alvo != null && alvo.Vivo && Vivo && alvo._estado != Estado.Esquivando &&
            Vector3.Distance(alvo.Centro(), fim) <= (alvo._altura * 0.5f + comprimento * 0.4f + Perto * 0.3f) * FxArea(t))
            Acertar(alvo, t, 1f);
        else Errou(alvo);
        StartCoroutine(SoltarOsso(guia, malhas));
    }

    /// <summary>
    /// Traseira (bocal) de cada míssil do modelo, nas coordenadas do osso: o centro do osso não fica no meio do míssil.
    /// Medido na pose da animação (renderizando o míssil de lado e achando a ponta de trás).
    /// </summary>
    private static readonly Dictionary<string, Vector3> TraseiraLocal = new Dictionary<string, Vector3>
    {
        { "J_tomahawk", new Vector3(0f, -0.00854f, -0.0077f) },
        { "J_gcfreezer", new Vector3(0f, -0.01795f, -0.00827f) },
    };

    /// <summary>Onde fica a traseira do míssil agora (usa a pose que o OssoGuiado vai aplicar neste quadro).</summary>
    private static Vector3 TraseiraDoMissil(Transform osso, OssoGuiado guia, Vector3 seNaoSouber)
    {
        if (!TraseiraLocal.TryGetValue(osso.name, out var local)) return seNaoSouber;
        var escala = osso.parent != null ? Vector3.Scale(osso.parent.lossyScale, guia.Escala) : guia.Escala;
        return guia.Posicao + guia.Rotacao * Vector3.Scale(local, escala);
    }

    /// <summary>Para onde aponta o nariz de um míssil do modelo (a direção em que a animação o empurra: Z do osso pai).</summary>
    private static Vector3 NarizDoOsso(Transform osso) =>
        (osso.parent != null ? osso.parent.TransformDirection(Vector3.forward) : osso.forward).normalized;

    /// <summary>Devolve o osso para a animação quando ela voltar ao idle (até lá, o míssil fica escondido).</summary>
    private IEnumerator SoltarOsso(OssoGuiado guia, SkinnedMeshRenderer[] malhas)
    {
        for (float k = 0f; k < 2f; k += Time.deltaTime)
        {
            if (animator == null) break;
            var st = animator.GetCurrentAnimatorStateInfo(0);
            if (st.fullPathHash == _estadoBase && !animator.IsInTransition(0)) break;
            yield return null;
        }
        if (guia != null) Destroy(guia);
        foreach (var m in malhas) if (m != null) m.updateWhenOffscreen = false;
    }

    // ------------------------------------------------------------ Lasers (linhas neon que saem das escotilhas)

    /// <summary>Escotilhas do MetalGarurumon que abrem na special01: patas de trás, patas da frente e ombros.</summary>
    private static readonly string[] PortasLaser =
        { "J_openfoot_l", "J_openknee01_l", "J_opencollar_l", "J_openfoot_r", "J_openknee01_r", "J_opencollar_r" };

    /// <summary>
    /// Lasers (Metal Wolf Claw): quando as escotilhas abrem, sai uma linha neon de cada uma (Quantidade = linhas por
    /// escotilha), cada uma faz uma curva e vai até o inimigo, explodindo nele. Sem escotilhas no modelo: saem do corpo.
    /// Cor = lasers; Cor2 = explosões.
    /// </summary>
    private IEnumerator EstiloLasers(Tecnica t, Color cor)
    {
        // O modelo já solta mísseis na animação (MetalGarurumon: J_missilefront na special01): eles levam o rastro neon.
        var lancadores = new List<Transform>();
        foreach (var nome in LancadoresLaser)
        {
            var o = AcharOsso(nome);
            if (o != null) lancadores.Add(o);
        }
        if (lancadores.Count > 0)
        {
            var vermelho = AcharOsso(MissilVermelhoLaser);
            var escotilhas = new List<Transform>();
            foreach (var nome in PortasLaser)
            {
                var o = AcharOsso(nome);
                if (o != null) escotilhas.Add(o);
            }
            var partes = lancadores.Count + (vermelho != null ? 1 : 0) + escotilhas.Count * FxQtd(t, 1);
            var corExp = t.Cor2 ?? Color.Lerp(cor, Color.white, 0.45f);
            // 1) Escotilhas abertas: uma linha neon de cada pata e ombro.
            yield return EsperarAnimacao(0.4f, 1f);
            if (!Pronto()) yield break;
            var linha = 0;
            foreach (var e in escotilhas)
                for (var j = 0; j < FxQtd(t, 1); j++)
                {
                    StartCoroutine(VoarLaser(t, inimigo, e.position, cor, corExp, 1f / partes, linha * 0.035f + j * 0.08f));
                    linha++;
                }
            // 2) Os mísseis da animação (grupos de 3 com rastro neon e o vermelho) vão até o inimigo.
            yield return EsperarAnimacao(0.58f, 0.5f);
            if (!Pronto()) yield break;
            for (var i = 0; i < lancadores.Count; i++)
                StartCoroutine(MisseisDoModelo(t, lancadores[i], inimigo, cor, corExp, 1f / partes));
            if (vermelho != null) StartCoroutine(MisseisDoModelo(t, vermelho, inimigo, cor, corExp, 1f / partes, 0, true));
            yield return new WaitForSeconds(0.9f / FxVel(t));
            yield break;
        }
        var portas = new List<Transform>();
        foreach (var nome in PortasLaser)
        {
            var o = AcharOsso(nome);
            if (o != null) portas.Add(o);
        }
        if (portas.Count > 0) yield return EsperarAnimacao(0.4f, 1f);
        yield return FxCarga(t, portas.Count > 0 ? 0.05f : 0.4f);
        if (!Pronto()) yield break;
        var origens = new List<Vector3>();
        foreach (var p in portas) origens.Add(p.position);
        if (origens.Count == 0)
            for (var i = 0; i < 6; i++)
            {
                var lado = i < 3 ? -1f : 1f;
                origens.Add(Centro() + transform.right * (lado * _altura * 0.4f) + Vector3.up * (_altura * (0.1f + 0.2f * (i % 3))));
            }
        var porPorta = FxQtd(t, 1);
        var total = origens.Count * porPorta;
        var corExplosao = t.Cor2 ?? Color.Lerp(cor, Color.white, 0.45f);
        var n = 0;
        foreach (var o in origens)
            for (var j = 0; j < porPorta; j++)
            {
                StartCoroutine(VoarLaser(t, inimigo, o, cor, corExplosao, 1f / total, n * 0.035f + j * 0.08f));
                n++;
            }
        yield return new WaitForSeconds(0.75f / FxVel(t) + n * 0.035f);
    }

    /// <summary>Mísseis que a special01 do MetalGarurumon empurra para fora (cada osso leva um grupo de 3).</summary>
    private static readonly string[] LancadoresLaser = { "J_missilefront_l", "J_missilefront_r" };

    /// <summary>Míssil vermelho que a special01 do MetalGarurumon também solta (cresce do zero e voa para a frente).</summary>
    private const string MissilVermelhoLaser = "J_gcfreezer";

    /// <summary>
    /// Os mísseis do próprio modelo: quando a animação os empurra para fora, cada grupo sobe, faz a curva e vai até o
    /// inimigo deixando 3 rastros azul neon, e explode nele.
    /// </summary>
    private IEnumerator MisseisDoModelo(Tecnica t, Transform osso, CriaturaArena alvo, Color cor, Color corExplosao, float fracao, int numRastros = 3, bool comFumaca = false)
    {
        if (alvo == null || !alvo.Vivo) yield break;
        // Nariz: o eixo Z do próprio osso (a ponta dos mísseis do modelo fica nesse eixo).
        var malhas = GetComponentsInChildren<SkinnedMeshRenderer>();
        foreach (var m in malhas) m.updateWhenOffscreen = true;
        var guia = osso.GetComponent<OssoGuiado>();
        if (guia == null) guia = osso.gameObject.AddComponent<OssoGuiado>();
        guia.Escondido = false;
        var nariz = osso.forward;
        var giroInicial = osso.rotation;
        var inicio = osso.position;
        guia.Posicao = inicio;
        guia.Rotacao = giroInicial;
        guia.Escala = osso.localScale * FxTam(t);

        // Curva: sobe e abre para o lado do lançador, depois desce no alvo (seguindo ele).
        var fora = (inicio - transform.position).Plano();
        fora = fora.sqrMagnitude > 1e-6f ? fora.normalized : transform.right;
        var distancia = Vector3.Distance(inicio, alvo.Centro());
        var controle = inicio + (fora * 0.6f + Vector3.up * 1.2f + transform.forward * 0.3f).normalized * (distancia * 0.5f);

        // Rastros neon (um por míssil do grupo).
        var largura = _altura * 0.05f * FxTam(t) * EfeitosBatalha.Escala * (numRastros == 1 ? 1.6f : 1f);
        var rastros = new TrailRenderer[numRastros];
        for (var i = 0; i < numRastros; i++)
        {
            var go = new GameObject("RastroNeon");
            go.transform.position = inicio;
            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.6f * Mathf.Clamp(t.RastroComprimento, 0.1f, 5f); // "Comprimento do rastro" da Vitrine
            tr.minVertexDistance = 0.02f;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            tr.widthMultiplier = largura * 1.8f * Mathf.Clamp(t.Rastro, 0f, 5f); // "Largura do rastro" da Vitrine
            tr.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaRastro(), true);
            tr.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.Lerp(cor, Color.white, 0.7f), 0f), new GradientColorKey(cor, 0.3f), new GradientColorKey(cor, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) }
            };
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            rastros[i] = tr;
        }
        var separacao = _altura * 0.07f * FxTam(t);

        // Fumaça e chaminha saindo da traseira (míssil vermelho).
        Transform cauda = null;
        ParticleSystem fumaca = null, chama = null;
        if (comFumaca)
        {
            var tam = _altura * 0.35f * FxTam(t);
            cauda = new GameObject("CaudaMissil").transform;
            cauda.position = inicio;
            if (!t.SemFumaca)
                fumaca = EfeitosBatalha.Emitir("FumacaMissil", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
                {
                    Cor = new Color(0.9f, 0.9f, 0.9f, 0.8f), Tamanho = tam * 0.45f, Vida = 0.6f, Velocidade = tam * 0.15f, Taxa = 70f,
                    Forma = ParticleSystemShapeType.Sphere, Raio = tam * 0.06f, Duracao = 5f, Crescer = true, Gravidade = -0.03f,
                    Textura = EfeitosBatalha.Tex("poeira_atlas"), Atlas = 3, Fumaca = true, Giro = 60f
                }, cauda);
            chama = EfeitosBatalha.Emitir("ChamaMissil", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
            {
                Cor = new Color(1f, 0.72f, 0.3f), Tamanho = tam * 0.35f, Vida = 0.1f, Velocidade = 0f, Taxa = 70f,
                Forma = ParticleSystemShapeType.Sphere, Raio = tam * 0.03f, Duracao = 5f, Textura = EfeitosBatalha.Tex("flame_01")
            }, cauda);
        }

        var tempo = 0.7f / FxVel(t);
        var fim = alvo.Centro();
        for (float k = 0f; k < tempo; k += Time.deltaTime)
        {
            if (alvo != null && alvo.Vivo) fim = alvo.Centro();
            var s = k / tempo;
            var pos = Bezier(inicio, controle, fim, s);
            var dir = 2f * (1f - s) * (controle - inicio) + 2f * s * (fim - controle); // derivada da curva
            if (dir.sqrMagnitude < 1e-8f) dir = transform.forward;
            dir.Normalize();
            guia.Posicao = pos;
            guia.Rotacao = Quaternion.FromToRotation(nariz, dir) * giroInicial;
            var lado = Vector3.Cross(dir, Vector3.up);
            lado = lado.sqrMagnitude > 1e-6f ? lado.normalized : transform.right;
            for (var i = 0; i < numRastros; i++)
                if (rastros[i] != null) rastros[i].transform.position = pos + lado * ((i - (numRastros - 1) * 0.5f) * separacao) - dir * (separacao * 0.5f);
            if (cauda != null) cauda.position = TraseiraDoMissil(osso, guia, pos - dir * (separacao * 2f));
            yield return null;
        }
        guia.Escondido = true;
        foreach (var tr in rastros)
            if (tr != null) { tr.emitting = false; tr.autodestruct = true; }
        foreach (var ps in new[] { fumaca, chama })
            if (ps != null) { ps.transform.SetParent(null, true); ps.Stop(true, ParticleSystemStopBehavior.StopEmitting); }
        if (cauda != null) Destroy(cauda.gameObject, 2f);

        // Explosão no alvo.
        Explosao(fim, _altura * 0.7f * FxTam(t), corExplosao);
        EfeitosBatalha.Emitir("FaiscasLaser", fim, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = corExplosao, Tamanho = _altura * 0.06f, Vida = 0.35f, Velocidade = _altura * 2.5f, Rajada = 14,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.1f, Duracao = 0.05f, Esticar = 0.04f,
            Textura = EfeitosBatalha.Tex("spark_01")
        });
        if (alvo != null && alvo.Vivo && Vivo && alvo._estado != Estado.Esquivando) Acertar(alvo, t, fracao);
        else Errou(alvo);
        StartCoroutine(SoltarOsso(guia, malhas));
    }

    /// <summary>Uma linha neon: sai da escotilha para fora e para cima, faz a curva e acerta o alvo (segue ele).</summary>
    private IEnumerator VoarLaser(Tecnica t, CriaturaArena alvo, Vector3 inicio, Color cor, Color corExplosao, float fracao, float atraso)
    {
        if (atraso > 0f) yield return new WaitForSeconds(atraso);
        if (alvo == null || !alvo.Vivo) yield break;
        // Ponto de controle da curva: para fora do corpo e para cima (cada escotilha abre para um lado).
        var fora = (inicio - transform.position).Plano();
        fora = fora.sqrMagnitude > 1e-6f ? fora.normalized : transform.right;
        var distancia = Vector3.Distance(inicio, alvo.Centro());
        var controle = inicio + (fora * 0.8f + Vector3.up * 1.1f - transform.forward * 0.2f).normalized * (distancia * Random.Range(0.4f, 0.6f))
                       + Random.insideUnitSphere * _altura * 0.3f;
        var largura = _altura * 0.05f * FxTam(t) * EfeitosBatalha.Escala;
        var forma = new AnimationCurve(new Keyframe(0f, 0.1f), new Keyframe(1f, 1f));
        var brilho = CriarTraco("LaserBrilho", largura * 2.6f, cor, forma, EfeitosBatalha.MaterialDe(TexturaRastro(), true), 0);
        var miolo = CriarTraco("LaserMiolo", largura, Color.Lerp(cor, Color.white, 0.75f), forma, EfeitosBatalha.MaterialDe(TexturaRastro(), true), 1);
        var cabeca = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), cor, inicio, largura * 7f, aditivo: true);
        const int pontos = 12;
        // Quanto da curva a linha ocupa atrás da ponta ("Comprimento do rastro" da Vitrine).
        var cauda = Mathf.Clamp(0.4f * t.RastroComprimento, 0.05f, 0.95f);
        var tempo = 0.55f / FxVel(t);
        var fimCurva = alvo.Centro();
        for (float k = 0f; k < tempo; k += Time.deltaTime)
        {
            if (alvo != null && alvo.Vivo) fimCurva = alvo.Centro();
            var s = k / tempo;
            AtualizarLaser(brilho, miolo, inicio, controle, fimCurva, Mathf.Max(0f, s - cauda), s, pontos);
            if (cabeca != null) cabeca.transform.position = Bezier(inicio, controle, fimCurva, s);
            yield return null;
        }
        if (cabeca != null) Destroy(cabeca);
        // Explosão no alvo.
        EfeitosBatalha.Impacto(fimCurva, _altura * 0.4f * FxTam(t), corExplosao, true);
        EfeitosBatalha.Emitir("FaiscasLaser", fimCurva, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = corExplosao, Tamanho = _altura * 0.06f, Vida = 0.35f, Velocidade = _altura * 2.5f, Rajada = 12,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.1f, Duracao = 0.05f, Esticar = 0.04f,
            Textura = EfeitosBatalha.Tex("spark_01")
        });
        if (alvo != null && alvo.Vivo && Vivo && alvo._estado != Estado.Esquivando) Acertar(alvo, t, fracao);
        // A linha some encolhendo para dentro do alvo.
        const float sumir = 0.12f;
        for (float k = 0f; k < sumir; k += Time.deltaTime)
        {
            AtualizarLaser(brilho, miolo, inicio, controle, fimCurva, Mathf.Lerp(1f - cauda, 1f, k / sumir), 1f, pontos);
            yield return null;
        }
        if (brilho != null) Destroy(brilho.gameObject);
        if (miolo != null) Destroy(miolo.gameObject);
    }

    private static void AtualizarLaser(LineRenderer a, LineRenderer b, Vector3 p0, Vector3 p1, Vector3 p2, float de, float ate, int pontos)
    {
        foreach (var l in new[] { a, b })
        {
            if (l == null) continue;
            l.positionCount = pontos;
            for (var i = 0; i < pontos; i++) l.SetPosition(i, Bezier(p0, p1, p2, Mathf.Lerp(de, ate, i / (pontos - 1f))));
        }
    }

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float s)
    {
        var u = 1f - s;
        return u * u * a + 2f * u * s * b + s * s * c;
    }

    // ------------------------------------------------------------ Portal (Gate of Destiny)

    /// <summary>
    /// Portal (Gate of Destiny): risca um círculo dourado no ar bem na frente do Digimon, num plano virado para o inimigo
    /// (visível dos dois lados); duas portas se abrem mostrando um vórtice escuro girando, o portal puxa o inimigo
    /// (partículas sendo sugadas) e o golpe acerta; depois fecha.
    /// Cor = círculo e portas (padrão dourado); Cor2 = vórtice (padrão roxo escuro). Área = força do puxão.
    /// </summary>
    private IEnumerator EstiloPortal(Tecnica t, Color cor)
    {
        if (!Pronto()) yield break;
        // forma=simbolo (Talisman of Light): desenha um símbolo no lugar do círculo e das portas.
        var nomeSimbolo = NomeDoSimbolo(t);
        var desenho = nomeSimbolo != null ? Simbolo(nomeSimbolo) : null;
        if (desenho != null) { yield return EstiloSimbolo(t, desenho); yield break; }
        var alvo = inimigo;
        var corPortal = t.Cor ?? new Color(1f, 0.84f, 0.35f);
        var corVortice = t.Cor2 ?? new Color(0.32f, 0.08f, 0.5f);
        var paraAlvo = (alvo.transform.position - transform.position).Plano();
        paraAlvo = paraAlvo.sqrMagnitude > 1e-6f ? paraAlvo.normalized : transform.forward;
        var distancia = (alvo.transform.position - transform.position).Plano().magnitude;
        // Bem na frente do Digimon, num plano de frente para o inimigo.
        var raio = Mathf.Max(_altura * 0.55f, alvo._altura * 0.8f) * FxTam(t);
        var centro = Centro() + paraAlvo * (_altura * 0.45f);
        var minimo = transform.position.y + raio * 1.05f;
        if (centro.y < minimo) centro.y = minimo; // não entra no chão
        var plano = Quaternion.LookRotation(paraAlvo, Vector3.up); // Z do portal = para o inimigo
        var direita = plano * Vector3.right;
        var cima = plano * Vector3.up;
        var largura = _altura * 0.07f * FxTam(t) * EfeitosBatalha.Escala;

        // 1) Risca o círculo (linha deitada no plano do portal, não virada para a câmera).
        const int pontos = 48;
        var circulo = new Vector3[pontos + 1];
        for (var i = 0; i <= pontos; i++)
        {
            var a = Mathf.PI * 0.5f - i / (float)pontos * Mathf.PI * 2f;
            circulo[i] = centro + (direita * Mathf.Cos(a) + cima * Mathf.Sin(a)) * raio;
        }
        var reto = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        var matLinha = EfeitosBatalha.MaterialDe(TexturaRastro(), true);
        DuasFaces(matLinha);
        var anel = CriarTraco("PortalAnel", largura, corPortal, reto, matLinha, 3);
        var anelBrilho = CriarTraco("PortalAnelBrilho", largura * 3f, new Color(corPortal.r, corPortal.g, corPortal.b, 0.4f), reto, matLinha, 2);
        foreach (var l in new[] { anel, anelBrilho })
        {
            l.alignment = LineAlignment.TransformZ;
            l.transform.rotation = plano;
        }
        var cabeca = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), corPortal, circulo[0], largura * 9f, aditivo: true);
        EfeitosBatalha.Emitir("FaiscasPortal", circulo[0], Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = Color.Lerp(corPortal, Color.white, 0.4f), Tamanho = _altura * 0.05f, Vida = 0.45f, Velocidade = _altura * 0.4f, Taxa = 70f,
            Forma = ParticleSystemShapeType.Sphere, Raio = largura, Duracao = 0.5f, Gravidade = 0.2f, Textura = EfeitosBatalha.Tex("star_06"), Giro = 200f
        }, cabeca.transform);
        var desenhar = Mathf.Max(0.15f, 0.45f * FxMultCarga(t));
        for (float k = 0f; k < desenhar; k += Time.deltaTime)
        {
            var n = Mathf.Clamp(Mathf.CeilToInt(k / desenhar * pontos) + 1, 2, pontos + 1);
            foreach (var l in new[] { anel, anelBrilho })
            {
                l.positionCount = n;
                for (var i = 0; i < n; i++) l.SetPosition(i, circulo[i]);
            }
            if (cabeca != null) cabeca.transform.position = circulo[n - 1];
            yield return null;
        }
        // Fecha o círculo como um laço (sem o borrão na emenda).
        var laco = new Vector3[pontos];
        System.Array.Copy(circulo, laco, pontos);
        foreach (var l in new[] { anel, anelBrilho }) { l.loop = true; l.numCapVertices = 0; l.positionCount = pontos; l.SetPositions(laco); }
        if (cabeca != null) Destroy(cabeca);

        // 2) As portas se abrem e o vórtice aparece girando (placas fixas no plano, visíveis dos dois lados).
        var buraco = PlacaDoPortal(EfeitosBatalha.PlacaSolta(Formas.Circulo(), new Color(corVortice.r * 0.45f, corVortice.g * 0.45f, corVortice.b * 0.45f, 0.92f), centro, 0.01f), plano, 0);
        var vortice = PlacaDoPortal(EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("twirl_01"), Color.Lerp(corVortice, Color.white, 0.35f), centro, 0.01f, aditivo: true), plano, 1);
        var luzVortice = PlacaDoPortal(EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), Color.Lerp(corVortice, Color.white, 0.35f), centro, 0.01f, aditivo: true), plano, 2);
        var giro = 0f;
        var portas = new GameObject[2];
        for (var lado = 0; lado < 2; lado++)
        {
            var p = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(p.GetComponent<Collider>());
            p.name = "PortaPortal";
            var r = p.GetComponent<Renderer>();
            r.material = Formas.MaterialSemLuz(new Color(corPortal.r * 0.85f, corPortal.g * 0.8f, corPortal.b * 0.6f, 0.95f), Formas.Brilho().texture, true);
            DuasFaces(r.material);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.transform.rotation = plano;
            portas[lado] = p;
        }
        var tamPorta = new Vector2(raio * 1.05f, raio * 2.1f);
        const float abrir = 0.35f;
        for (float k = 0f; k <= abrir; k += Time.deltaTime)
        {
            var p = Mathf.Clamp01(k / abrir);
            var w = tamPorta.x * (1f - p);
            for (var lado = 0; lado < 2; lado++)
            {
                var s = lado == 0 ? -1f : 1f;
                portas[lado].transform.position = centro + direita * (s * (tamPorta.x - w * 0.5f));
                portas[lado].transform.localScale = new Vector3(Mathf.Max(0.001f, w), tamPorta.y, 1f);
            }
            giro += 420f * Time.deltaTime;
            AjustarVortice(buraco, vortice, luzVortice, plano, giro, raio * p);
            yield return null;
        }
        foreach (var p in portas) Destroy(p);

        // 3) Puxa o inimigo para o portal (partículas sendo sugadas) e acerta.
        EfeitosBatalha.Emitir("SuccaoPortal", centro, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = Color.Lerp(corPortal, Color.white, 0.5f), Tamanho = _altura * 0.06f, Vida = 0.5f, Velocidade = -raio * 2.6f, Taxa = 140f,
            Forma = ParticleSystemShapeType.Sphere, Raio = raio * 1.5f, Duracao = 0.6f, Esticar = 0.05f, Textura = EfeitosBatalha.Tex("spark_01")
        });
        var puxar = Mathf.Max(Perto * 1.2f, (distancia - _altura) * 0.6f) * FxArea(t); // o inimigo começa longe
        var puxado = 0f;
        const float succao = 0.65f;
        var acertou = false;
        for (float k = 0f; k < succao; k += Time.deltaTime)
        {
            giro += 600f * Time.deltaTime;
            AjustarVortice(buraco, vortice, luzVortice, plano, giro, raio);
            if (alvo != null && alvo.Vivo && alvo._estado != Estado.Esquivando && puxado < puxar)
            {
                var para = (centro - alvo.transform.position).Plano();
                if (para.magnitude > alvo._altura * 0.6f)
                {
                    var passo = Mathf.Min(puxar - puxado, puxar / succao * 1.4f * Time.deltaTime);
                    alvo.MoverPara(alvo.transform.position + para.normalized * passo);
                    puxado += passo;
                }
            }
            if (!acertou && k > succao * 0.55f)
            {
                acertou = true;
                if (alvo != null && alvo.Vivo && Vivo && alvo._estado != Estado.Esquivando)
                {
                    EfeitosBatalha.Impacto(alvo.Centro(), _altura * 0.6f * FxTam(t), corPortal, true);
                    Acertar(alvo, t, 1f);
                }
                else Errou(alvo);
            }
            yield return null;
        }

        // 4) Fecha: o vórtice e o círculo encolhem e somem.
        const float fechar = 0.3f;
        for (float k = 0f; k < fechar; k += Time.deltaTime)
        {
            var p = k / fechar;
            giro += 600f * Time.deltaTime;
            AjustarVortice(buraco, vortice, luzVortice, plano, giro, raio * (1f - p));
            for (var i = 0; i < pontos; i++)
            {
                var v = centro + (circulo[i] - centro) * (1f - p * 0.6f);
                anel.SetPosition(i, v);
                anelBrilho.SetPosition(i, v);
            }
            var c = corPortal; c.a = 1f - p;
            anel.startColor = anel.endColor = c;
            c.a *= 0.4f;
            anelBrilho.startColor = anelBrilho.endColor = c;
            yield return null;
        }
        foreach (var g in new[] { buraco, vortice, luzVortice }) if (g != null) Destroy(g);
        Destroy(anel.gameObject);
        Destroy(anelBrilho.gameObject);
    }

    /// <summary>Placa fixa no plano do portal (sem virar para a câmera), visível dos dois lados.</summary>
    private static GameObject PlacaDoPortal(GameObject placa, Quaternion plano, int ordem)
    {
        if (placa == null) return null;
        var olhar = placa.GetComponent<OlharCamera>();
        if (olhar != null) Destroy(olhar);
        placa.transform.rotation = plano;
        var r = placa.GetComponent<Renderer>();
        if (r != null) { DuasFaces(r.material); r.sortingOrder = ordem; }
        return placa;
    }

    /// <summary>Tamanho e giro do vórtice (o redemoinho gira em volta do eixo do portal).</summary>
    private static void AjustarVortice(GameObject buraco, GameObject vortice, GameObject luz, Quaternion plano, float giro, float raio)
    {
        if (buraco != null) buraco.transform.localScale = Vector3.one * Mathf.Max(0.001f, raio * 1.9f);
        if (vortice != null)
        {
            vortice.transform.rotation = plano * Quaternion.Euler(0f, 0f, -giro);
            vortice.transform.localScale = Vector3.one * Mathf.Max(0.001f, raio * 2f);
        }
        if (luz != null) luz.transform.localScale = Vector3.one * Mathf.Max(0.001f, raio * 1.4f);
    }

    /// <summary>Material visível dos dois lados (desliga o descarte da face de trás).</summary>
    private static void DuasFaces(Material m)
    {
        if (m == null) return;
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
        if (m.HasProperty("_CullMode")) m.SetFloat("_CullMode", 0f);
    }

    // ------------------------------------------------------------ Sete Esferas (Seven Heavens)

    /// <summary>
    /// Sete Esferas (Seven Heavens): esferas de luz surgem uma a uma numa formação acima e à frente do Digimon (uma no
    /// centro e as outras em volta), a formação gira pulsando e as esferas saem uma atrás da outra até o inimigo,
    /// com rastro, explodindo em luz. Quantidade = esferas (padrão 7; o dano se divide). Cor = esferas; Cor2 = rastro.
    /// </summary>
    private IEnumerator EstiloSeteEsferas(Tecnica t, Color cor)
    {
        if (!Pronto()) yield break;
        var alvo = inimigo;
        var corEsfera = t.Cor ?? new Color(1f, 0.9f, 0.55f);
        var corRastro = t.Cor2 ?? corEsfera;
        // origem=caudas (Fox Tail Inferno): uma esfera na ponta de cada cauda, presa nela enquanto carrega.
        var pontas = t.Origem == "caudas" ? PontasDasCaudas() : null;
        if (pontas != null && pontas.Count == 0) pontas = null;
        var n = pontas != null ? pontas.Count : FxQtd(t, 7);
        var paraAlvo = (alvo.transform.position - transform.position).Plano();
        paraAlvo = paraAlvo.sqrMagnitude > 1e-6f ? paraAlvo.normalized : transform.forward;
        var plano = Quaternion.LookRotation(paraAlvo, Vector3.up);
        var direita = plano * Vector3.right;
        var cima = plano * Vector3.up;
        var raioFormacao = _altura * 0.55f * FxTam(t);
        var centro = Centro() + Vector3.up * (_altura * 0.75f) + paraAlvo * (_altura * 0.25f);
        var tamanho = _altura * 0.16f * FxTam(t) * (pontas != null ? 1.3f : 1f);

        // Posição de cada esfera na formação: a primeira no centro, as outras num círculo em volta.
        Vector3 Lugar(int i, float giro)
        {
            if (pontas != null)
            {
                var (osso, ponta) = pontas[i];
                return osso != null ? osso.TransformPoint(ponta) : centro; // segue a cauda quando ela mexe
            }
            if (i == 0 || n == 1) return centro;
            var a = (giro + (i - 1) / (float)(n - 1) * 360f) * Mathf.Deg2Rad;
            return centro + (direita * Mathf.Cos(a) + cima * Mathf.Sin(a)) * raioFormacao;
        }

        // 1) Surgem uma a uma, com um flash.
        var esferas = new GameObject[n];
        var giroFormacao = 0f;
        var intervalo = Mathf.Max(0.02f, 0.07f * FxMultCarga(t));
        for (var i = 0; i < n; i++)
        {
            var e = new GameObject("EsferaLuz");
            e.transform.position = Lugar(i, giroFormacao);
            if (pontas != null)
            {
                // Nas caudas: bola de fogo sólida (não só brilho somado, que some contra o fundo claro do AR).
                var bola = EfeitosBatalha.PlacaSolta(Formas.Circulo(), new Color(corEsfera.r, corEsfera.g, corEsfera.b, 0.95f), e.transform.position, tamanho * 1.15f);
                bola.transform.SetParent(e.transform, true);
                var dentro = EfeitosBatalha.PlacaSolta(Formas.Circulo(), Color.Lerp(corEsfera, Color.white, 0.75f), e.transform.position, tamanho * 0.6f);
                dentro.transform.SetParent(e.transform, true);
                foreach (var r in dentro.GetComponentsInChildren<Renderer>()) r.sortingOrder = 1;
                EfeitosBatalha.Emitir("FogoCauda", e.transform.position, Quaternion.identity, new EfeitosBatalha.Particulas
                {
                    Cor = corEsfera, Tamanho = tamanho * 0.9f, Vida = 0.3f, Velocidade = tamanho * 0.8f, Taxa = 40f,
                    Forma = ParticleSystemShapeType.Sphere, Raio = tamanho * 0.3f, Duracao = 3f, Gravidade = -0.3f,
                    Textura = EfeitosBatalha.Tex("flame_02"), Giro = 150f
                }, e.transform);
            }
            var brilho = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), corEsfera, e.transform.position, tamanho * 4f, aditivo: true);
            brilho.transform.SetParent(e.transform, true);
            var miolo = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_03"), EfeitosBatalha.FundoClaro ? EfeitosBatalha.Claro(corEsfera, 1f) : Color.white, e.transform.position, tamanho * 1.6f, aditivo: true);
            miolo.transform.SetParent(e.transform, true);
            var estrela = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("star_06"), corEsfera, e.transform.position, tamanho * 3f, aditivo: true);
            estrela.transform.SetParent(e.transform, true);
            EfeitosBatalha.Impacto(e.transform.position, tamanho * 2.2f, corEsfera, false);
            esferas[i] = e;
            _disparos.Add(e);
            yield return new WaitForSeconds(intervalo);
            if (!Vivo) break;
        }

        // 2) A formação gira pulsando (carregando).
        var carga = 0.35f * FxMultCarga(t);
        for (float k = 0f; k < carga; k += Time.deltaTime)
        {
            giroFormacao += 160f * Time.deltaTime;
            var pulso = 1f + Mathf.Sin(k * 30f) * 0.12f;
            for (var i = 0; i < n; i++)
                if (esferas[i] != null)
                {
                    esferas[i].transform.position = Lugar(i, giroFormacao);
                    esferas[i].transform.localScale = Vector3.one * pulso;
                }
            yield return null;
        }
        if (!Pronto())
        {
            foreach (var e in esferas) if (e != null) { _disparos.Remove(e); Destroy(e); }
            yield break;
        }

        // 3) Saem uma atrás da outra até o inimigo (as de fora primeiro, a do centro por último).
        var ordem = new List<int>();
        for (var i = 1; i < n; i++) ordem.Add(i);
        ordem.Add(0);
        foreach (var i in ordem)
        {
            if (esferas[i] == null) continue;
            StartCoroutine(VoarEsfera(t, alvo, esferas[i], corEsfera, corRastro, tamanho, 1f / n));
            yield return new WaitForSeconds(0.08f);
        }
        yield return new WaitForSeconds(0.35f / FxVel(t));
    }

    /// <summary>
    /// Quanto a cauda continua depois do último osso, em comprimentos do osso anterior (medido na malha do Kyubimon:
    /// a ponta fica 0,8 a 0,99 osso depois do último; 0,9 fica na ponta sem sair dela).
    /// </summary>
    private const float PontaAlemDoOsso = 0.9f;

    /// <summary>
    /// As pontas das caudas do modelo: os últimos ossos de cada cadeia embaixo do osso raiz da cauda (J_tail_root;
    /// sem ele, os ossos "tail" sem filho) e onde fica a ponta, no espaço do osso (acompanha a cauda balançando).
    /// </summary>
    private List<(Transform osso, Vector3 ponta)> PontasDasCaudas()
    {
        var lista = new List<(Transform, Vector3)>();
        var raiz = AcharOsso("J_tail_root");
        var ossos = raiz != null ? raiz.GetComponentsInChildren<Transform>(true) : GetComponentsInChildren<Transform>(true);
        foreach (var o in ossos)
        {
            if (o == raiz || o.childCount > 0 || o.parent == null) continue;
            if (raiz == null && !o.name.ToLowerInvariant().Contains("tail")) continue;
            var ponta = o.position + (o.position - o.parent.position) * PontaAlemDoOsso;
            lista.Add((o, o.InverseTransformPoint(ponta)));
        }
        return lista;
    }

    /// <summary>Uma esfera de luz voando até o alvo (segue ele) com rastro, explodindo em luz.</summary>
    private IEnumerator VoarEsfera(Tecnica t, CriaturaArena alvo, GameObject esfera, Color cor, Color corRastro, float tamanho, float fracao)
    {
        var inicio = esfera.transform.position;
        var rastro = esfera.AddComponent<TrailRenderer>();
        rastro.time = 0.25f * Mathf.Clamp(t.RastroComprimento, 0.05f, 5f);
        rastro.startWidth = tamanho * 1.6f * Mathf.Min(t.Rastro, 5f) * EfeitosBatalha.Escala;
        rastro.endWidth = 0f;
        rastro.minVertexDistance = 0.02f;
        rastro.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaRastro(), true);
        rastro.colorGradient = new Gradient
        {
            colorKeys = new[] { new GradientColorKey(Color.Lerp(corRastro, Color.white, 0.6f), 0f), new GradientColorKey(corRastro, 1f) },
            alphaKeys = new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
        };
        rastro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        // Curva leve: sai um pouco para o lado em que está na formação e desce no alvo.
        var desvio = (inicio - Centro()).normalized * _altura * 0.6f;
        var fim = alvo != null ? alvo.Centro() : inicio;
        var controle = Vector3.Lerp(inicio, fim, 0.35f) + desvio;
        var tempo = Mathf.Clamp(Vector3.Distance(inicio, fim) / (Perto * 8f), 0.25f, 0.7f) / FxVel(t);
        for (float k = 0f; k < tempo && esfera != null; k += Time.deltaTime)
        {
            if (alvo != null && alvo.Vivo) fim = alvo.Centro();
            esfera.transform.position = Bezier(inicio, controle, fim, k / tempo);
            yield return null;
        }
        if (esfera != null)
        {
            esfera.transform.position = fim;
            _disparos.Remove(esfera);
            rastro.transform.SetParent(null, true);
            Destroy(esfera, rastro.time); // o rastro termina de sumir
            foreach (var r in esfera.GetComponentsInChildren<Renderer>()) if (!(r is TrailRenderer)) r.enabled = false;
        }
        Explosao(fim, tamanho * 3f, cor);
        if (alvo != null && alvo.Vivo && Vivo && alvo._estado != Estado.Esquivando) Acertar(alvo, t, fracao);
        else if (fracao >= 0.99f) Errou(alvo);
    }

    // ------------------------------------------------------------ Detonação (Testament)

    /// <summary>
    /// Detonação (Testament): luz dourada se junta em volta do Digimon e ele explode numa esfera dourada que cresce até
    /// cobrir a arena, com clarão e uma onda de choque dourada correndo pelo chão. Acerta o inimigo onde ele estiver
    /// quando a onda chegar. Cor = explosão (padrão dourado); Cor2 = onda de choque. Área = alcance da explosão.
    /// </summary>
    private IEnumerator EstiloDetonacao(Tecnica t, Color cor)
    {
        if (!Pronto()) yield break;
        var alvo = inimigo;
        var corExplosao = t.Cor ?? new Color(1f, 0.76f, 0.12f); // dourado forte
        var corOnda = t.Cor2 ?? Color.Lerp(corExplosao, Color.white, 0.3f);
        var centro = Centro();
        var chao = Chao(transform.position);
        // Opacidade da técnica vale para todas as partes (carga, clarão, faíscas, cúpula, anéis, onda, poeira).
        var opacidade = Mathf.Clamp(t.Opacidade, 0.05f, 5f);
        Color Op(Color c) { c.a = Mathf.Clamp01(c.a * opacidade); return c; }
        // Brilhos aditivos somam luz: além do alfa, a própria cor precisa diminuir.
        Color OpLuz(Color c) { var o = Mathf.Min(1f, opacidade); return new Color(c.r * o, c.g * o, c.b * o, Mathf.Clamp01(c.a * opacidade)); }

        // 1) Carga: luz se juntando em volta e um brilho crescendo nele.
        var carga = Mathf.Max(0.1f, 0.6f * FxMultCarga(t));
        EfeitosBatalha.Emitir("JuntandoLuz", centro, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = Op(Color.Lerp(corExplosao, Color.white, 0.4f)), Tamanho = _altura * 0.07f, Vida = 0.45f, Velocidade = -_altura * 3f, Taxa = 140f,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 1.4f, Duracao = carga, Esticar = 0.05f, Textura = EfeitosBatalha.Tex("spark_01")
        }, transform);
        var brilho = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), OpLuz(corExplosao), centro, 0.01f, aditivo: true);
        for (float k = 0f; k < carga; k += Time.deltaTime)
        {
            var p = k / carga;
            if (brilho != null) brilho.transform.localScale = Vector3.one * (_altura * 2.5f * p * (1f + Mathf.Sin(k * 40f) * 0.08f));
            yield return null;
        }
        if (!Vivo) { if (brilho != null) Destroy(brilho); yield break; }

        // 2) Explode: esfera dourada crescendo + clarão.
        var distancia = alvo != null ? (alvo.transform.position - transform.position).Plano().magnitude : Perto * 4f;
        var alcance = Mathf.Max(distancia + _altura, Perto * 6f) * FxArea(t);
        // Clarão em estrela dourado + faíscas em linhas saindo do centro (sem a explosão de fogo).
        var claroDourado = Color.Lerp(corExplosao, Color.white, 0.5f);
        var estrela = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("star_08"), OpLuz(claroDourado), centro, _altura * 1.5f, aditivo: true);
        EfeitosBatalha.AbrirESumirPlaca(estrela, _altura * 1.5f, _altura * 5f * FxTam(t), 0.4f);
        EfeitosBatalha.Emitir("RaiosDourados", centro, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = Op(claroDourado), Tamanho = _altura * 0.12f, Vida = 0.4f, Velocidade = _altura * 9f, Rajada = 40,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.1f, Duracao = 0.05f, Esticar = 0.08f, Textura = EfeitosBatalha.Tex("spark_01")
        });
        var clarao = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), OpLuz(claroDourado), centro, _altura * 3f, aditivo: true);
        EfeitosBatalha.AbrirESumirPlaca(clarao, _altura * 3f, alcance * 1.2f, 0.35f);
        if (brilho != null) Destroy(brilho);
        // Cúpula estilizada: borda clara, listras em redemoinho e partes vazadas (shader EsferaExplosao).
        var esfera = CriarEsferaEstilizada(corExplosao, out var matEsfera);
        if (matEsfera != null) matEsfera.SetFloat("_Alfa", opacidade);
        esfera.transform.position = centro;
        // Anéis de onda de choque no chão + poeira dourada correndo.
        for (var i = 0; i < 3; i++) AnelNoChao(chao, _altura * 0.5f, alcance * 2f, 0.55f + i * 0.12f, Op(new Color(corOnda.r, corOnda.g, corOnda.b, 0.9f)));
        EfeitosBatalha.Emitir("OndaDourada", chao + Vector3.up * _altura * 0.1f, Quaternion.Euler(90f, 0f, 0f), new EfeitosBatalha.Particulas
        {
            Cor = Op(corOnda), Tamanho = _altura * 0.18f, Vida = 0.55f, Velocidade = alcance / 0.55f, Rajada = 90,
            Forma = ParticleSystemShapeType.Circle, Raio = _altura * 0.3f, Duracao = 0.1f, Esticar = 0.04f
        });
        EfeitosBatalha.Poeira(chao, _altura * 1.2f, opacidade);
        VfxBatalha.Tocar("tremor", chao, Quaternion.identity, _altura * 2f);

        const float crescer = 0.8f;
        var acertou = false;
        for (float k = 0f; k < crescer; k += Time.deltaTime)
        {
            var p = k / crescer;
            var raio = alcance * (1f - (1f - p) * (1f - p)); // rápido no começo, desacelerando
            esfera.transform.localScale = Vector3.one * raio * 2f;
            // Cheia no começo; da metade em diante as listras vão se desfazendo até sumir.
            if (matEsfera != null) matEsfera.SetFloat("_Corte", Mathf.Clamp01((p - 0.45f) / 0.55f));
            else DefinirAlfa(esfera, Mathf.Min(1f, 0.88f * opacidade) * (1f - p * p * p));
            // A onda chegou no inimigo: acerta (onde quer que ele esteja na arena).
            if (!acertou && alvo != null && (alvo.transform.position - transform.position).Plano().magnitude <= raio)
            {
                acertou = true;
                if (alvo.Vivo && Vivo && alvo._estado != Estado.Esquivando)
                {
                    EfeitosBatalha.Impacto(alvo.Centro(), _altura * 0.6f * FxTam(t), corExplosao, true);
                    Acertar(alvo, t, 1f);
                }
                else Errou(alvo);
            }
            yield return null;
        }
        if (!acertou && alvo != null) Errou(alvo);
        Destroy(esfera);
    }

    // ------------------------------------------------------------ Espiral (Spiral Twister)

    /// <summary>
    /// Espiral (Spiral Twister): uma bola de fogo sai da boca e voa até o inimigo girando em hélice; o rastro de fogo
    /// desenha uma mola no ar. Cor = fogo (padrão verde); Cor2 = rastro. Quantidade = voltas da mola (padrão 4).
    /// Tamanho = bola e largura da mola; Velocidade = rapidez do voo.
    /// </summary>
    private IEnumerator EstiloEspiral(Tecnica t, Color cor)
    {
        var corFogo = t.Cor ?? new Color(0.3f, 0.95f, 0.35f);
        var corRastro = t.Cor2 ?? corFogo;
        var claro = Color.Lerp(corFogo, Color.white, 0.55f);
        var tam = _altura * 0.22f * FxTam(t);
        var carga = EfeitosBatalha.Carga(transform, PontoDisparoLocal(), tam * 1.6f, corFogo, 0.35f * FxMultCarga(t));
        yield return FxCarga(t, 0.35f);
        if (carga != null) Destroy(carga);
        if (!Pronto()) yield break;
        var alvo = inimigo;

        // Bola de fogo: brilho + miolo claro + chamas soltando atrás.
        var bola = new GameObject("BolaEspiral");
        var inicio = Boca();
        bola.transform.position = inicio;
        _disparos.Add(bola);
        foreach (var (tex, c, k) in new[] { ("light_01", corFogo, 2.2f), ("light_03", claro, 0.7f) })
        {
            var p = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex(tex), c, inicio, tam * k, aditivo: true);
            p.transform.SetParent(bola.transform, true);
        }
        // Fogo: labaredas verdes em pé por fora (mistura normal, mantém o verde) e um brilho verde-amarelado
        // somado por dentro (fraco, para brilhar sem estourar no branco).
        var amarelado = Color.Lerp(corFogo, new Color(0.85f, 1f, 0.3f), 0.6f);
        // Bola de fogo pronta (a mesma do Pepper Breath) tingida com a cor do fogo.
        VfxBatalha.Tocar("projetil_Fire", inicio, Quaternion.LookRotation(((alvo != null ? alvo.Centro() : inicio + transform.forward) - inicio).normalized), tam * 2.2f, bola.transform, corFogo);
        EfeitosBatalha.Emitir("MioloEspiral", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = amarelado * 0.55f, Tamanho = tam * 1.2f, Vida = 0.22f, Velocidade = tam * 0.3f, Taxa = 80f,
            Forma = ParticleSystemShapeType.Sphere, Raio = tam * 0.15f, Duracao = 3f, Gravidade = -0.5f, EmPe = true,
            Textura = TexturaChama(), Atlas = 2
        }, bola.transform);

        // Rastro largo de fogo + fio claro por dentro: juntos desenham a mola.
        var tempoRastro = 0.55f * Mathf.Clamp(t.RastroComprimento, 0.05f, 5f);
        var largura = tam * 1.5f * Mathf.Min(t.Rastro, 5f) * EfeitosBatalha.Escala;
        TrailRenderer Rastro(GameObject dono, float w, Color c0, Color c1, float a0)
        {
            var r = dono.AddComponent<TrailRenderer>();
            r.time = tempoRastro;
            r.startWidth = w;
            r.endWidth = w * 0.35f;
            r.minVertexDistance = 0.01f;
            r.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaRastro(), true);
            r.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(c0, 0f), new GradientColorKey(c1, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(a0, 0f), new GradientAlphaKey(a0 * 0.6f, 0.6f), new GradientAlphaKey(0f, 1f) }
            };
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }
        var fio = new GameObject("FioEspiral");
        fio.transform.SetParent(bola.transform, false);
        if (t.Rastro > 0.01f)
        {
            // Fogo desenhado: faixas com borda dura e tons chapados, ponta clara, rasgando em fiapos para trás.
            // A textura é branca com tons; o degradê pinta (verde-amarelado na ponta, verde, verde escuro no fim).
            var claroPonta = Color.Lerp(corRastro, new Color(0.95f, 1f, 0.7f), 0.75f);
            var fundo = Color.Lerp(corRastro, new Color(0.05f, 0.45f, 0.12f), 0.3f);
            var principal = Rastro(bola, largura * 1.05f, claroPonta, fundo, 1f);
            principal.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaFogoDesenho(), false);
            principal.textureMode = LineTextureMode.Stretch;
            principal.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(claroPonta, 0f), new GradientColorKey(corRastro, 0.3f), new GradientColorKey(fundo, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) }
            };
            principal.endWidth = largura * 0.45f;
            // Brilho fino e claro no meio (somado), como o miolo aceso da referência.
            var miolo = new GameObject("MioloEspiral");
            miolo.transform.SetParent(bola.transform, false);
            var luz = Rastro(miolo, largura * 0.22f, Color.Lerp(claroPonta, Color.white, 0.4f), corRastro, 0.9f);
            luz.time = tempoRastro * 0.45f;
            luz.sortingOrder = 3;
            principal.sortingOrder = 2;
            var amareladoRastro = claroPonta;
            // Brasas voando para cima.
            EfeitosBatalha.Emitir("BrasasMola", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
            {
                Cor = amareladoRastro, Tamanho = tam * 0.25f, Vida = tempoRastro * 1.3f, Velocidade = tam * 2.5f, Taxa = 70f,
                Forma = ParticleSystemShapeType.Sphere, Raio = tam * 0.3f, Duracao = 3f, Gravidade = -0.6f, Esticar = 0.04f,
                Textura = EfeitosBatalha.Tex("spark_04")
            }, bola.transform);
        }

        // Voo em hélice em volta da linha até o alvo (segue o alvo; o raio fecha no fim para acertar o centro).
        var voltas = FxQtd(t, 4);
        var raio = _altura * 0.3f * FxTam(t) * Mathf.Clamp(t.Diametro, 0.05f, 5f);
        var fim = alvo != null ? alvo.Centro() : inicio + transform.forward * Perto * 4f;
        var tempo = Mathf.Clamp(Vector3.Distance(inicio, fim) / (Perto * 5f), 0.55f, 1.2f) / FxVel(t);
        var giro0 = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        for (float k = 0f; k < tempo && bola != null; k += Time.deltaTime)
        {
            if (alvo != null && alvo.Vivo) fim = alvo.Centro();
            var s = k / tempo;
            var eixo = fim - inicio;
            var frente = eixo.sqrMagnitude > 1e-6f ? eixo.normalized : transform.forward;
            var lado = Vector3.Cross(Vector3.up, frente);
            lado = lado.sqrMagnitude > 1e-6f ? lado.normalized : transform.right;
            var cima = Vector3.Cross(frente, lado);
            var a = giro0 + s * voltas * Mathf.PI * 2f;
            // Diâmetro vai do inicial ao final; abre rapidinho na saída da boca e fecha no fim para acertar o centro.
            var abre = Mathf.Sin(Mathf.Clamp01(s / 0.08f) * Mathf.PI * 0.5f);
            var fecha = Mathf.Sin(Mathf.Clamp01((1f - s) / 0.12f) * Mathf.PI * 0.5f);
            var r = raio * Mathf.Lerp(t.DiametroInicio, t.DiametroFim, s) * abre * fecha;
            bola.transform.position = inicio + eixo * s + (lado * Mathf.Cos(a) + cima * Mathf.Sin(a)) * r;
            yield return null;
        }
        if (bola != null)
        {
            bola.transform.position = fim;
            _disparos.Remove(bola);
            foreach (var r in bola.GetComponentsInChildren<Renderer>()) if (!(r is TrailRenderer)) r.enabled = false;
            foreach (var ps in bola.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(bola, tempoRastro + 0.4f); // a mola termina de sumir
        }

        // Estouro de fogo verde no alvo.
        EfeitosBatalha.Emitir("EstouroEspiral", fim, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = corFogo, Tamanho = tam * 2f, Vida = 0.45f, Velocidade = tam * 6f, Rajada = 18,
            Forma = ParticleSystemShapeType.Sphere, Raio = tam * 0.5f, Duracao = 0.05f, Gravidade = -0.3f,
            Textura = EfeitosBatalha.Tex("flame_02"), Giro = 200f
        });
        if (alvo != null && alvo.Vivo && Vivo && alvo._estado != Estado.Esquivando)
        {
            EfeitosBatalha.Impacto(fim, tam * 2.2f, corFogo, true);
            Acertar(alvo, t, 1f);
        }
        else Errou(alvo);
        yield return new WaitForSeconds(0.15f);
    }

    // ------------------------------------------------------------ Penas (Meteor Wing)

    /// <summary>
    /// Penas (Meteor Wing): penas de fogo saem das asas (ossos J_wing*), abrem para fora e fazem uma curva até o
    /// inimigo, de ponta para a frente, com rastro de fogo. Sem ossos de asa, saem dos lados do corpo.
    /// Cor = penas (padrão fogo laranja); Cor2 = rastro. Quantidade = penas (padrão 8; o dano se divide).
    /// </summary>
    private IEnumerator EstiloPenas(Tecnica t, Color cor)
    {
        var corPena = t.Cor ?? new Color(1f, 0.55f, 0.12f);
        var corRastro = t.Cor2 ?? Color.Lerp(corPena, new Color(1f, 0.85f, 0.2f), 0.4f);
        var asas = new List<Transform>();
        foreach (var lado in new[] { "_L", "_R" })
            foreach (var parte in new[] { "B", "C", "D" })
            {
                var o = AcharOsso("J_wing" + parte + lado);
                if (o != null) asas.Add(o);
            }
        // Brilho de fogo juntando nas asas enquanto ele se prepara.
        foreach (var o in asas)
            EfeitosBatalha.Emitir("FogoAsa", o.position, Quaternion.identity, new EfeitosBatalha.Particulas
            {
                Cor = corPena, Tamanho = _altura * 0.12f, Vida = 0.35f, Velocidade = _altura * 0.15f, Taxa = 30f,
                Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.05f, Duracao = 0.4f * FxMultCarga(t), Gravidade = -0.2f,
                Textura = EfeitosBatalha.Tex("flame_02"), Giro = 150f
            }, o);
        yield return FxCarga(t, 0.4f);
        if (!Pronto()) yield break;
        var alvo = inimigo;
        var n = FxQtd(t, 8);
        var tam = _altura * 0.42f * FxTam(t) * (t.Forma == "dragao" ? 1.35f : 1f); // cabeça de dragão: um pouco maior que a pena
        for (var i = 0; i < n && Pronto(); i++)
        {
            Vector3 saida;
            Vector3 fora;
            if (asas.Count > 0)
            {
                var o = asas[(i * 3 + i / 2) % asas.Count]; // alterna asa e altura da asa
                saida = o.position;
                fora = (saida - Centro()).Plano();
            }
            else
            {
                var s = i % 2 == 0 ? -1f : 1f;
                saida = Centro() + transform.right * (s * _altura * 0.5f) + Vector3.up * (_altura * 0.2f);
                fora = transform.right * s;
            }
            fora = fora.sqrMagnitude > 1e-6f ? fora.normalized : transform.right;
            StartCoroutine(VoarPena(t, alvo, saida, fora, tam, corPena, corRastro, 1f / n));
            yield return new WaitForSeconds(0.06f / FxVel(t));
        }
        yield return new WaitForSeconds(0.3f);
    }

    /// <summary>Uma pena de fogo: sai para fora da asa e faz a curva até o alvo, de ponta para a frente.</summary>
    private IEnumerator VoarPena(Tecnica t, CriaturaArena alvo, Vector3 inicio, Vector3 fora, float tam, Color cor, Color corRastro, float fracao)
    {
        var pena = new GameObject("PenaFogo");
        pena.transform.position = inicio;
        _disparos.Add(pena);
        var placa = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(placa.GetComponent<Collider>());
        placa.name = "Pena";
        placa.transform.SetParent(pena.transform, false);
        var dragao = t.Forma == "dragao"; // forma=dragao (Dragon Wheel): cabeça de dragão de boca aberta, boca para a frente
        placa.transform.localScale = new Vector3(tam * (dragao ? 0.7f : 0.32f), tam, 1f) * EfeitosBatalha.Escala;
        var r = placa.GetComponent<Renderer>();
        r.material = Formas.MaterialSemLuz(Color.Lerp(cor, Color.white, 0.15f), dragao ? TexturaBocaDragao() : TexturaPena(), true);
        DuasFaces(r.material);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var brilho = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), cor, inicio, tam * 1.1f, aditivo: true);
        brilho.transform.SetParent(pena.transform, true);
        EfeitosBatalha.Emitir("ChamaPena", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = tam * 0.45f, Vida = 0.25f, Velocidade = tam * 0.3f, Taxa = 60f,
            Forma = ParticleSystemShapeType.Sphere, Raio = tam * 0.1f, Duracao = 3f, Gravidade = -0.2f,
            Textura = EfeitosBatalha.Tex("flame_02"), Giro = 150f
        }, pena.transform);
        if (t.Rastro > 0.01f)
        {
            var rastro = pena.AddComponent<TrailRenderer>();
            rastro.time = 0.22f * Mathf.Clamp(t.RastroComprimento, 0.05f, 5f);
            rastro.startWidth = tam * 0.3f * Mathf.Min(t.Rastro, 5f) * EfeitosBatalha.Escala;
            rastro.endWidth = 0f;
            rastro.minVertexDistance = 0.01f;
            rastro.sharedMaterial = EfeitosBatalha.MaterialDe(TexturaRastro(), true);
            rastro.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.Lerp(corRastro, Color.white, 0.3f), 0f), new GradientColorKey(corRastro, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
            };
            rastro.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Curva: abre para fora (e um pouco para cima) e desce no alvo.
        var fim = alvo != null ? alvo.Centro() : inicio + transform.forward * Perto * 4f;
        var desvio = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.2f, 0.3f), Random.Range(-0.3f, 0.3f)) * (alvo != null ? alvo._altura * 0.4f : 0f);
        var controle = inicio + fora * (_altura * 1.1f) + Vector3.up * (_altura * Random.Range(0.3f, 0.8f));
        var tempo = Mathf.Clamp(Vector3.Distance(inicio, fim) / (Perto * 7f), 0.35f, 0.9f) / FxVel(t);
        var anterior = inicio;
        var cam = Camera.main;
        for (float k = 0f; k < tempo && pena != null; k += Time.deltaTime)
        {
            if (alvo != null && alvo.Vivo) fim = alvo.Centro() + desvio;
            var pos = Bezier(inicio, controle, fim, k / tempo);
            var dir = pos - anterior;
            if (dir.sqrMagnitude > 1e-8f)
            {
                // Ponta (eixo Y da placa) para onde voa; a face virada para a câmera.
                var paraCam = cam != null ? cam.transform.position - pos : -transform.forward;
                var normal = Vector3.ProjectOnPlane(paraCam, dir.normalized);
                if (normal.sqrMagnitude > 1e-6f) pena.transform.rotation = Quaternion.LookRotation(-normal.normalized, dir.normalized);
            }
            pena.transform.position = pos;
            anterior = pos;
            yield return null;
        }
        if (pena != null)
        {
            pena.transform.position = fim;
            _disparos.Remove(pena);
            foreach (var x in pena.GetComponentsInChildren<Renderer>()) if (!(x is TrailRenderer)) x.enabled = false;
            foreach (var ps in pena.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(pena, 0.5f);
        }
        EfeitosBatalha.Emitir("EstouroPena", fim, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = tam * 0.6f, Vida = 0.3f, Velocidade = tam * 3f, Rajada = 8,
            Forma = ParticleSystemShapeType.Sphere, Raio = tam * 0.1f, Duracao = 0.05f, Gravidade = -0.2f,
            Textura = EfeitosBatalha.Tex("flame_02"), Giro = 200f
        });
        if (alvo != null && alvo.Vivo && Vivo && alvo._estado != Estado.Esquivando) Acertar(alvo, t, fracao);
        else if (fracao >= 0.99f) Errou(alvo);
    }

    private static Texture2D _texFogoDesenho;

    /// <summary>
    /// Rastro de fogo desenhado (estilo cartoon): u = ao longo do rastro (0 = ponta/bola, 1 = fim), v = largura.
    /// Faixas de fogo com borda dura e três tons chapados (borda escura, corpo, veios claros), ponta quase toda
    /// clara e cheia, rasgando em fiapos soltos para o fim. Branco com tons, para o degradê do rastro pintar.
    /// </summary>
    private static Texture2D TexturaFogoDesenho()
    {
        if (_texFogoDesenho != null) return _texFogoDesenho;
        const int w = 512, h = 64;
        _texFogoDesenho = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FogoDesenho" };
        for (var x = 0; x < w; x++)
        {
            var u = (x + 0.5f) / w;
            for (var y = 0; y < h; y++)
            {
                var v = (y + 0.5f) / h * 2f - 1f; // -1..1 (0 = meio)
                // Faixas: ruído esticado ao longo do rastro (fiapos compridos).
                var faixa = Mathf.PerlinNoise(u * 6f + 1.3f, v * 4.2f + 4.1f) * 0.65f + Mathf.PerlinNoise(u * 17f + 8.7f, v * 7f + 2.2f) * 0.35f;
                // Mais cheio no meio e na ponta; vai abrindo buracos e se rasgando para o fim.
                var meio = 1f - Mathf.Abs(v) / Mathf.Lerp(1f, 0.75f, u);
                var cobertura = faixa + meio * 0.4f - 0.5f - u * 0.4f + (1f - Borda(0f, 0.1f, u)) * 0.45f;
                var alfa = Borda(0f, 0.035f, cobertura) * Borda(0f, 0.04f, 1f - u); // borda dura (desenho)
                if (meio <= 0f) alfa = 0f;
                // Tons chapados: borda escura, corpo, veios claros por dentro.
                var veio = Mathf.PerlinNoise(u * 14f + 21.5f, v * 3.5f + 11.9f);
                var tom = cobertura < 0.08f ? 0.72f : (veio > 0.55f && cobertura > 0.15f ? 1f : 0.88f);
                tom = Mathf.Lerp(1f, tom, Borda(0.03f, 0.14f, u)); // ponta clara
                _texFogoDesenho.SetPixel(x, y, new Color(tom, tom, tom, alfa));
            }
        }
        _texFogoDesenho.Apply();
        return _texFogoDesenho;
    }

    private static Texture2D _texChama;

    /// <summary>
    /// Labaredas desenhadas (folha 2x2, quatro formatos): bolo de fogo cheio com borda rasgada pelo ruído, mais claro
    /// no miolo e puxado para cima como chama. Branco, para tingir de qualquer cor (fogo verde, azul...).
    /// </summary>
    private static Texture2D TexturaChama()
    {
        if (_texChama != null) return _texChama;
        const int celula = 128, n = celula * 2;
        _texChama = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Chama" };
        for (var cy = 0; cy < 2; cy++)
            for (var cx = 0; cx < 2; cx++)
            {
                var semente = (cx + cy * 2) * 17.3f;
                for (var y = 0; y < celula; y++)
                    for (var x = 0; x < celula; x++)
                    {
                        var u = (x + 0.5f) / celula * 2f - 1f;
                        var v = (y + 0.5f) / celula * 2f - 1f;
                        // Forma de gota de chama: mais larga embaixo, afinando para cima.
                        var largura = Mathf.Lerp(0.95f, 0.6f, Mathf.Clamp01((v + 1f) * 0.5f));
                        var r = Mathf.Sqrt((u / largura) * (u / largura) + (v * 0.85f) * (v * 0.85f));
                        // Ruído em camadas (subindo) para rasgar a borda e dar textura por dentro.
                        var ruido = 0f; var amp = 0.5f; var freq = 2.2f;
                        for (var o = 0; o < 4; o++)
                        {
                            ruido += Mathf.PerlinNoise(semente + u * freq + 3.1f, semente + v * freq * 1.4f - o * 1.7f) * amp;
                            amp *= 0.5f; freq *= 2.1f;
                        }
                        var corpo = (1f - r) * 1.2f + (ruido - 0.47f) * 0.8f;
                        var alfa = Borda(0f, 0.55f, corpo) * 0.9f;
                        var claro = Mathf.Lerp(0.7f, 1f, Borda(0.3f, 0.9f, corpo));
                        _texChama.SetPixel(cx * celula + x, cy * celula + y, new Color(claro, claro, claro, alfa));
                    }
            }
        _texChama.Apply();
        return _texChama;
    }

    private static Texture2D _texPena;

    /// <summary>Pena desenhada (ponta para cima): haste no meio, bandeira com farpas inclinadas e base mais fina. Branca, para tingir.</summary>
    private static Texture2D TexturaPena()
    {
        if (_texPena != null) return _texPena;
        const int w = 64, h = 192;
        _texPena = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Pena" };
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var v = (y + 0.5f) / h;              // 0 = base, 1 = ponta
                var u = (x + 0.5f) / w * 2f - 1f;    // -1..1 (0 = haste)
                // Largura da bandeira ao longo da pena: começa depois do cálamo, mais larga no meio, ponta fina.
                var larg = v < 0.12f ? 0f : Mathf.Pow(Mathf.Sin(Mathf.Clamp01((v - 0.12f) / 0.88f) * Mathf.PI), 0.65f) * 0.92f;
                larg *= u < 0f ? 0.85f : 1f;         // um lado um pouco mais estreito (pena de verdade é assimétrica)
                var dentro = 1f - Borda(larg - 0.08f, larg, Mathf.Abs(u));
                // Farpas: listras inclinadas que vão da haste para fora, com alguns cortes na borda.
                var farpa = 0.75f + 0.25f * Mathf.Sin((v * 38f - Mathf.Abs(u) * 6f) * Mathf.PI);
                var corte = Mathf.Abs(u) > larg * 0.7f && Mathf.Sin(v * 9f * Mathf.PI + (u > 0 ? 1.3f : 0f)) > 0.85f ? 0f : 1f;
                var haste = 1f - Borda(0.035f, 0.07f, Mathf.Abs(u));
                var calamo = v < 0.14f ? haste : 0f;
                var alfa = Mathf.Max(dentro * farpa * corte, Mathf.Max(haste * (v < 0.97f ? 1f : 0f), calamo));
                // Mais clara na haste e no centro (brilho), escurecendo um pouco para a borda.
                var claro = Mathf.Lerp(0.75f, 1f, Mathf.Max(haste, 1f - Mathf.Abs(u) / Mathf.Max(0.01f, larg)));
                _texPena.SetPixel(x, y, new Color(claro, claro, claro, Mathf.Clamp01(alfa)));
            }
        _texPena.Apply();
        return _texPena;
    }

    private static Texture2D _texDragao;

    /// <summary>
    /// Cabeça de dragão de boca aberta, de lado, com a boca para cima (a ponta da placa = para onde voa): mandíbula de
    /// cima com o focinho e a narina, mandíbula de baixo, dentes nas duas, olho, chifres para trás e a nuca em labaredas.
    /// Branca com tons, para tingir (fogo azul do Dragon Wheel).
    /// </summary>
    public static Texture2D TexturaBocaDragao()
    {
        if (_texDragao != null) return _texDragao;
        const int w = 128, h = 192;
        _texDragao = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "BocaDragao" };
        // Distância de um ponto a um segmento (para os chifres).
        float Segmento(Vector2 p, Vector2 a, Vector2 b, out float s)
        {
            var ab = b - a;
            s = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * s);
        }
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var v = (y + 0.5f) / h;           // 0 = nuca, 1 = ponta da boca
                var u = (x + 0.5f) / w * 2f - 1f; // -1..1 (+ = mandíbula de cima)
                // Em medidas de verdade (a placa tem 0,7 de largura para 1 de altura): X = -0,35..0,35, Y = 0..1.
                var p = new Vector2(u * 0.35f, v);
                // Mandíbula: cápsula afinando da base até a ponta. Dente: serrilha logo do lado de dentro dela (virado para a boca).
                bool Mandibula(Vector2 a, Vector2 b, float grossa, float fina, float ladoDentro, out bool dente)
                {
                    var d = Segmento(p, a, b, out var s);
                    var e = Mathf.Lerp(grossa, fina, s);
                    var ab = b - a;
                    var lado = ab.x * (p.y - a.y) - ab.y * (p.x - a.x); // > 0: à esquerda de quem vai de a para b
                    var serra = 1f - Mathf.Abs(Mathf.Repeat(s * 7f, 1f) * 2f - 1f);
                    dente = d >= e && d < e + 0.05f * serra && s > 0.12f && s < 0.9f && lado * ladoDentro > 0f;
                    return d < e;
                }
                // Cima (+X) mais comprida, baixo (-X) mais curta; abertas em V, a boca entre elas.
                var mandCima = Mandibula(new Vector2(0.07f, 0.44f), new Vector2(0.22f, 0.97f), 0.12f, 0.035f, 1f, out var denteCima);
                var mandBaixo = Mandibula(new Vector2(-0.07f, 0.44f), new Vector2(-0.26f, 0.85f), 0.09f, 0.03f, -1f, out var denteBaixo);
                // Crânio atrás da boca, com a nuca rasgada em labaredas.
                var dx = (p.x - 0.02f) / 0.25f; var dy = (v - 0.32f) / 0.22f;
                var cranio = dx * dx + dy * dy < 1f && v > 0.1f + 0.06f * Mathf.Abs(Mathf.Sin(p.x * 38f + 0.6f));
                // Chifres para trás (em cima) e a crina (embaixo), afinando para a ponta.
                var chifre = false;
                foreach (var (a, b, e) in new[]
                         {
                             (new Vector2(0.12f, 0.4f), new Vector2(0.34f, 0.05f), 0.045f),
                             (new Vector2(0.2f, 0.42f), new Vector2(0.34f, 0.24f), 0.03f),
                             (new Vector2(-0.16f, 0.3f), new Vector2(-0.33f, 0.1f), 0.035f),
                         })
                    if (Segmento(p, a, b, out var s) < Mathf.Lerp(e, 0.004f, s)) chifre = true;
                var corpo = mandCima || mandBaixo || cranio || chifre;
                var dente = !corpo && (denteCima || denteBaixo);
                var alfa = corpo || dente ? 1f : 0f;
                var tom = 0.82f;
                if (dente) tom = 1f;
                else if (corpo)
                {
                    // Veios claros (fogo desenhado), olho, sobrancelha e narina escuros.
                    var veio = Mathf.PerlinNoise(p.x * 20f + 3.3f, v * 9f + 1.7f);
                    tom = veio > 0.6f ? 1f : 0.85f;
                    if (Vector2.Distance(p, new Vector2(0.09f, 0.5f)) < 0.028f) tom = 0.2f;
                    if (Vector2.Distance(p, new Vector2(0.18f, 0.9f)) < 0.013f) tom = 0.3f;
                    if (Segmento(p, new Vector2(0.03f, 0.545f), new Vector2(0.16f, 0.53f), out _) < 0.01f) tom = 0.35f;
                }
                _texDragao.SetPixel(x, y, new Color(tom, tom, tom, alfa));
            }
        _texDragao.Apply();
        return _texDragao;
    }

    private static Texture2D _texListras;
    private static Shader _shaderEsfera;

    /// <summary>
    /// Esfera com o shader EsferaExplosao (borda clara, listras em redemoinho, corte que desfaz). Sem o shader, a
    /// esfera translúcida simples. <paramref name="mat"/> = o material (para animar o corte), ou null.
    /// </summary>
    private static GameObject CriarEsferaEstilizada(Color cor, out Material mat)
    {
        mat = null;
        if (_shaderEsfera == null) _shaderEsfera = Resources.Load<Shader>("Shaders/EsferaExplosao");
        if (_shaderEsfera == null) return CriarEsferaDeLuz(cor, 0.88f);
        var e = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(e.GetComponent<Collider>());
        e.name = "EsferaExplosao";
        mat = new Material(_shaderEsfera);
        mat.SetTexture("_Ruido", TexturaListras());
        mat.SetColor("_Cor", cor);
        mat.SetColor("_CorBorda", Color.Lerp(cor, new Color(1f, 0.98f, 0.85f), 0.75f));
        // Listras num dourado mais fundo (sem cair no marrom/laranja de fogo).
        mat.SetColor("_CorEscura", Color.Lerp(cor, new Color(0.85f, 0.66f, 0.2f), 0.6f));
        mat.SetColor("_Cor", Color.Lerp(cor, new Color(1f, 0.93f, 0.6f), 0.35f));
        var r = e.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        e.transform.localScale = Vector3.one * 0.01f;
        return e;
    }

    /// <summary>Ruído em listras que se repete sem emenda (para a esfera girar sem costura).</summary>
    private static Texture2D TexturaListras()
    {
        if (_texListras != null) return _texListras;
        const int L = 256, A = 128;
        _texListras = new Texture2D(L, A, TextureFormat.R8, true) { wrapMode = TextureWrapMode.Repeat, name = "Listras" };
        var rnd = new System.Random(7);
        // Valores aleatórios em grades que dão a volta (períodos divisores do tamanho = sem emenda).
        float[,] Grade(int px, int py) { var g = new float[px, py]; for (var x = 0; x < px; x++) for (var y = 0; y < py; y++) g[x, y] = (float)rnd.NextDouble(); return g; }
        float Amostra(float[,] g, int px, int py, float u, float v)
        {
            var fx = u * px; var fy = v * py;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            float tx = fx - x0, ty = fy - y0;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            int x1 = (x0 + 1) % px, y1 = (y0 + 1) % py; x0 %= px; y0 %= py;
            return Mathf.Lerp(Mathf.Lerp(g[x0, y0], g[x1, y0], tx), Mathf.Lerp(g[x0, y1], g[x1, y1], tx), ty);
        }
        // Esticado na horizontal (listras) + oitavas menores para o detalhe.
        var oitavas = new[] { (6, 10, 0.5f), (12, 20, 0.28f), (24, 40, 0.14f), (48, 64, 0.08f) };
        var grades = new float[oitavas.Length][,];
        for (var o = 0; o < oitavas.Length; o++) grades[o] = Grade(oitavas[o].Item1, oitavas[o].Item2);
        var pix = new Color32[L * A];
        for (var y = 0; y < A; y++)
            for (var x = 0; x < L; x++)
            {
                float u = x / (float)L, v = y / (float)A, s = 0f;
                // Torce um pouco (redemoinho): desloca u conforme v.
                var uTorcido = Mathf.Repeat(u + Mathf.Sin(v * Mathf.PI * 2f) * 0.08f, 1f);
                for (var o = 0; o < oitavas.Length; o++) s += Amostra(grades[o], oitavas[o].Item1, oitavas[o].Item2, uTorcido, v) * oitavas[o].Item3;
                var b = (byte)Mathf.Clamp(Mathf.RoundToInt(s * 255f), 0, 255);
                pix[y * L + x] = new Color32(b, b, b, 255);
            }
        _texListras.SetPixels32(pix);
        _texListras.Apply(true);
        return _texListras;
    }

    /// <summary>Esfera translúcida sem luz, visível por dentro e por fora (para explosões em volta do Digimon).</summary>
    private static GameObject CriarEsferaDeLuz(Color cor, float alfa)
    {
        var e = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(e.GetComponent<Collider>());
        e.name = "EsferaExplosao";
        var r = e.GetComponent<Renderer>();
        r.material = Formas.MaterialSemLuz(new Color(cor.r, cor.g, cor.b, alfa), null, true);
        DuasFaces(r.material);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        e.transform.localScale = Vector3.one * 0.01f;
        return e;
    }

    private static void DefinirAlfa(GameObject go, float alfa)
    {
        var r = go != null ? go.GetComponent<Renderer>() : null;
        if (r == null) return;
        var c = r.material.color;
        c.a = alfa;
        r.material.color = c;
        if (r.material.HasProperty("_BaseColor")) r.material.SetColor("_BaseColor", c);
    }

    // ------------------------------------------------------------ Torpedo (chifre sólido em parábola)

    /// <summary>Cor do chifre quando a técnica não tem cor própria (marrom escuro, como o chifre do Ikkakumon).</summary>
    private static readonly Color CorChifre = new Color(0.45f, 0.26f, 0.22f);

    /// <summary>
    /// Harpoon Torpedo: o chifre sai disparado da boca, sobe e desce em parábola sempre apontando para onde vai,
    /// soltando fumaça e uma chaminha por trás, e explode em água onde cair. Acerta se o alvo ainda estiver ali
    /// (dá para fugir andando). Coluna Cor = cor do chifre; o estouro usa a cor do elemento.
    /// </summary>
    private IEnumerator EstiloTorpedo(Tecnica t, Color cor)
    {
        yield return FxCarga(t, 0.35f);
        if (!Pronto()) yield break;
        var n = FxQtd(t, 1);
        for (var i = 0; i < n && Pronto(); i++)
        {
            StartCoroutine(VoarTorpedo(t, n));
            if (i < n - 1) yield return new WaitForSeconds(0.18f);
        }
        yield return new WaitForSeconds(0.25f);
    }

    private IEnumerator VoarTorpedo(Tecnica t, int total, bool missil = false, Vector3? saida = null)
    {
        if (!InimigoVivo) yield break;
        var alvo = inimigo;
        var inicio = saida ?? Boca();
        var comprimento = _altura * (missil ? 0.75f : 0.6f) * FxTam(t);
        var torpedo = missil ? CriarMissil(t.Cor ?? new Color(0.62f, 0.66f, 0.72f), comprimento) : CriarChifre(t.Cor ?? CorChifre, comprimento);
        torpedo.name = "Torpedo_" + t.Nome;
        torpedo.transform.position = inicio;
        var paraAlvo = alvo.Centro() - inicio;
        torpedo.transform.rotation = Quaternion.LookRotation(paraAlvo.sqrMagnitude > 1e-6f ? paraAlvo + Vector3.up * paraAlvo.magnitude * 0.6f : transform.forward);
        _disparos.Add(torpedo);

        // Fumaça e chaminha saindo da base do chifre (simuladas no mundo: o rastro fica para trás).
        var fumaca = t.SemFumaca ? null : EfeitosBatalha.Emitir("FumacaTorpedo", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = t.Cor2.HasValue ? new Color(t.Cor2.Value.r, t.Cor2.Value.g, t.Cor2.Value.b, 0.8f) : new Color(0.9f, 0.9f, 0.9f, 0.8f), Tamanho = comprimento * 0.45f, Vida = 0.7f, Velocidade = comprimento * 0.15f,
            Taxa = 75f, Forma = ParticleSystemShapeType.Sphere, Raio = comprimento * 0.06f, Duracao = 5f, Crescer = true,
            Gravidade = -0.03f, Textura = EfeitosBatalha.Tex("poeira_atlas"), Atlas = 3, Fumaca = true, Giro = 60f
        }, torpedo.transform);
        var chama = EfeitosBatalha.Emitir("ChamaTorpedo", inicio, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = new Color(1f, 0.72f, 0.3f), Tamanho = comprimento * 0.35f, Vida = 0.1f, Velocidade = 0f, Taxa = 70f,
            Forma = ParticleSystemShapeType.Sphere, Raio = comprimento * 0.03f, Duracao = 5f, Textura = EfeitosBatalha.Tex("flame_01")
        }, torpedo.transform);

        // Para onde vai: onde o alvo deve estar quando chegar (quem é esperto mira na frente).
        var tempo = Mathf.Clamp(DistanciaAte(alvo) / (Perto * (missil ? 7f : 5f)), missil ? 0.35f : 0.5f, 1.2f) / FxVel(t);
        var destino = alvo.transform.position + new Vector3(alvo._velocidade.x, 0f, alvo._velocidade.z) * tempo * EspertezaLonge;
        if (total > 1) destino += Random.insideUnitSphere.Plano() * Perto * 0.6f;
        destino += Vector3.up * alvo._altura * 0.35f;
        var altura = missil ? Vector3.Distance(inicio.Plano(), destino.Plano()) * 0.12f + _altura * 0.2f
            : Mathf.Max(_altura * 0.8f, Vector3.Distance(inicio.Plano(), destino.Plano()) * 0.35f);
        var anterior = inicio;
        for (float k = 0f; k < tempo && torpedo != null; k += Time.deltaTime)
        {
            var p = k / tempo;
            var pos = Vector3.Lerp(inicio, destino, p) + Vector3.up * (altura * 4f * p * (1f - p));
            torpedo.transform.position = pos;
            var dir = pos - anterior;
            if (dir.sqrMagnitude > 1e-8f) torpedo.transform.rotation = Quaternion.LookRotation(dir);
            anterior = pos;
            yield return null;
        }
        var fim = torpedo != null ? torpedo.transform.position : destino;
        foreach (var ps in new[] { fumaca, chama })
            if (ps != null)
            {
                ps.transform.SetParent(null, true);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        if (torpedo != null) { _disparos.Remove(torpedo); Destroy(torpedo); }

        // Estouro onde caiu (torpedo: água do elemento; míssil: explosão de fogo maior).
        var corElemento = t.Cor3 ?? (missil ? new Color(1f, 0.55f, 0.15f) : CorDoElemento(t.Atributo)); // terceira cor = estouro
        Explosao(fim, _altura * (missil ? 1.3f : 0.8f) * FxTam(t), corElemento);
        if (missil) EfeitosBatalha.Poeira(Chao(fim), _altura * 0.9f);
        AnelNoChao(Chao(fim), _altura * 0.3f, Perto * 2.5f * FxArea(t), 0.4f, corElemento);
        if (alvo != null && alvo.Vivo && Vivo && alvo._estado != Estado.Esquivando &&
            Vector3.Distance(alvo.Centro(), fim) <= (alvo._altura * 0.5f + comprimento * 0.4f + Perto * 0.3f) * FxArea(t))
            Acertar(alvo, t, 1f / total);
        else if (total == 1) Errou(alvo);
    }

    private static Texture2D _texRastro;

    /// <summary>Textura do rastro: cheia no comprimento, suave só nas bordas (o brilho redondo sumia perto da bola).</summary>
    private static Texture2D TexturaRastro()
    {
        if (_texRastro != null) return _texRastro;
        const int alto = 32;
        _texRastro = new Texture2D(4, alto, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Rastro" };
        for (var y = 0; y < alto; y++)
        {
            var v = Mathf.Abs(y / (alto - 1f) * 2f - 1f);
            var a = Mathf.SmoothStep(1f, 0f, v);
            for (var x = 0; x < 4; x++) _texRastro.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        _texRastro.Apply();
        return _texRastro;
    }

    private static Mesh _malhaChifre;
    private static readonly Dictionary<Color, Material> _matChifre = new Dictionary<Color, Material>();

    /// <summary>Chifre 3D: a base fica na origem e a ponta em +Z (comprimento <paramref name="comprimento"/>).</summary>
    private static GameObject CriarChifre(Color cor, float comprimento)
    {
        var go = new GameObject("Chifre");
        go.AddComponent<MeshFilter>().sharedMesh = MalhaChifre();
        var r = go.AddComponent<MeshRenderer>();
        if (!_matChifre.TryGetValue(cor, out var m) || m == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(shader) { name = "Chifre", color = cor };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.55f);
            _matChifre[cor] = m;
        }
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.localScale = Vector3.one * comprimento;
        return go;
    }

    /// <summary>Cone comprido de 1 de comprimento, com sulcos em espiral e a ponta curvada para cima, fechado na base.</summary>
    private static Mesh MalhaChifre()
    {
        if (_malhaChifre != null) return _malhaChifre;
        const int aneis = 16, lados = 18;
        const float raioBase = 0.2f;
        var vs = new List<Vector3>();
        var tris = new List<int>();
        for (var i = 0; i <= aneis; i++)
        {
            var z = i / (float)aneis;
            var raio = raioBase * Mathf.Pow(1f - z, 0.8f);
            var curva = 0.1f * z * z; // ponta levemente para cima
            for (var j = 0; j <= lados; j++)
            {
                var a = j / (float)lados * Mathf.PI * 2f;
                var sulco = 1f + 0.06f * Mathf.Sin(a * 3f + z * 14f); // espiral
                vs.Add(new Vector3(Mathf.Cos(a) * raio * sulco, Mathf.Sin(a) * raio * sulco + curva, z));
            }
        }
        for (var i = 0; i < aneis; i++)
            for (var j = 0; j < lados; j++)
            {
                var a = i * (lados + 1) + j;
                var b = a + lados + 1;
                tris.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
        // Tampa da base.
        var centro = vs.Count;
        vs.Add(Vector3.zero);
        var borda = vs.Count;
        for (var j = 0; j <= lados; j++) vs.Add(vs[j]);
        for (var j = 0; j < lados; j++) tris.AddRange(new[] { centro, borda + j + 1, borda + j });
        _malhaChifre = new Mesh { name = "Chifre" };
        _malhaChifre.SetVertices(vs);
        _malhaChifre.SetTriangles(tris, 0);
        _malhaChifre.RecalculateNormals();
        _malhaChifre.RecalculateBounds();
        return _malhaChifre;
    }

    // ------------------------------------------------------------ Ajustes da técnica (Vitrine de técnicas)

    /// <summary>Tamanho do efeito/projétil (1 = normal).</summary>
    private static float FxTam(Tecnica t) => Mathf.Clamp(t.Escala, 0.1f, 4f);
    /// <summary>Área/alcance do acerto (1 = normal).</summary>
    private static float FxArea(Tecnica t) => Mathf.Clamp(t.Area, 0.1f, 5f);
    /// <summary>Velocidade do projétil/efeito (1 = normal).</summary>
    private static float FxVel(Tecnica t) => Mathf.Clamp(t.Velocidade, 0.1f, 5f);
    /// <summary>Tempo de preparação (1 = normal, 0 = sai na hora).</summary>
    private static float FxMultCarga(Tecnica t) => Mathf.Clamp(t.Carga, 0f, 5f);
    /// <summary>Quantidade de tiros/ondas/cortes (0 na técnica = o padrão do estilo).</summary>
    private static int FxQtd(Tecnica t, int padrao) => t.Quantidade > 0 ? Mathf.Min(t.Quantidade, 30) : padrao;
    /// <summary>Espera da preparação já com o ajuste de tempo.</summary>
    private static object FxCarga(Tecnica t, float segundos)
    {
        var s = segundos * FxMultCarga(t);
        return s > 0.001f ? new WaitForSeconds(s) : null;
    }

    // ------------------------------------------------------------ Peças

    /// <summary>Ainda dá para continuar o ataque? (não cambaleou, não caiu, o inimigo está vivo)</summary>
    private bool Pronto() => Vivo && _estado == Estado.Agindo && InimigoVivo;

    private Vector3 Boca() => transform.TransformPoint(PontoDisparoLocal() / Escala);

    /// <summary>De onde sai o disparo: a boca de verdade com "origem=boca", senão o ponto genérico.</summary>
    private Vector3 Saida(Tecnica t) => t != null && t.Origem == "boca" ? PontoDaBoca() : Boca();

    /// <summary>O mesmo ponto como deslocamento girado (para EfeitosBatalha.Carga).</summary>
    private Vector3 SaidaLocal(Tecnica t) => t != null && t.Origem == "boca" ? Quaternion.Inverse(transform.rotation) * (PontoDaBoca() - transform.position) : PontoDisparoLocal();

    /// <summary>
    /// A boca de verdade (ajuste "origem=boca"): o ponto mais à frente da malha perto do osso da cabeça (o focinho),
    /// um pouco recuado e na altura entre a cabeça e o queixo. Sem osso de cabeça, o ponto genérico (Boca()).
    /// </summary>
    private Vector3 PontoDaBoca()
    {
        Transform cabeca = null, queixo = null;
        foreach (var o in GetComponentsInChildren<Transform>())
        {
            var n = o.name.ToLowerInvariant();
            if (queixo == null && (n.Contains("jaw") || n.Contains("chin") || n.Contains("mouth"))) queixo = o;
            if (cabeca == null && (n.EndsWith("head") || n.EndsWith("haed") || n.Contains("_head"))) cabeca = o; // (alguns modelos têm "J_haed")
        }
        if (cabeca == null && queixo != null) cabeca = queixo.parent;
        if (cabeca == null) return Boca();

        // Ponta do focinho: o vértice mais à frente dentro de um raio da cabeça.
        var h = cabeca.position;
        var raio = _altura * 0.45f;
        var frente = transform.forward;
        var ponta = h;
        var melhor = float.MinValue;
        var malha = new UnityEngine.Mesh();
        foreach (var sm in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!sm.enabled || !sm.gameObject.activeInHierarchy || sm.sharedMesh == null) continue;
            sm.BakeMesh(malha, true);
            var vs = malha.vertices;
            var m = sm.transform.localToWorldMatrix;
            for (var i = 0; i < vs.Length; i += 3) // um a cada três basta
            {
                var w = m.MultiplyPoint3x4(vs[i]);
                if ((w - h).sqrMagnitude > raio * raio) continue;
                var d = Vector3.Dot(w - h, frente);
                if (d > melhor) { melhor = d; ponta = w; }
            }
        }
        if (Application.isPlaying) Destroy(malha); else DestroyImmediate(malha);
        var boca = Vector3.Lerp(h, ponta, 0.85f);
        if (queixo != null) boca.y = Mathf.Lerp(boca.y, queixo.position.y, 0.5f);
        return boca;
    }

    private Vector3 Chao(Vector3 p) => new Vector3(p.x, transform.position.y, p.z);

    private void Acertar(CriaturaArena alvo, Tecnica t, float fracao)
    {
        if (alvo != null && alvo.Vivo && Vivo) alvo.ReceberGolpe(this, t, fracao);
    }

    private static void Errou(CriaturaArena alvo)
    {
        if (alvo != null && alvo.Vivo) TextoDeBatalha.Mostrar(alvo.Topo(), "Miss", TextoDeBatalha.CorDefesa, 48f);
    }

    private static bool Dentro(CriaturaArena alvo, Vector3 ponto, float raio)
    {
        if (alvo == null || !alvo.Vivo) return false;
        var d = alvo.transform.position - ponto;
        d.y = 0;
        return d.magnitude <= raio + alvo._altura * 0.25f;
    }

    private static float DistanciaAoSegmento(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
        return Vector3.Distance(p, a + ab * t);
    }

    private static Vector3[] Ziguezague(Vector3 a, Vector3 b, int partes, float amplitude)
    {
        var pontos = new Vector3[partes + 1];
        var dir = (b - a).normalized;
        var lado = Vector3.Cross(dir, Vector3.up).normalized;
        var cima = Vector3.Cross(lado, dir).normalized;
        for (var i = 0; i <= partes; i++)
        {
            var p = Vector3.Lerp(a, b, i / (float)partes);
            if (i > 0 && i < partes) p += lado * Random.Range(-amplitude, amplitude) + cima * Random.Range(-amplitude, amplitude) * 0.6f;
            pontos[i] = p;
        }
        return pontos;
    }

    /// <summary>Pontos de um corte em arco na frente do alvo (inclinado em <paramref name="angulo"/> graus).</summary>
    private Vector3[] Arco(Vector3 centro, float raio, float angulo)
    {
        var pontos = new Vector3[12];
        var giro = Quaternion.AngleAxis(angulo, transform.forward);
        for (var i = 0; i < pontos.Length; i++)
        {
            var a = Mathf.Lerp(-70f, 70f, i / (pontos.Length - 1f)) * Mathf.Deg2Rad;
            var local = transform.right * Mathf.Sin(a) * raio + Vector3.up * Mathf.Cos(a) * raio * 0.6f - transform.forward * raio * 0.3f;
            pontos[i] = centro + giro * local;
        }
        return pontos;
    }

    /// <summary>Explosão com partículas (esfera gigante, meteoros).</summary>
    private static void Explosao(Vector3 ponto, float tamanho, Color cor)
    {
        EfeitosBatalha.Impacto(ponto, tamanho, cor, true);
        VfxBatalha.Tocar("explosao", ponto, Quaternion.identity, tamanho);
        // Bolas de fogo (folha de explosão) crescendo e girando, mais estilhaços.
        EfeitosBatalha.Emitir("Fogo", ponto, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = Color.Lerp(cor, new Color(1f, 0.65f, 0.25f), 0.5f), Tamanho = tamanho * 0.9f, Vida = 0.5f, Velocidade = tamanho * 1.4f,
            Rajada = 8, Forma = ParticleSystemShapeType.Sphere, Raio = tamanho * 0.2f, Duracao = 0.05f, Crescer = true,
            Textura = EfeitosBatalha.Tex("explosao_atlas"), Atlas = 3, Giro = 90f
        });
        EfeitosBatalha.Emitir("Explosao", ponto, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = tamanho * 0.2f, Vida = 0.45f, Velocidade = tamanho * 4f, Rajada = 30,
            Forma = ParticleSystemShapeType.Sphere, Raio = tamanho * 0.1f, Duracao = 0.1f, Gravidade = 0.4f,
            Textura = EfeitosBatalha.Tex("spark_01"), Esticar = 0.04f
        });
    }

    /// <summary>Anel deitado no chão que se abre e some (onda, aviso de área).</summary>
    private static void AnelNoChao(Vector3 centro, float de, float para, float duracao, Color cor) =>
        EfeitosBatalha.Rodar(AbrirAnel(centro, de, para, duracao, cor));

    private static IEnumerator AbrirAnel(Vector3 centro, float de, float para, float duracao, Color cor)
    {
        var anel = EfeitosBatalha.PlacaSolta(Formas.Anel(), cor, centro + Vector3.up * 0.01f, de);
        Destroy(anel.GetComponent<OlharCamera>());
        anel.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        var m = anel.GetComponent<Renderer>().material;
        for (float k = 0; k < duracao && anel != null; k += Time.deltaTime)
        {
            var p = k / duracao;
            anel.transform.localScale = Vector3.one * Mathf.Lerp(de, para, 1f - (1f - p) * (1f - p));
            var c = cor;
            c.a = cor.a * (1f - p);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            yield return null;
        }
        if (anel != null) Destroy(anel);
    }
}

/// <summary>Atalhos de vetor usados pelos estilos de ataque.</summary>
internal static class VetorExtensoes
{
    /// <summary>O vetor sem a altura (no plano do chão).</summary>
    public static Vector3 Plano(this Vector3 v) => new Vector3(v.x, 0f, v.z);
}
