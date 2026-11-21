using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Portal de símbolo (Talisman of Light, da Taomon): ela desenha um símbolo vermelho no ar (o traço vai correndo pela forma,
/// com a ponta do pincel brilhando), o símbolo acende azul e puxa o inimigo (igual ao
/// Gate of Destiny do MagnaAngemon, mas sem círculo: só o desenho brilhando) e o golpe acerta; depois some.
/// Ligado por "forma=simbolo" (ou "forma=simbolo:nome", imagem em Resources/VFX/Simbolos/nome) numa técnica Portal.
/// Cor = o símbolo aceso (padrão azul). Área = força do puxão.
/// </summary>
public partial class CriaturaArena
{
    private const string SimboloPadrao = "talisma_taomon";

    /// <summary>
    /// Um símbolo pronto para desenhar: a forma (alfa) e a ordem em que os pixels aparecem. A ordem segue a forma
    /// como um traço: a partir do ponto mais alto de cada pedaço, por distância andando por dentro dela (então o
    /// "pincel" corre pelos braços do desenho). Os pedaços separados (ex.: a bolinha) vêm um depois do outro.
    /// </summary>
    private sealed class DesenhoSimbolo
    {
        public int W, H;
        public byte[] Alfa;
        public int[] Ordem;
    }

    private static readonly Dictionary<string, DesenhoSimbolo> _simbolos = new Dictionary<string, DesenhoSimbolo>();

    private static string NomeDoSimbolo(Tecnica t)
    {
        if (string.IsNullOrEmpty(t.Forma) || !t.Forma.StartsWith("simbolo")) return null;
        var i = t.Forma.IndexOf(':');
        return i > 0 && i < t.Forma.Length - 1 ? t.Forma.Substring(i + 1) : SimboloPadrao;
    }

    private static DesenhoSimbolo Simbolo(string nome)
    {
        if (_simbolos.TryGetValue(nome, out var pronto)) return pronto;
        _simbolos[nome] = null;
        var src = Resources.Load<Texture2D>("VFX/Simbolos/" + nome);
        if (src == null || !src.isReadable)
        {
            Debug.LogWarning($"[Simbolo] Falta Resources/VFX/Simbolos/{nome} (com Read/Write ligado).");
            return null;
        }
        const int H = 288;
        var W = Mathf.Max(8, Mathf.RoundToInt(H * src.width / (float)src.height));
        var n = W * H;
        var alfa = new byte[n];
        var dentro = new bool[n];
        for (var y = 0; y < H; y++)
            for (var x = 0; x < W; x++)
            {
                // Desenho colorido sobre fundo escuro/transparente: o que tem cor forte (e não é fundo) é a forma.
                var c = src.GetPixelBilinear((x + 0.5f) / W, (y + 0.5f) / H);
                var forca = (Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b)) * 0.5f) * c.a;
                var a = Mathf.Clamp01((forca - 0.3f) / 0.35f);
                alfa[y * W + x] = (byte)(a * 255f);
                dentro[y * W + x] = a > 0.5f;
            }

        // Pedaços (componentes ligados) da forma; sujeira pequena fica de fora.
        var pedaco = new int[n];
        for (var i = 0; i < n; i++) pedaco[i] = -1;
        var pedacos = new List<(int topo, List<int> pixels)>();
        var fila = new Queue<int>();
        var total = 0;
        for (var i = 0; i < n; i++)
        {
            if (!dentro[i] || pedaco[i] >= 0) continue;
            var lista = new List<int>();
            var id = pedacos.Count;
            pedaco[i] = id;
            fila.Enqueue(i);
            var topo = i;
            while (fila.Count > 0)
            {
                var p = fila.Dequeue();
                lista.Add(p);
                if (p / W > topo / W) topo = p;
                foreach (var v in Vizinhos(p, W, H, false))
                    if (dentro[v] && pedaco[v] < 0) { pedaco[v] = id; fila.Enqueue(v); }
            }
            pedacos.Add((topo, lista));
            total += lista.Count;
        }
        pedacos.RemoveAll(pc => pc.pixels.Count < total * 0.004f);
        pedacos.Sort((a, b) => (b.topo / W).CompareTo(a.topo / W)); // o mais alto primeiro

        // Ordem do traço: dentro de cada pedaço, por distância a partir do ponto mais alto (andando por dentro).
        // A borda suave (antialias) entra junto com o pixel de dentro vizinho.
        var ordem = new List<int>(total * 2);
        var visto = new bool[n];
        foreach (var (topo, _) in pedacos)
        {
            visto[topo] = true;
            fila.Enqueue(topo);
            while (fila.Count > 0)
            {
                var p = fila.Dequeue();
                ordem.Add(p);
                foreach (var v in Vizinhos(p, W, H, true))
                {
                    if (visto[v]) continue;
                    if (dentro[v]) { visto[v] = true; fila.Enqueue(v); }
                    else if (alfa[v] > 0) { visto[v] = true; ordem.Add(v); }
                }
            }
        }
        var d = new DesenhoSimbolo { W = W, H = H, Alfa = alfa, Ordem = ordem.ToArray() };
        _simbolos[nome] = d;
        return d;
    }

    /// <summary>Prévia (editor/ferramentas): o símbolo desenhado até <paramref name="progresso"/> (0 a 1). null se faltar a imagem.</summary>
    public static Texture2D PreviaSimbolo(string nome, float progresso)
    {
        var d = Simbolo(nome);
        if (d == null) return null;
        var px = new Color32[d.W * d.H];
        var n = Mathf.RoundToInt(Mathf.Clamp01(progresso) * d.Ordem.Length);
        for (var k = 0; k < n; k++) { var i = d.Ordem[k]; px[i] = new Color32(255, 255, 255, d.Alfa[i]); }
        var tex = new Texture2D(d.W, d.H, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply(false);
        return tex;
    }

    private static IEnumerable<int> Vizinhos(int p, int w, int h, bool diagonais)
    {
        var x = p % w;
        var y = p / w;
        for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                if (!diagonais && dx != 0 && dy != 0) continue;
                int nx = x + dx, ny = y + dy;
                if (nx >= 0 && ny >= 0 && nx < w && ny < h) yield return ny * w + nx;
            }
    }

    private IEnumerator EstiloSimbolo(Tecnica t, DesenhoSimbolo desenho)
    {
        if (!Pronto()) yield break;
        var alvo = inimigo;
        var corAcesa = t.Cor ?? new Color(0.25f, 0.6f, 1f);
        var corTinta = new Color(1f, 0.08f, 0.06f); // o traço é desenhado em vermelho e depois acende na cor da técnica (azul)
        var paraAlvo = (alvo.transform.position - transform.position).Plano();
        paraAlvo = paraAlvo.sqrMagnitude > 1e-6f ? paraAlvo.normalized : transform.forward;
        var distancia = (alvo.transform.position - transform.position).Plano().magnitude;
        // Como o portal: bem na frente do Digimon, num plano de frente para o inimigo (sem entrar no chão).
        var raio = Mathf.Max(_altura * 0.55f, alvo._altura * 0.8f) * FxTam(t);
        var alto = raio * 2.3f;
        var largo = alto * desenho.W / desenho.H;
        var centro = Centro() + paraAlvo * (_altura * 0.45f);
        var minimo = transform.position.y + alto * 0.52f;
        if (centro.y < minimo) centro.y = minimo;
        var plano = Quaternion.LookRotation(paraAlvo, Vector3.up);
        var direita = plano * Vector3.right;
        var cima = plano * Vector3.up;

        // O símbolo: uma placa no plano com uma textura que vai sendo preenchida.
        var tex = new Texture2D(desenho.W, desenho.H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SimboloVivo" };
        var px = new Color32[desenho.W * desenho.H];
        for (var i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 0);
        tex.SetPixels32(px);
        tex.Apply(false);
        GameObject Placa(string nome, float escala, bool aditivo, Color cor)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = nome;
            q.transform.SetPositionAndRotation(centro, plano);
            q.transform.localScale = new Vector3(largo, alto, 1f) * escala;
            var r = q.GetComponent<Renderer>();
            r.material = aditivo ? EfeitosBatalha.MaterialDe(tex, true) : Formas.MaterialSemLuz(cor, tex, true);
            if (aditivo) r.material.color = cor;
            DuasFaces(r.material);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _disparos.Add(q);
            return q;
        }
        var simbolo = Placa("Simbolo", 1f, false, corTinta);
        var aura = Placa("SimboloAura", 1.06f, true, new Color(corTinta.r, corTinta.g, corTinta.b, 0.5f));
        var matSimbolo = simbolo.GetComponent<Renderer>().material;
        var matAura = aura.GetComponent<Renderer>().material;

        Vector3 Ponto(int indice)
        {
            var x = (indice % desenho.W + 0.5f) / desenho.W - 0.5f;
            var y = (indice / desenho.W + 0.5f) / desenho.H - 0.5f;
            return centro + direita * (x * largo) + cima * (y * alto) - paraAlvo * 0.01f;
        }

        // 1) Desenha: o traço corre pela forma, com a ponta do pincel brilhando e soltando faíscas.
        var pincel = EfeitosBatalha.PlacaSolta(EfeitosBatalha.Tex("light_01"), corTinta, Ponto(desenho.Ordem[0]), raio * 0.4f, aditivo: true);
        EfeitosBatalha.Emitir("FaiscasSimbolo", pincel.transform.position, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = Color.Lerp(corTinta, Color.white, 0.35f), Tamanho = _altura * 0.05f, Vida = 0.45f, Velocidade = _altura * 0.35f, Taxa = 80f,
            Forma = ParticleSystemShapeType.Sphere, Raio = raio * 0.05f, Duracao = 3f, Gravidade = 0.2f, Textura = EfeitosBatalha.Tex("star_06"), Giro = 200f
        }, pincel.transform);
        var desenhar = Mathf.Max(0.3f, 0.9f * FxMultCarga(t));
        var feitos = 0;
        var total = desenho.Ordem.Length;
        for (float k = 0f; ; k += Time.deltaTime)
        {
            var meta = k >= desenhar ? total : Mathf.Clamp(Mathf.CeilToInt(k / desenhar * total), 1, total);
            while (feitos < meta)
            {
                var i = desenho.Ordem[feitos++];
                px[i].a = desenho.Alfa[i];
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            if (pincel != null) pincel.transform.position = Ponto(desenho.Ordem[feitos - 1]);
            if (feitos >= total || !Vivo) break;
            yield return null;
        }
        if (pincel != null) Destroy(pincel);
        if (!Pronto() || alvo == null)
        {
            Destroy(simbolo); Destroy(aura); Destroy(tex);
            yield break;
        }

        // 2) Acende azul (clarão) e o redemoinho abre atrás dele.
        EfeitosBatalha.Impacto(centro, raio * 1.2f, corAcesa, false);
        var atras = centro + paraAlvo * (raio * 0.08f);
        // Sem círculo/redemoinho atrás: só o desenho brilhando (ele mesmo é o portal que puxa).
        GameObject buraco = null, vortice = null, luz = null;
        foreach (var r in simbolo.GetComponentsInChildren<Renderer>()) r.sortingOrder = 3;
        foreach (var r in aura.GetComponentsInChildren<Renderer>()) r.sortingOrder = 4;
        var giro = 0f;
        const float acender = 0.35f;
        for (float k = 0f; k <= acender; k += Time.deltaTime)
        {
            var p = Mathf.Clamp01(k / acender);
            matSimbolo.color = Color.Lerp(corTinta, Color.Lerp(corAcesa, Color.white, 0.25f), p);
            var a = Color.Lerp(corTinta, corAcesa, p); a.a = Mathf.Lerp(0.5f, 0.9f, p);
            matAura.color = a;
            aura.transform.localScale = new Vector3(largo, alto, 1f) * Mathf.Lerp(1.06f, 1.12f, p);
            giro += 420f * Time.deltaTime;
            AjustarVortice(buraco, vortice, luz, plano, giro, raio * 0.9f * p);
            yield return null;
        }

        // 3) Puxa o inimigo para o símbolo (partículas azuis sugadas) e acerta.
        EfeitosBatalha.Emitir("SuccaoSimbolo", atras, Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = Color.Lerp(corAcesa, Color.white, 0.4f), Tamanho = _altura * 0.06f, Vida = 0.5f, Velocidade = -raio * 2.6f, Taxa = 140f,
            Forma = ParticleSystemShapeType.Sphere, Raio = raio * 1.5f, Duracao = 0.6f, Esticar = 0.05f, Textura = EfeitosBatalha.Tex("spark_01")
        });
        var puxar = Mathf.Max(Perto * 1.2f, (distancia - _altura) * 0.6f) * FxArea(t);
        var puxado = 0f;
        const float succao = 0.65f;
        var acertou = false;
        for (float k = 0f; k < succao; k += Time.deltaTime)
        {
            giro += 600f * Time.deltaTime;
            AjustarVortice(buraco, vortice, luz, plano, giro, raio * 0.9f);
            var pulso = 1f + Mathf.Sin(k * 25f) * 0.03f;
            simbolo.transform.localScale = new Vector3(largo, alto, 1f) * pulso;
            // O brilho em volta do desenho pulsa enquanto puxa.
            aura.transform.localScale = new Vector3(largo, alto, 1f) * (1.12f + Mathf.Sin(k * 25f) * 0.05f);
            var brilho = matAura.color; brilho.a = 0.75f + Mathf.Sin(k * 25f) * 0.2f; matAura.color = brilho;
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
                    EfeitosBatalha.Impacto(alvo.Centro(), _altura * 0.6f * FxTam(t), corAcesa, true);
                    Acertar(alvo, t, 1f);
                }
                else Errou(alvo);
            }
            yield return null;
        }

        // 4) Fecha: o redemoinho encolhe e o símbolo apaga.
        const float fechar = 0.35f;
        for (float k = 0f; k < fechar; k += Time.deltaTime)
        {
            var p = k / fechar;
            giro += 600f * Time.deltaTime;
            AjustarVortice(buraco, vortice, luz, plano, giro, raio * 0.9f * (1f - p));
            var c = matSimbolo.color; c.a = 1f - p; matSimbolo.color = c;
            var ca = matAura.color; ca.a = 0.9f * (1f - p); matAura.color = ca;
            yield return null;
        }
        foreach (var g in new[] { buraco, vortice, luz }) if (g != null) Destroy(g);
        _disparos.Remove(simbolo);
        _disparos.Remove(aura);
        Destroy(simbolo);
        Destroy(aura);
        Destroy(tex);
    }
}
