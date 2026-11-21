using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Firebase.Firestore;
using UnityEngine;

/// <summary>
/// Duelo ao vivo — a mesma luta nos dois celulares.
///
/// O anfitrião (quem desafiou) simula a luta inteira, com a IA dos dois Digimon, e grava:
/// - quadros a cada <see cref="IntervaloQuadro"/> s: posição e rotação (na arena, relativas ao centro), vida, MP e se
///   está andando, dos dois;
/// - eventos com o tempo exato: técnica usada (e se perdeu a vez), esquiva/guarda, cada golpe com o resultado
///   (errou, crítico, guarda, firme, derrubou, dano), números de dano, status que pegou/acabou, cura, fim.
/// A cada <see cref="IntervaloEnvio"/> s manda um bloco para duelos/{id}/quadros/{n}.
///
/// O convidado não sorteia nada: os dois Digimon ficam em modo espelho e um <see cref="ReprodutorDuelo"/> toca os
/// blocos com <see cref="Atraso"/> s de folga — a mesma posição, as mesmas técnicas (com as animações e os efeitos
/// rodando aqui), os mesmos números e o mesmo fim. A arena vem espelhada: cada um vê o próprio parceiro do seu lado.
///
/// A raid em grupo usa o mesmo sistema com N Digimon (o chefe e os parceiros da sala): o host da sala simula tudo e
/// grava em raidLutas/{luta}/quadros; os outros só repetem (sem espelhar a arena: o grupo todo fica do mesmo lado).
/// </summary>
public static class DueloRede
{
    public const float IntervaloQuadro = 0.1f;
    public const float IntervaloEnvio = 1f;
    /// <summary>Folga do convidado (segundos atrás do anfitrião), para os blocos chegarem antes de tocar.</summary>
    public const float Atraso = 2.5f;

    public static readonly CultureInfo Ci = CultureInfo.InvariantCulture;

    // ------------------------------------------------------------ Gravação (anfitrião)

    /// <summary>Anfitrião gravando a luta agora.</summary>
    public static bool Gravando { get; private set; }

    /// <summary>Duelo: 0 = parceiro do anfitrião, 1 = parceiro do convidado. Raid: 0 = chefe, depois o grupo.</summary>
    private static readonly List<CriaturaArena> _c = new List<CriaturaArena>();
    private static CollectionReference _destino;
    private static float _t0, _proximoQuadro, _proximoEnvio;
    private static int _bloco;
    private static readonly StringBuilder _quadros = new StringBuilder();
    private static readonly StringBuilder _eventos = new StringBuilder();
    private static Arena _arena;

    private static float T => Time.realtimeSinceStartup - _t0;

    /// <summary>Onde os blocos do duelo vão: duelos/{id}/quadros.</summary>
    public static CollectionReference QuadrosDuelo(string id) =>
        Rede.Online && !string.IsNullOrEmpty(id) ? Rede.Banco.Collection("duelos").Document(id).Collection("quadros") : null;

    public static void ComecarGravacao(string id, CriaturaArena meu, CriaturaArena dele, Transform pontoMeu, Transform pontoDele) =>
        ComecarGravacao(QuadrosDuelo(id), new[] { meu, dele }, pontoMeu, pontoDele);

    /// <summary>Começa a gravar estes Digimon (o índice de cada um na lista é o id dele nos dados).</summary>
    public static void ComecarGravacao(CollectionReference destino, IList<CriaturaArena> criaturas, Transform pontoA, Transform pontoB)
    {
        _destino = destino;
        _c.Clear();
        _c.AddRange(criaturas);
        _arena = new Arena(pontoA.position, pontoB.position);
        _t0 = Time.realtimeSinceStartup;
        _proximoQuadro = 0f;
        _proximoEnvio = IntervaloEnvio;
        _bloco = 0;
        _quadros.Clear();
        _eventos.Clear();
        Gravando = true;
    }

    /// <summary>Chamado a cada quadro pelo anfitrião: grava as posições e manda os blocos.</summary>
    public static void Tick()
    {
        if (!Gravando) return;
        var t = T;
        while (t >= _proximoQuadro)
        {
            Quadro(_proximoQuadro);
            _proximoQuadro += IntervaloQuadro;
        }
        if (t >= _proximoEnvio)
        {
            Enviar();
            _proximoEnvio += IntervaloEnvio;
        }
    }

    /// <summary>
    /// Fim da luta no anfitrião (resultado do ponto de vista dele: 1 venceu, -1 perdeu, 0 empate/tempo).
    /// <paramref name="extra"/> vai junto no evento (raid: o dano de cada um).
    /// </summary>
    public static void Fim(int resultadoAnfitriao, string extra = null)
    {
        if (!Gravando) return;
        Quadro(T);
        Ev(string.IsNullOrEmpty(extra) ? $"F;{resultadoAnfitriao}" : $"F;{resultadoAnfitriao};{extra}");
        Enviar();
        Gravando = false;
    }

    public static void Parar()
    {
        Gravando = false;
        _c.Clear();
        _destino = null;
    }

    private static int Id(CriaturaArena c) => c == null ? -1 : _c.IndexOf(c);

    private static void Quadro(float t)
    {
        for (var i = 0; i < _c.Count; i++)
        {
            var c = _c[i];
            if (c == null) continue;
            var (p, q) = _arena.ParaLocal(c.transform.position, c.transform.rotation);
            _quadros.Append(F(t)).Append(';').Append(i).Append(';')
                .Append(F(p.x)).Append(';').Append(F(p.y)).Append(';').Append(F(p.z)).Append(';')
                .Append(F(q.x)).Append(';').Append(F(q.y)).Append(';').Append(F(q.z)).Append(';').Append(F(q.w)).Append(';')
                .Append(F(c.VidaAtual / (float)Mathf.Max(1, c.VidaMaxima))).Append(';').Append(F(c.FracaoMp)).Append(';')
                .Append(c.Movendo ? 1 : 0).Append('\n');
        }
    }

    private static void Enviar()
    {
        if (!Rede.Online || _destino == null) return;
        var dados = new Dictionary<string, object> { { "n", _bloco }, { "q", _quadros.ToString() }, { "e", _eventos.ToString() } };
        _destino.Document(_bloco.ToString("D4")).SetAsync(dados);
        _bloco++;
        _quadros.Clear();
        _eventos.Clear();
    }

    private static void Ev(string s)
    {
        if (!Gravando) return;
        _eventos.Append(F(T)).Append(';').Append(s).Append('\n');
    }

    private static string F(float v) => v.ToString("0.###", Ci);
    private static string Chave(Tecnica t) => t == null ? "#b" : t.Basica ? "#b" : t.Nome.Replace(";", ",").Replace("\n", " ");
    private static int B(bool b) => b ? 1 : 0;

    // Ganchos chamados pela CriaturaArena (só gravam no anfitrião, para os dois Digimon do duelo).
    public static void Agir(CriaturaArena c, Tecnica t, int perda) { var i = Id(c); if (Gravando && i >= 0) Ev($"A;{i};{perda};{Chave(t)}"); }
    public static void Reacao(CriaturaArena c, int tipo, bool deDisparo, float duracao) { var i = Id(c); if (Gravando && i >= 0) Ev($"R;{i};{tipo};{B(deDisparo)};{F(duracao)}"); }
    public static void Dano(CriaturaArena c, int dano, bool aguentou) { var i = Id(c); if (Gravando && i >= 0) Ev($"D;{i};{dano};{B(aguentou)}"); }
    public static void Errou(CriaturaArena c) { var i = Id(c); if (Gravando && i >= 0) Ev($"M;{i}"); }
    public static void Status(CriaturaArena c, EfeitoStatus e) { var i = Id(c); if (Gravando && i >= 0) Ev($"S;{i};{(int)e}"); }
    public static void StatusFim(CriaturaArena c, EfeitoStatus e, bool comTexto) { var i = Id(c); if (Gravando && i >= 0) Ev($"X;{i};{(int)e};{B(comTexto)}"); }
    public static void Purificou(CriaturaArena c) { var i = Id(c); if (Gravando && i >= 0) Ev($"P;{i}"); }
    public static void Curou(CriaturaArena c, int cura) { var i = Id(c); if (Gravando && i >= 0) Ev($"C;{i};{cura}"); }
    /// <summary>Raid: o chefe trocou de alvo.</summary>
    public static void Alvo(CriaturaArena c, CriaturaArena novo) { var i = Id(c); var j = Id(novo); if (Gravando && i >= 0 && j >= 0) Ev($"T;{i};{j}"); }

    public static void Golpe(CriaturaArena alvo, CriaturaArena atacante, Tecnica t, float fracao, ResultadoGolpe r)
    {
        var i = Id(alvo);
        if (!Gravando || i < 0) return;
        Ev($"G;{i};{Id(atacante)};{F(fracao)};{B(r.Desviou)};{B(r.Critico)};{B(r.Defendeu)};{B(r.Firme)};{B(r.Derrubou)};{r.Dano};{Chave(t)}");
    }

    // ------------------------------------------------------------ Arena (centro, frente e escala)

    /// <summary>
    /// Sistema da arena: centro entre os dois pontos, frente do primeiro para o segundo e escala pela distância.
    /// No convidado a arena vem girada 180° (o parceiro dele fica do lado dele).
    /// </summary>
    public struct Arena
    {
        private readonly Vector3 _centro;
        private readonly Quaternion _giro;
        private readonly float _escala;

        public Arena(Vector3 pontoA, Vector3 pontoB)
        {
            _centro = (pontoA + pontoB) * 0.5f;
            var frente = pontoB - pontoA;
            frente.y = 0f;
            _escala = Mathf.Max(0.001f, frente.magnitude);
            _giro = frente.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(frente) : Quaternion.identity;
        }

        public (Vector3, Quaternion) ParaLocal(Vector3 pos, Quaternion giro)
        {
            var inv = Quaternion.Inverse(_giro);
            return (inv * (pos - _centro) / _escala, inv * giro);
        }

        public (Vector3, Quaternion) DoLocal(Vector3 local, Quaternion giro, bool espelhar)
        {
            var meia = espelhar ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            return (_centro + _giro * (meia * local) * _escala, _giro * meia * giro);
        }
    }
}

/// <summary>
/// Duelo ao vivo — lado do convidado: recebe os blocos do anfitrião e toca a luta com <see cref="DueloRede.Atraso"/> s
/// de folga. Se os dados atrasam, segura o tempo até chegarem.
/// </summary>
public class ReprodutorDuelo : MonoBehaviour
{
    private struct Quadro
    {
        public float T;
        public Vector3 Pos;
        public Quaternion Giro;
        public float Vida, Mp;
        public bool Movendo;
    }

    private struct Evento
    {
        public float T;
        public string[] C;
    }

    /// <summary>Fim (resultado do ponto de vista do anfitrião).</summary>
    public Action<int> AoTerminar;

    /// <summary>As colunas do evento de fim ("F;resultado;extra..."), lidas antes de chamar <see cref="AoTerminar"/>.</summary>
    public string[] DadosFim { get; private set; }

    /// <summary>Segundos de luta já tocados.</summary>
    public float Tempo { get; private set; }

    /// <summary>Já chegou algum bloco do anfitrião.</summary>
    public bool TemDados => _blocos.Count > 0;

    /// <summary>Segundos sem receber nenhum bloco novo (depois de começar).</summary>
    public float SemDados => _rodando ? Time.realtimeSinceStartup - _ultimoBloco : 0f;

    private CriaturaArena[] _c;
    private List<Quadro>[] _quadros;
    private readonly List<Evento> _eventos = new List<Evento>();
    private readonly HashSet<int> _blocos = new HashSet<int>();
    private int _proximoEvento;
    private float _ultimoTempoRecebido = -1f, _ultimoBloco;
    private bool _rodando, _acabou, _temFim, _espelhar = true;
    private DueloRede.Arena _arena;
    private ListenerRegistration _ouvinte;

    /// <param name="anfitriao">O Digimon do anfitrião aqui (o inimigo na tela do convidado).</param>
    /// <param name="meu">O parceiro do convidado.</param>
    public static ReprodutorDuelo Criar(string id, CriaturaArena anfitriao, CriaturaArena meu, Transform pontoMeu, Transform pontoDele) =>
        // A arena do convidado olha do lado dele; os dados vêm do ponto de vista do anfitrião: espelha.
        Criar(DueloRede.QuadrosDuelo(id), new[] { anfitriao, meu }, pontoMeu, pontoDele, true);

    /// <summary>
    /// Toca os blocos de <paramref name="fonte"/> nestes Digimon (mesma ordem da gravação; null = não existe aqui).
    /// </summary>
    public static ReprodutorDuelo Criar(CollectionReference fonte, IList<CriaturaArena> criaturas, Transform pontoA, Transform pontoB, bool espelhar)
    {
        var r = new GameObject("ReprodutorDuelo").AddComponent<ReprodutorDuelo>();
        r._c = new CriaturaArena[criaturas.Count];
        criaturas.CopyTo(r._c, 0);
        r._quadros = new List<Quadro>[criaturas.Count];
        for (var i = 0; i < r._quadros.Length; i++) r._quadros[i] = new List<Quadro>();
        r._espelhar = espelhar;
        r._arena = new DueloRede.Arena(pontoA.position, pontoB.position);
        r._ultimoBloco = Time.realtimeSinceStartup;
        if (fonte != null) r._ouvinte = fonte.Listen(r.Receber);
        return r;
    }

    public void Comecar()
    {
        _rodando = true;
        _ultimoBloco = Mathf.Max(_ultimoBloco, Time.realtimeSinceStartup - 1f);
    }

    private void OnDestroy() => Parar();

    public void Parar()
    {
        _ouvinte?.Stop();
        _ouvinte = null;
    }

    private void Receber(QuerySnapshot snap)
    {
        if (snap == null) return;
        foreach (var d in snap.Documents)
        {
            var n = (int)Rede.Ler(d, "n", -1L);
            if (n < 0 || !_blocos.Add(n)) continue;
            _ultimoBloco = Time.realtimeSinceStartup;
            LerQuadros(Rede.Ler(d, "q", ""));
            LerEventos(Rede.Ler(d, "e", ""));
        }
        foreach (var l in _quadros) l.Sort((a, b) => a.T.CompareTo(b.T));
        // Eventos novos sempre vêm depois dos já tocados (blocos em ordem); se um bloco chegou fora de ordem, reordena o resto.
        if (_proximoEvento < _eventos.Count)
        {
            var resto = _eventos.GetRange(_proximoEvento, _eventos.Count - _proximoEvento);
            resto.Sort((a, b) => a.T.CompareTo(b.T));
            _eventos.RemoveRange(_proximoEvento, resto.Count);
            _eventos.AddRange(resto);
        }
    }

    private static float P(string s) => float.Parse(s, DueloRede.Ci);

    private void LerQuadros(string texto)
    {
        foreach (var linha in texto.Split('\n'))
        {
            var c = linha.Split(';');
            if (c.Length < 12) continue;
            var i = int.Parse(c[1]);
            if (i < 0 || i >= _quadros.Length) continue;
            var q = new Quadro
            {
                T = P(c[0]),
                Pos = new Vector3(P(c[2]), P(c[3]), P(c[4])),
                Giro = new Quaternion(P(c[5]), P(c[6]), P(c[7]), P(c[8])),
                Vida = P(c[9]), Mp = P(c[10]), Movendo = c[11] == "1",
            };
            _quadros[i].Add(q);
            _ultimoTempoRecebido = Mathf.Max(_ultimoTempoRecebido, q.T);
        }
    }

    private void LerEventos(string texto)
    {
        foreach (var linha in texto.Split('\n'))
        {
            var c = linha.Split(';');
            if (c.Length < 2) continue;
            _eventos.Add(new Evento { T = P(c[0]), C = c });
            if (c[1] == "F") _temFim = true;
        }
    }

    private void Update()
    {
        if (!_rodando || _acabou) return;
        // Avança o tempo, mas sem passar do último quadro recebido (espera os dados chegarem).
        var limite = _temFim ? float.MaxValue : _ultimoTempoRecebido;
        Tempo = Mathf.Min(Tempo + Time.unscaledDeltaTime, Mathf.Max(Tempo, limite));
        while (_proximoEvento < _eventos.Count && _eventos[_proximoEvento].T <= Tempo)
        {
            var e = _eventos[_proximoEvento++];
            try { Tocar(e.C); }
            catch (Exception ex) { Debug.LogWarning("[Duelo] evento " + string.Join(";", e.C) + ": " + ex.Message); }
            if (_acabou) return;
        }
        for (var i = 0; i < _c.Length; i++) AplicarQuadro(i);
    }

    private void AplicarQuadro(int i)
    {
        var lista = _quadros[i];
        var c = _c[i];
        if (c == null || lista.Count == 0) return;
        // Os dois quadros em volta do tempo atual, interpolados.
        var k = lista.FindLastIndex(q => q.T <= Tempo);
        if (k < 0) k = 0;
        var a = lista[k];
        var b = k + 1 < lista.Count ? lista[k + 1] : a;
        var f = b.T > a.T ? Mathf.Clamp01((Tempo - a.T) / (b.T - a.T)) : 0f;
        var (pos, giro) = _arena.DoLocal(Vector3.Lerp(a.Pos, b.Pos, f), Quaternion.Slerp(a.Giro, b.Giro, f), _espelhar);
        c.DefinirPoseRemota(pos, giro, a.Movendo);
        c.AplicarVidaRemota(a.Vida);
        c.DefinirMpRemoto(a.Mp);
        // Quadros já tocados não servem mais (mantém um para trás).
        if (k > 1) lista.RemoveRange(0, k - 1);
    }

    private CriaturaArena C(string s)
    {
        var i = int.Parse(s);
        return i >= 0 && i < _c.Length ? _c[i] : null;
    }

    private void Tocar(string[] c)
    {
        switch (c[1])
        {
            case "A": // A;id;perda;chave
            {
                var quem = C(c[2]);
                if (quem != null) quem.AgirRemoto(quem.TecnicaPorChave(c[4]), int.Parse(c[3]));
                break;
            }
            case "R": // R;id;tipo;deDisparo;duracao
                C(c[2])?.ReagirRemoto(int.Parse(c[3]), c[4] == "1", P(c[5]));
                break;
            case "G": // G;alvo;atacante;fracao;desviou;critico;defendeu;firme;derrubou;dano;chave
            {
                var alvo = C(c[2]);
                if (alvo == null) break;
                var atacante = C(c[3]);
                var t = atacante != null ? atacante.TecnicaPorChave(c[11]) : Tecnica.PorNome(c[11]);
                alvo.GolpeRemoto(atacante, t, P(c[4]), new ResultadoGolpe
                {
                    Desviou = c[5] == "1", Critico = c[6] == "1", Defendeu = c[7] == "1", Firme = c[8] == "1",
                    Derrubou = c[9] == "1", Dano = int.Parse(c[10]),
                });
                break;
            }
            case "D": // D;id;dano;aguentou
                C(c[2])?.DanoRemoto(int.Parse(c[3]), c[4] == "1");
                break;
            case "M":
                C(c[2])?.ErrouRemoto();
                break;
            case "S":
                C(c[2])?.StatusRemoto((EfeitoStatus)int.Parse(c[3]));
                break;
            case "X":
                C(c[2])?.StatusFimRemoto((EfeitoStatus)int.Parse(c[3]), c[4] == "1");
                break;
            case "P":
                C(c[2])?.PurificarRemoto();
                break;
            case "C":
                C(c[2])?.CuraRemota(int.Parse(c[3]));
                break;
            case "T": // T;chefe;novo alvo
            {
                var novo = C(c[3]);
                if (novo != null) C(c[2])?.MudarAlvo(novo);
                break;
            }
            case "F":
                _acabou = true;
                for (var i = 0; i < _c.Length; i++) AplicarQuadro(i);
                DadosFim = c;
                AoTerminar?.Invoke(int.Parse(c[2]));
                break;
        }
    }
}
