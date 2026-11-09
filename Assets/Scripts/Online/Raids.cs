using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Firebase.Firestore;
using UnityEngine;

/// <summary>Uma raid: um Digimon grande num Encrypted Data por 1 hora (igual para todos os jogadores).</summary>
public class InfoRaid
{
    public string Id;
    public string Especie;
    public int Estrelas;    // 1 a 5
    public long Inicio, Fim; // Unix (s)
    public string Lugar;
    public int HpMax;

    public DigimonBase Ficha => CatalogoDigimon.Buscar(Especie);
    public bool Ativa => Rede.Agora >= Inicio && Rede.Agora < Fim;
    public TimeSpan Resta => TimeSpan.FromSeconds(Math.Max(0, Fim - Rede.Agora));
    public string TextoEstrelas => new string('*', Estrelas);
}

/// <summary>Vida e participantes de uma raid agora.</summary>
public class EstadoRaid
{
    public int Hp, HpMax;
    public int MeuDano;
    public readonly List<(string nome, int dano)> Participantes = new List<(string, int)>();
    public bool Derrotado => Hp <= 0;
}

/// <summary>
/// Raids no estilo Pokémon GO:
/// - Alguns Encrypted Data viram ninho de raid por 1 hora. O ninho, o chefe e as estrelas saem de um sorteio pela
///   chave do ponto e pelo horário, então todos os jogadores veem a mesma raid (sem servidor para isso).
/// - A vida do chefe é compartilhada na nuvem (raids/{id}): cada jogador luta com o próprio parceiro e o dano soma.
///   Sem conta conectada, a raid funciona sozinho (vida guardada no aparelho).
/// - Quando o chefe cai, quem causou dano resgata a recompensa (EXP, bits, itens raros e dados de Scan do chefe).
/// - Dá para convidar amigos (publico/{amigo}/convites/{raid}); o convite deixa entrar de qualquer lugar.
/// </summary>
public static class Raids
{
    private const int JanelaMin = 120;   // a cada 2 h cada ponto pode ter uma raid
    private const int DuracaoMin = 90;  // 1h30 de raid dentro de cada janela de 2 h
    private const double Chance = 0.25; // chance de um ponto ter raid numa janela (~19% dos pontos com raid a qualquer hora)
    public const float TempoBatalha = 120f;

    /// <summary>Raid para abrir quando voltar ao mapa (depois da batalha).</summary>
    public static InfoRaid AbrirAoVoltar;

    // ------------------------------------------------------------ Onde e quando

    private static ulong Hash(string s, long n, int sal)
    {
        ulong h = 1469598103934665603UL ^ (ulong)sal * 0x9E3779B97F4A7C15UL;
        foreach (var c in s) { h ^= c; h *= 1099511628211UL; }
        h ^= (ulong)n; h *= 1099511628211UL;
        h ^= h >> 29; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 32;
        return h;
    }

    private static double U(ulong h) => (h >> 11) * (1.0 / (1UL << 53));

    /// <summary>A raid ativa (ou prestes a acabar) neste ponto agora, ou null.</summary>
    public static InfoRaid NoPonto(string chave, string lugar)
    {
        if (string.IsNullOrEmpty(chave)) return null;
        var agoraMin = Rede.Agora / 60;
        var janela = agoraMin / JanelaMin;
        if (U(Hash(chave, janela, 1)) >= Chance) return null;
        var inicioMin = janela * JanelaMin + (long)(U(Hash(chave, janela, 2)) * (JanelaMin - DuracaoMin));
        var info = new InfoRaid
        {
            Id = Limpar(chave) + "_" + janela,
            Inicio = inicioMin * 60,
            Fim = (inicioMin + DuracaoMin) * 60,
            Lugar = lugar,
        };
        if (!info.Ativa) return null;
        info.Estrelas = SortearEstrelas(U(Hash(chave, janela, 3)));
        var chefe = SortearChefe(info.Estrelas, U(Hash(chave, janela, 4)));
        if (chefe == null) return null;
        info.Especie = chefe.name;
        info.HpMax = HpDoChefe(chefe, info.Estrelas);
        return info;
    }

    private static string Limpar(string s)
    {
        var c = s.ToCharArray();
        for (var i = 0; i < c.Length; i++) if (!char.IsLetterOrDigit(c[i])) c[i] = '_';
        var r = new string(c);
        return r.Length > 80 ? r.Substring(0, 80) : r;
    }

    private static int SortearEstrelas(double u) => u < 0.35 ? 1 : u < 0.6 ? 2 : u < 0.8 ? 3 : u < 0.94 ? 4 : 5;

    private static DigimonBase SortearChefe(int estrelas, double u)
    {
        DigimonStage[] estagios;
        switch (estrelas)
        {
            case 1: estagios = new[] { DigimonStage.Champion }; break;
            case 2: estagios = new[] { DigimonStage.Champion, DigimonStage.Ultimate }; break;
            case 3: estagios = new[] { DigimonStage.Ultimate }; break;
            case 4: estagios = new[] { DigimonStage.Ultimate, DigimonStage.Mega }; break;
            default: estagios = new[] { DigimonStage.Mega }; break;
        }
        var lista = Digidex.Todos.Where(f => estagios.Contains(f.Stage)).ToList();
        if (lista.Count == 0) lista = Digidex.Todos.Where(f => f.Stage >= DigimonStage.Champion).ToList();
        return lista.Count == 0 ? null : lista[(int)(u * lista.Count) % lista.Count];
    }

    /// <summary>Nível de força do chefe (crescimento no estágio).</summary>
    public static int NivelChefe(int estrelas) => 4 + estrelas * 6;

    private static int HpDoChefe(DigimonBase f, int estrelas) =>
        Mathf.Max(100, new Digimon(f, NivelChefe(estrelas)).MaxHp * (3 + estrelas * 3));

    // ------------------------------------------------------------ Vida compartilhada

    private static DocumentReference Doc(InfoRaid r) => Rede.Banco.Collection("raids").Document(r.Id);

    /// <summary>Lê a vida e os participantes (cria a raid na nuvem se for o primeiro a abrir).</summary>
    public static IEnumerator Estado(InfoRaid r, Action<EstadoRaid> fim) => Atualizar(r, 0, fim);

    /// <summary>Soma o dano de uma batalha à vida compartilhada.</summary>
    public static IEnumerator RegistrarDano(InfoRaid r, int dano, Action<EstadoRaid> fim) => Atualizar(r, Mathf.Max(0, dano), fim);

    private static IEnumerator Atualizar(InfoRaid r, int dano, Action<EstadoRaid> fim)
    {
        var perfil = PerfilJogador.Atual;
        if (!Rede.Online)
        {
            // Sozinho, sem nuvem: o dano fica no aparelho.
            var salvo = perfil.raidsDano.Find(x => x.id == r.Id);
            if (dano > 0)
            {
                if (salvo == null) perfil.raidsDano.Add(salvo = new ItemSalvo { id = r.Id });
                salvo.quantidade += dano;
                perfil.Salvar();
            }
            var meu = salvo?.quantidade ?? 0;
            var e = new EstadoRaid { HpMax = r.HpMax, Hp = Mathf.Max(0, r.HpMax - meu), MeuDano = meu };
            if (meu > 0) e.Participantes.Add((perfil.nome, meu));
            fim?.Invoke(e);
            yield break;
        }

        var uid = Rede.Uid;
        var nome = perfil.nome;
        var doc = Doc(r);
        EstadoRaid estado = null;
        var tarefa = Rede.Banco.RunTransactionAsync(tx => tx.GetSnapshotAsync(doc).ContinueWith(t =>
        {
            var snap = t.Result;
            var hp = snap.Exists ? (int)Rede.Ler(snap, "hp", (long)r.HpMax) : r.HpMax;
            var danos = snap.Exists ? Rede.Ler<Dictionary<string, object>>(snap, "dano") ?? new Dictionary<string, object>() : new Dictionary<string, object>();
            var nomes = snap.Exists ? Rede.Ler<Dictionary<string, object>>(snap, "nomes") ?? new Dictionary<string, object>() : new Dictionary<string, object>();
            var aplicado = Math.Min(dano, hp);
            hp -= aplicado;
            var meuAntes = danos.TryGetValue(uid, out var v) ? Convert.ToInt32(v) : 0;
            if (aplicado > 0 || !snap.Exists)
            {
                var dados = new Dictionary<string, object>
                {
                    { "especie", r.Especie }, { "estrelas", r.Estrelas }, { "hpMax", r.HpMax }, { "hp", hp },
                    { "inicio", r.Inicio }, { "fim", r.Fim }, { "lugar", r.Lugar ?? "" },
                };
                if (aplicado > 0)
                {
                    dados["dano"] = new Dictionary<string, object> { { uid, meuAntes + aplicado } };
                    dados["nomes"] = new Dictionary<string, object> { { uid, nome } };
                    danos[uid] = meuAntes + aplicado;
                    nomes[uid] = nome;
                }
                tx.Set(doc, dados, SetOptions.MergeAll);
            }
            var e = new EstadoRaid { Hp = hp, HpMax = r.HpMax, MeuDano = danos.TryGetValue(uid, out var m) ? Convert.ToInt32(m) : 0 };
            foreach (var kv in danos)
                e.Participantes.Add((nomes.TryGetValue(kv.Key, out var n) ? n?.ToString() : "Tamer", Convert.ToInt32(kv.Value)));
            e.Participantes.Sort((a, b) => b.dano.CompareTo(a.dano));
            estado = e;
        }));
        string erro = null;
        yield return Rede.Esperar(tarefa, x => erro = x);
        if (erro != null || estado == null)
        {
            // Sem resposta da nuvem: mostra a raid cheia (o dano desta luta não se perde no aparelho).
            if (dano > 0)
            {
                var salvo = perfil.raidsDano.Find(x => x.id == r.Id);
                if (salvo == null) perfil.raidsDano.Add(salvo = new ItemSalvo { id = r.Id });
                salvo.quantidade += dano;
                perfil.Salvar();
            }
            estado = new EstadoRaid { Hp = r.HpMax, HpMax = r.HpMax };
        }
        fim?.Invoke(estado);
    }

    // ------------------------------------------------------------ Recompensa

    private static readonly string[] ItensRaros =
        { "large_recovery", "omni_disk", "gold_acorn", Itens.Digilure, "offense_chip", "defense_chip", "brain_chip", "quick_chip", "double_floppy", "sirloin", "training_manual" };

    public static bool PodeResgatar(InfoRaid r, EstadoRaid e) =>
        e != null && e.Derrotado && e.MeuDano > 0 && !PerfilJogador.Atual.raidsResgatadas.Contains(r.Id);

    /// <summary>Entrega a recompensa (uma vez por raid) e enfileira o popup.</summary>
    public static void Resgatar(InfoRaid r)
    {
        var p = PerfilJogador.Atual;
        if (p.raidsResgatadas.Contains(r.Id)) return;
        p.raidsResgatadas.Add(r.Id);
        if (p.raidsResgatadas.Count > 60) p.raidsResgatadas.RemoveAt(0);
        p.raidsVencidas++;
        var rnd = new System.Random(r.Id.GetHashCode() ^ Environment.TickCount);
        var xp = 500 * r.Estrelas;
        var bits = 200 * r.Estrelas;
        var itens = new Dictionary<string, int>();
        for (var i = 0; i < 1 + r.Estrelas; i++)
        {
            var id = ItensRaros[rnd.Next(ItensRaros.Length)];
            itens[id] = (itens.TryGetValue(id, out var n) ? n : 0) + 1;
        }
        p.GanharXp(xp);
        p.bits += bits;
        foreach (var kv in itens) p.AdicionarItem(kv.Key, kv.Value);
        var scan = p.AdicionarScan(r.Especie, 20 * r.Estrelas);
        var ovo = Ovos.Ganhar(p, r.Estrelas >= 4 ? 10 : r.Estrelas >= 2 ? 5 : 2, rnd); // ovo de presente
        Digidex.Registrar(p, r.Especie, false);
        if (p.Parceiro != null) CuidadoDigimon.Amizade(p.Parceiro, r.Estrelas);
        p.Salvar();
        AvisoNaTela.Mostrar($"Raid cleared! +{20 * r.Estrelas}% {r.Ficha?.Name.Trim()} data ({scan}%)" + (ovo != null ? $" and a {ovo.km} km egg!" : ""));
        TelaRecompensa.Enfileirar(new TelaRecompensa.Recompensa
        {
            XpTamer = xp, Amizade = r.Estrelas, Bits = bits,
            Itens = itens.Select(kv => new RecompensaItem(kv.Key, kv.Value)).ToArray()
        });
    }

    // ------------------------------------------------------------ Convites

    public static IEnumerator Convidar(Amigos.Ficha amigo, InfoRaid r, Action<string> fim)
    {
        if (!Rede.Online) { fim?.Invoke("Sign in to invite friends."); yield break; }
        var dados = new Dictionary<string, object>
        {
            { "de", PerfilJogador.Atual.nome }, { "deUid", Rede.Uid }, { "especie", r.Especie }, { "estrelas", r.Estrelas },
            { "inicio", r.Inicio }, { "fim", r.Fim }, { "lugar", r.Lugar ?? "" }, { "hpMax", r.HpMax },
        };
        string erro = null;
        yield return Rede.Esperar(Rede.Banco.Collection("publico").Document(amigo.Uid).Collection("convites").Document(r.Id).SetAsync(dados), e => erro = e);
        fim?.Invoke(erro == null ? $"Invite sent to {amigo.Nome}!" : "Couldn't send the invite.");
    }

    /// <summary>Convites de raid recebidos que ainda valem (os vencidos são apagados).</summary>
    public static IEnumerator Convites(Action<List<(InfoRaid raid, string de)>> fim)
    {
        var lista = new List<(InfoRaid, string)>();
        if (!Rede.Online) { fim?.Invoke(lista); yield break; }
        var col = Rede.Banco.Collection("publico").Document(Rede.Uid).Collection("convites");
        var ler = col.GetSnapshotAsync();
        string erro = null;
        yield return Rede.Esperar(ler, e => erro = e);
        if (erro != null) { fim?.Invoke(lista); yield break; }
        foreach (var d in ler.Result.Documents)
        {
            var r = new InfoRaid
            {
                Id = d.Id,
                Especie = Rede.Ler(d, "especie", ""),
                Estrelas = (int)Rede.Ler(d, "estrelas", 1L),
                Inicio = Rede.Ler(d, "inicio", 0L),
                Fim = Rede.Ler(d, "fim", 0L),
                Lugar = Rede.Ler(d, "lugar", ""),
                HpMax = (int)Rede.Ler(d, "hpMax", 1000L),
            };
            if (r.Fim <= Rede.Agora || r.Ficha == null) { col.Document(d.Id).DeleteAsync(); continue; }
            lista.Add((r, Rede.Ler(d, "de", "A friend")));
        }
        fim?.Invoke(lista);
    }

    public static void ApagarConvite(InfoRaid r)
    {
        if (Rede.Online) Rede.Banco.Collection("publico").Document(Rede.Uid).Collection("convites").Document(r.Id).DeleteAsync();
    }

    // ------------------------------------------------------------ Batalha

    /// <summary>Começa a batalha contra o chefe (a vida do chefe nesta luta = o que resta da vida compartilhada).</summary>
    public static bool Batalhar(InfoRaid r, EstadoRaid e)
    {
        var perfil = PerfilJogador.Atual;
        var parceiro = perfil.Parceiro;
        if (parceiro?.Ficha == null || r.Ficha == null) return false;
        CuidadoDigimon.Atualizar(parceiro);
        if (parceiro.vida <= 0.001f)
        {
            AvisoNaTela.Mostrar($"{parceiro.Ficha.Name.Trim()} has no HP left! Heal it first.");
            return false;
        }
        if (e.Derrotado) { AvisoNaTela.Mostrar("This raid boss was already defeated."); return false; }
        Encontro.IniciarRaid(r, e.Hp);
        return true;
    }
}
