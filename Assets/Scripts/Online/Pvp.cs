using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Firebase.Firestore;
using UnityEngine;

/// <summary>Uma liga de PvP: só entra parceiro com DP até o máximo.</summary>
public class LigaPvp
{
    public string Id, Nome;
    public int DpMaximo; // 0 = sem limite
    public Color Cor;
    public string TextoLimite => DpMaximo > 0 ? $"DP up to {DpMaximo}" : "No DP limit";
}

/// <summary>Oponente de PvP: o parceiro de outro Tamer (ao vivo, fantasma) ou um bot.</summary>
public class OponentePvp
{
    public string Nome;
    public string Uid;
    public int Pontos;
    public DigimonSalvo Digimon;
    public string Origem; // "live", "ghost" ou "bot"
}

/// <summary>
/// PvP (os Digimon lutam sozinhos, como nas outras batalhas; a força vem do cuidado e do treino):
/// - Ligas com DP máximo (Rookie, Champion, Ultimate, Master).
/// - Partida normal (sem pontos) e ranqueada (pontos tipo Elo e divisões, de Bronze a Legend).
/// - Temporada mensal: no começo do mês, recompensa pela melhor divisão e os pontos voltam para perto de 1000.
/// - Matchmaking pela nuvem: entra na fila (pvpFila/{uid}) e procura outro Tamer da mesma liga e modo com pontos
///   parecidos (a faixa abre com o tempo). Achou: os dois lutam contra o parceiro do outro, cada um no seu celular,
///   e cada um ganha/perde pontos pelo próprio resultado. Sem ninguém em 20 s: luta contra o "fantasma" de um
///   Tamer da liga (o parceiro salvo depois da última partida dele) ou, sem nuvem, contra um bot do mesmo nível.
/// </summary>
public static class Pvp
{
    public static readonly LigaPvp[] Ligas =
    {
        new LigaPvp { Id = "rookie", Nome = "Rookie League", DpMaximo = 1500, Cor = new Color(0.45f, 0.9f, 0.4f) },
        new LigaPvp { Id = "champion", Nome = "Champion League", DpMaximo = 4500, Cor = new Color(0.35f, 0.7f, 1f) },
        new LigaPvp { Id = "ultimate", Nome = "Ultimate League", DpMaximo = 8000, Cor = new Color(1f, 0.6f, 0.25f) },
        new LigaPvp { Id = "master", Nome = "Master League", DpMaximo = 0, Cor = new Color(0.8f, 0.45f, 1f) },
    };

    public static readonly (string nome, int min, Color cor)[] Divisoes =
    {
        ("Bronze", 0, new Color(0.8f, 0.5f, 0.25f)), ("Silver", 1100, new Color(0.78f, 0.82f, 0.88f)), ("Gold", 1300, new Color(1f, 0.82f, 0.2f)),
        ("Platinum", 1500, new Color(0.55f, 0.95f, 0.9f)), ("Diamond", 1700, new Color(0.55f, 0.75f, 1f)), ("Legend", 1900, new Color(1f, 0.4f, 0.75f)),
    };

    public const int PontosIniciais = 1000;
    public const float TempoPartida = 180f;
    private const float EsperaFila = 20f;

    /// <summary>Partida em andamento (lida pela batalha e pelo resultado).</summary>
    public static LigaPvp LigaAtual;
    public static bool RanqueadaAtual;
    public static OponentePvp OponenteAtual;
    /// <summary>Reabrir a tela de PvP ao voltar para o mapa.</summary>
    public static bool AbrirAoVoltar;

    public static LigaPvp Liga(string id) => Array.Find(Ligas, l => l.Id == id) ?? Ligas[0];

    public static bool PodeEntrar(LigaPvp liga, DigimonSalvo d) => d != null && (liga.DpMaximo <= 0 || CrescimentoDigimon.DP(d) <= liga.DpMaximo);

    public static (string nome, int min, Color cor) Divisao(int pontos)
    {
        var r = Divisoes[0];
        foreach (var d in Divisoes) if (pontos >= d.min) r = d;
        return r;
    }

    // ------------------------------------------------------------ Pontos e temporada

    public static string TemporadaAtual => DateTime.UtcNow.ToString("yyyy-MM");

    public static TimeSpan FimDaTemporada
    {
        get
        {
            var agora = DateTime.UtcNow;
            return new DateTime(agora.Year, agora.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1) - agora;
        }
    }

    public static int Pontos(PerfilJogador p, LigaPvp liga) => p.pvpRating.Find(x => x.id == liga.Id)?.quantidade ?? PontosIniciais;

    private static void DefinirPontos(PerfilJogador p, LigaPvp liga, int valor)
    {
        var s = p.pvpRating.Find(x => x.id == liga.Id);
        if (s == null) p.pvpRating.Add(s = new ItemSalvo { id = liga.Id });
        s.quantidade = Mathf.Max(0, valor);
        var m = p.pvpMelhor.Find(x => x.id == liga.Id);
        if (m == null) p.pvpMelhor.Add(m = new ItemSalvo { id = liga.Id, quantidade = PontosIniciais });
        m.quantidade = Mathf.Max(m.quantidade, s.quantidade);
    }

    /// <summary>Virou o mês: paga a temporada passada pela melhor divisão e aproxima os pontos de 1000.</summary>
    public static void VerificarTemporada(PerfilJogador p)
    {
        if (p.pvpTemporada == TemporadaAtual) return;
        var primeira = string.IsNullOrEmpty(p.pvpTemporada);
        p.pvpTemporada = TemporadaAtual;
        if (!primeira && p.pvpMelhor.Count > 0)
        {
            var melhor = p.pvpMelhor.Max(m => m.quantidade);
            var nivel = Array.FindLastIndex(Divisoes, d => melhor >= d.min);
            var bits = 200 + nivel * 300;
            var itens = new List<RecompensaItem> { new RecompensaItem(Itens.Digilure, 1 + nivel / 2) };
            if (nivel >= 2) itens.Add(new RecompensaItem(Ovos.ItemIncubadora, 1));
            if (nivel >= 4) itens.Add(new RecompensaItem("omnipotent", 1));
            p.bits += bits;
            foreach (var it in itens) p.AdicionarItem(it.Item, it.Quantidade);
            TelaRecompensa.Enfileirar(new TelaRecompensa.Recompensa { Bits = bits, Itens = itens.ToArray() });
            AvisoNaTela.Mostrar($"Coliseum season over! Best rank: {Divisoes[nivel].nome}");
        }
        foreach (var r in p.pvpRating) r.quantidade = PontosIniciais + (r.quantidade - PontosIniciais) / 2;
        p.pvpMelhor.Clear();
        p.Salvar();
    }

    /// <summary>Pontos ganhos/perdidos (Elo, K = 32).</summary>
    public static int Variacao(int meus, int dele, bool venci)
    {
        var esperado = 1f / (1f + Mathf.Pow(10f, (dele - meus) / 400f));
        return Mathf.RoundToInt(32f * ((venci ? 1f : 0f) - esperado));
    }

    /// <summary>Resultado de uma partida: pontos (ranqueada), bits e contadores. Retorna o texto do resultado.</summary>
    public static string Aplicar(bool venceu)
    {
        var p = PerfilJogador.Atual;
        var liga = LigaAtual ?? Ligas[0];
        p.pvpPartidas++;
        if (venceu) p.pvpVitorias++;
        var linhas = new List<string>();
        if (RanqueadaAtual)
        {
            var antes = Pontos(p, liga);
            var div0 = Divisao(antes).nome;
            var delta = Variacao(antes, OponenteAtual?.Pontos ?? antes, venceu);
            DefinirPontos(p, liga, antes + delta);
            var depois = Pontos(p, liga);
            linhas.Add($"{liga.Nome}: {depois} pts ({(delta >= 0 ? "+" : "")}{delta})");
            var div1 = Divisao(depois).nome;
            if (div1 != div0) linhas.Add(depois > antes ? $"Promoted to {div1}!" : $"Dropped to {div1}");
        }
        var bits = venceu ? (RanqueadaAtual ? 150 : 80) : 25;
        p.bits += bits;
        linhas.Add($"+{bits} BIT");
        if (venceu && UnityEngine.Random.value < (RanqueadaAtual ? 0.35f : 0.2f))
        {
            var item = Itens.Sortear(new System.Random(), p.nivel);
            p.AdicionarItem(item);
            linhas.Add($"+1 {Itens.Buscar(item)?.Nome}");
        }
        p.Salvar();
        Rede.Rodar(SalvarFantasma(liga));
        return string.Join("\n", linhas);
    }

    // ------------------------------------------------------------ Matchmaking

    public enum Fase { Procurando, Achou, Falhou }

    /// <summary>
    /// Procura um oponente. <paramref name="progresso"/> recebe o texto da busca; <paramref name="fim"/> recebe o
    /// oponente (nunca null: no pior caso, um bot). <paramref name="cancelado"/> é verificado a cada passo.
    /// </summary>
    public static IEnumerator ProcurarOponente(LigaPvp liga, bool ranqueada, Action<string> progresso, Func<bool> cancelado, Action<OponentePvp> fim)
    {
        var p = PerfilJogador.Atual;
        var parceiro = p.Parceiro;
        var meus = Pontos(p, liga);
        var modo = ranqueada ? "ranked" : "normal";
        OponentePvp achado = null;

        if (Rede.Online)
        {
            var fila = Rede.Banco.Collection("pvpFila");
            var meuDoc = fila.Document(Rede.Uid);
            var dados = new Dictionary<string, object>
            {
                { "liga", liga.Id }, { "modo", modo }, { "pontos", meus }, { "nome", p.nome }, { "dp", CrescimentoDigimon.DP(parceiro) },
                { "digimon", JsonUtility.ToJson(parceiro) }, { "em", Rede.Agora }, { "partida", "" },
            };
            yield return Rede.Esperar(meuDoc.SetAsync(dados));

            var t0 = Time.realtimeSinceStartup;
            while (achado == null && Time.realtimeSinceStartup - t0 < EsperaFila && !cancelado())
            {
                var passou = Time.realtimeSinceStartup - t0;
                progresso?.Invoke($"Searching for a Tamer... {(int)passou}s");

                // 1) Alguém já me escolheu?
                var eu = meuDoc.GetSnapshotAsync();
                yield return Rede.Esperar(eu, null, 6f);
                var partida = eu.IsCompleted && !eu.IsFaulted ? Rede.Ler(eu.Result, "partida", "") : "";
                if (!string.IsNullOrEmpty(partida))
                {
                    var outroUid = partida.Replace(Rede.Uid, "").Trim('_');
                    var outro = fila.Document(outroUid).GetSnapshotAsync();
                    yield return Rede.Esperar(outro, null, 6f);
                    if (outro.IsCompleted && !outro.IsFaulted && outro.Result.Exists) achado = OponenteDaFila(outro.Result, "live");
                    break;
                }

                // 2) Procuro alguém na fila (mesma liga e modo, visto agora, pontos parecidos; a faixa abre com o tempo).
                var busca = fila.WhereEqualTo("liga", liga.Id).WhereEqualTo("modo", modo).GetSnapshotAsync();
                yield return Rede.Esperar(busca, null, 6f);
                if (busca.IsCompleted && !busca.IsFaulted)
                {
                    var faixa = 150 + passou * 40;
                    var candidato = busca.Result.Documents
                        .Where(d => d.Id != Rede.Uid && Rede.Agora - Rede.Ler(d, "em", 0L) < 30 && string.IsNullOrEmpty(Rede.Ler(d, "partida", "")))
                        .Where(d => !ranqueada || Mathf.Abs(Rede.Ler(d, "pontos", 1000L) - meus) <= faixa)
                        .OrderBy(d => Mathf.Abs(Rede.Ler(d, "pontos", 1000L) - meus)).FirstOrDefault();
                    if (candidato != null)
                    {
                        // Reserva os dois numa transação (se outro chegou antes, procura de novo).
                        var id = string.CompareOrdinal(Rede.Uid, candidato.Id) < 0 ? Rede.Uid + "_" + candidato.Id : candidato.Id + "_" + Rede.Uid;
                        var docOutro = fila.Document(candidato.Id);
                        var ok = false;
                        var tx = Rede.Banco.RunTransactionAsync(t => t.GetSnapshotAsync(docOutro).ContinueWith(s =>
                        {
                            var snap = s.Result;
                            if (!snap.Exists || !string.IsNullOrEmpty(Rede.Ler(snap, "partida", ""))) return;
                            t.Update(docOutro, "partida", id);
                            t.Update(meuDoc, "partida", id);
                            ok = true;
                        }));
                        yield return Rede.Esperar(tx, null, 8f);
                        if (ok) { achado = OponenteDaFila(candidato, "live"); break; }
                    }
                }
                // Fica "visto" na fila.
                meuDoc.UpdateAsync("em", Rede.Agora);
                yield return new WaitForSecondsRealtime(2f);
            }
            meuDoc.DeleteAsync(); // sai da fila

            // 3) Ninguém ao vivo: um fantasma da liga.
            if (achado == null && !cancelado())
            {
                progresso?.Invoke("Looking for a rival...");
                var fantasmas = Rede.Banco.Collection("pvpFantasmas").WhereEqualTo("liga", liga.Id).GetSnapshotAsync();
                yield return Rede.Esperar(fantasmas, null, 8f);
                if (fantasmas.IsCompleted && !fantasmas.IsFaulted)
                {
                    var docs = fantasmas.Result.Documents.Where(d => Rede.Ler(d, "uid", "") != Rede.Uid)
                        .OrderBy(d => Mathf.Abs(Rede.Ler(d, "pontos", 1000L) - meus)).Take(5).ToList();
                    if (docs.Count > 0) achado = OponenteDaFila(docs[UnityEngine.Random.Range(0, docs.Count)], "ghost");
                }
            }
        }
        else
        {
            for (var t = 0f; t < 2.5f && !cancelado(); t += Time.unscaledDeltaTime)
            {
                progresso?.Invoke("Searching for a rival...");
                yield return null;
            }
        }

        if (cancelado()) yield break;
        if (achado == null || achado.Digimon?.Ficha == null || !PodeEntrar(liga, achado.Digimon)) achado = Bot(liga, parceiro, meus);
        fim?.Invoke(achado);
    }

    private static OponentePvp OponenteDaFila(DocumentSnapshot d, string origem)
    {
        DigimonSalvo dig = null;
        try { dig = JsonUtility.FromJson<DigimonSalvo>(Rede.Ler(d, "digimon", "")); } catch { }
        if (dig != null) dig.vida = 1f;
        return new OponentePvp
        {
            Nome = Rede.Ler(d, "nome", "Tamer"),
            Uid = Rede.Ler(d, "uid", d.Id),
            Pontos = (int)Rede.Ler(d, "pontos", 1000L),
            Digimon = dig,
            Origem = origem,
        };
    }

    private static readonly string[] NomesBot = { "Kai", "Mina", "Takato", "Rika", "Davis", "Yolei", "Koji", "Zoe", "Marcus", "Keenan", "Mikey", "Angie" };

    /// <summary>Bot: um Digimon da liga com DP perto do parceiro (sem passar do limite).</summary>
    public static OponentePvp Bot(LigaPvp liga, DigimonSalvo parceiro, int pontos)
    {
        var meuDp = CrescimentoDigimon.DP(parceiro);
        var alvo = Mathf.RoundToInt(meuDp * UnityEngine.Random.Range(0.85f, 1.12f));
        if (liga.DpMaximo > 0) alvo = Mathf.Min(alvo, liga.DpMaximo);
        DigimonSalvo melhor = null;
        var melhorDif = int.MaxValue;
        var candidatos = Digidex.Todos.Where(f => f.Stage >= DigimonStage.Rookie).OrderBy(_ => UnityEngine.Random.value).Take(40);
        foreach (var f in candidatos)
            foreach (var nivel in new[] { 1, 5, 10, 15, 20 })
            {
                var d = new DigimonSalvo { id = "bot", especie = f.name, nivel = nivel };
                CrescimentoDigimon.Garantir(d);
                var dp = CrescimentoDigimon.DP(d);
                if (liga.DpMaximo > 0 && dp > liga.DpMaximo) continue;
                var dif = Mathf.Abs(dp - alvo);
                if (dif < melhorDif) { melhorDif = dif; melhor = d; }
            }
        return new OponentePvp
        {
            Nome = NomesBot[UnityEngine.Random.Range(0, NomesBot.Length)] + " (CPU)",
            Pontos = pontos + UnityEngine.Random.Range(-60, 61),
            Digimon = melhor ?? new DigimonSalvo { id = "bot", especie = parceiro.especie, nivel = 1 },
            Origem = "bot",
        };
    }

    /// <summary>Guarda o meu parceiro como "fantasma" da liga (outros jogadores podem enfrentá-lo).</summary>
    private static IEnumerator SalvarFantasma(LigaPvp liga)
    {
        if (!Rede.Online) yield break;
        var p = PerfilJogador.Atual;
        if (!PodeEntrar(liga, p.Parceiro)) yield break;
        var dados = new Dictionary<string, object>
        {
            { "liga", liga.Id }, { "uid", Rede.Uid }, { "nome", p.nome }, { "pontos", Pontos(p, liga) },
            { "digimon", JsonUtility.ToJson(p.Parceiro) }, { "em", Rede.Agora },
        };
        yield return Rede.Esperar(Rede.Banco.Collection("pvpFantasmas").Document(Rede.Uid + "_" + liga.Id).SetAsync(dados));
    }

    // ------------------------------------------------------------ Batalha

    public static void Comecar(LigaPvp liga, bool ranqueada, OponentePvp oponente)
    {
        LigaAtual = liga;
        RanqueadaAtual = ranqueada;
        OponenteAtual = oponente;
        PerfilJogador.Atual.batalhas++;
        Digidex.Registrar(PerfilJogador.Atual, oponente.Digimon.especie, false);
        Encontro.IniciarPvp(oponente);
    }
}
