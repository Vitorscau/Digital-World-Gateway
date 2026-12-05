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
    /// <summary>Sala (lobby) do convite: o uid de quem criou a sala; null = qualquer sala aberta.</summary>
    public string Sala;

    public DigimonBase Ficha => CatalogoDigimon.Buscar(Especie);
    public bool Ativa => Rede.Agora >= Inicio && Rede.Agora < Fim;
    public TimeSpan Resta => TimeSpan.FromSeconds(Math.Max(0, Fim - Rede.Agora));
    public string TextoEstrelas => new string('*', Estrelas);
}

/// <summary>
/// Raids no estilo Pokémon GO:
/// - Alguns Encrypted Data viram ninho de raid. O ninho, o chefe e as estrelas saem de um sorteio pela chave do ponto
///   e pelo horário, então todos os jogadores veem a mesma raid (sem servidor para isso).
/// - Entrar gasta um Raid Pass; a raid fica "paga" e vira uma aba na barra de tarefas. Cada tentativa começa com o
///   chefe de vida cheia: perdeu ou acabou o tempo, tenta de novo sem gastar outro passe enquanto a raid durar.
/// - Venceu: a recompensa entra na hora (EXP, bits, itens raros, Black Gear, às vezes um fragmento de brasão).
/// - Dá para convidar amigos (publico/{amigo}/convites/{raid}); os amigos também veem a raid em publico/{uid}.raid.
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
        if (U(Hash(chave, janela, 1)) >= Math.Min(0.9, Chance * EventosJogo.MultChanceRaid)) return null; // (eventos: mais ninhos com raid)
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
        // Evento com chefes próprios: parte dos ninhos usa um deles (o mesmo para todos: todos leem o mesmo evento).
        var (chefesEvento, fracaoEvento) = EventosJogo.ChefesRaid();
        if (chefesEvento.Count > 0 && U(Hash(chave, janela, 5)) < fracaoEvento)
            chefe = chefesEvento[(int)(U(Hash(chave, janela, 6)) * chefesEvento.Count) % chefesEvento.Count];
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
        Mathf.Max(100, new Digimon(f, NivelChefe(estrelas)).MaxHp * (1 + estrelas)); // por tentativa (sozinho); em grupo, HpDaLuta

    // ------------------------------------------------------------ Tentativas (cada luta começa com o chefe cheio)

    private static DocumentReference Doc(InfoRaid r) => Rede.Banco.Collection("raids").Document(r.Id);

    /// <summary>Vida do chefe numa tentativa: cheia, e mais forte quanto mais gente lutar junto (+50% por aliado).</summary>
    public static int HpDaLuta(InfoRaid r, int aliados) => Mathf.RoundToInt(r.HpMax * (1f + 0.5f * Mathf.Max(0, aliados)));

    /// <summary>Já venceu este chefe (e ganhou a recompensa)?</summary>
    public static bool Vencida(InfoRaid r) => r != null && PerfilJogador.Atual.raidsResgatadas.Contains(r.Id);

    /// <summary>Já entrou nesta raid com o passe? Então tentar de novo não gasta outro.</summary>
    public static bool Paga(InfoRaid r) => r != null && PerfilJogador.Atual.raidPaga == r.Id;

    private static InfoRaid _minha;

    /// <summary>
    /// A raid em que o jogador entrou com o passe e ainda não venceu (fica como aba na barra de tarefas, para
    /// ir à Bag ou à loja e voltar). null quando acabou, venceu ou não pagou nenhuma.
    /// </summary>
    public static InfoRaid Minha => _minha != null && _minha.Ativa && Paga(_minha) && !Vencida(_minha) ? _minha : null;

    /// <summary>Raid aberta por último, de onde o jogador foi à Bag/loja (para voltar a ela).</summary>
    public static InfoRaid Visitada;
    public static PontoDados PontoVisitado;
    /// <summary>Foi da raid para a Bag/loja: ao fechar, volta para a raid (no tema sem barra de tarefas).</summary>
    public static bool VoltarAoFechar;

    /// <summary>A raid da aba na barra de tarefas: a paga ou a última aberta (se ainda estiver ativa).</summary>
    public static InfoRaid DaAba => Minha ?? (Visitada != null && Visitada.Ativa && !Vencida(Visitada) ? Visitada : null);

    /// <summary>Entrou na raid com o passe: as próximas tentativas nela são grátis.</summary>
    public static void Marcar(InfoRaid r)
    {
        var p = PerfilJogador.Atual;
        _minha = r;
        if (p.raidPaga != r.Id) { p.raidPaga = r.Id; p.Salvar(); }
        PublicarMinhaRaid();
    }

    /// <summary>Saiu antes da primeira luta (o passe voltou): a raid deixa de estar paga.</summary>
    private static void Desmarcar()
    {
        var p = PerfilJogador.Atual;
        _minha = null;
        if (!string.IsNullOrEmpty(p.raidPaga)) { p.raidPaga = ""; p.Salvar(); }
        PublicarMinhaRaid();
    }

    /// <summary>
    /// Mostra aos amigos em que raid estou (publico/{uid}.raid), com a sala aberta, se houver: na lista de amigos
    /// aparece "Join" para entrar junto. Sem raid, apaga.
    /// </summary>
    public static void PublicarMinhaRaid()
    {
        if (!Rede.Online) return;
        var r = Minha;
        object valor = FieldValue.Delete;
        if (r != null)
        {
            var g = MeuGrupo;
            valor = new Dictionary<string, object>
            {
                { "id", r.Id }, { "especie", r.Especie }, { "estrelas", r.Estrelas }, { "inicio", r.Inicio }, { "fim", r.Fim },
                { "lugar", r.Lugar ?? "" }, { "hpMax", r.HpMax }, { "sala", g != null && g.Raid.Id == r.Id ? g.Sala?.Host ?? "" : "" },
            };
        }
        Rede.Banco.Collection("publico").Document(Rede.Uid).UpdateAsync(new Dictionary<string, object> { { "raid", valor } });
    }

    /// <summary>A raid que um amigo publicou (null se não tiver ou já acabou).</summary>
    public static InfoRaid DeDados(Dictionary<string, object> d)
    {
        if (d == null) return null;
        string Txt(string k) => d.TryGetValue(k, out var v) ? v?.ToString() ?? "" : "";
        long Num(string k) => d.TryGetValue(k, out var v) && v != null ? Convert.ToInt64(v) : 0L;
        var r = new InfoRaid
        {
            Id = Txt("id"), Especie = Txt("especie"), Estrelas = (int)Num("estrelas"), Inicio = Num("inicio"), Fim = Num("fim"),
            Lugar = Txt("lugar"), HpMax = (int)Num("hpMax"), Sala = Txt("sala"),
        };
        if (string.IsNullOrEmpty(r.Sala)) r.Sala = null;
        return string.IsNullOrEmpty(r.Id) || r.Ficha == null || !r.Ativa || r.HpMax <= 0 ? null : r;
    }

    // ------------------------------------------------------------ Recompensa

    private static readonly string[] ItensRaros =
        { "large_recovery", "omni_disk", "gold_acorn", Itens.Digilure, "offense_chip", "defense_chip", "brain_chip", "quick_chip", "double_floppy", "sirloin", "training_manual" };

    /// <summary>Chance de um fragmento de brasão na recompensa: 20% numa raid de 1 estrela, +10% por estrela.</summary>
    public static double ChanceFragmento(int estrelas) => Math.Min(0.7, 0.1 + 0.1 * estrelas);

    /// <summary>Chance de um Digi-Egg (armadura) na recompensa: baixa, 3% numa raid de 1 estrela, +1% por estrela (7% na de 5).</summary>
    public static double ChanceDigiEgg(int estrelas) => 0.02 + 0.01 * estrelas;

    /// <summary>Chance de um Accelerator na recompensa: bem rara, 1% em qualquer raid.</summary>
    public static double ChanceAcelerador(int estrelas) => 0.01;

    /// <summary>Venceu o chefe: entrega a recompensa na hora (uma vez por raid) e enfileira o popup.</summary>
    public static void Resgatar(InfoRaid r)
    {
        var p = PerfilJogador.Atual;
        if (p.raidsResgatadas.Contains(r.Id)) return;
        p.raidsResgatadas.Add(r.Id);
        if (_minha != null && _minha.Id == r.Id) _minha = null; // a aba da raid some
        if (p.raidPaga == r.Id) p.raidPaga = "";
        PublicarMinhaRaid();
        if (p.raidsResgatadas.Count > 60) p.raidsResgatadas.RemoveAt(0);
        p.raidsVencidas++;
        var rnd = new System.Random(r.Id.GetHashCode() ^ Environment.TickCount);
        var xp = PerfilJogador.XpTamer(500 * r.Estrelas);
        var bits = Mathf.RoundToInt(200 * r.Estrelas * EventosJogo.MultBits); // (x bônus de evento)
        var itens = new Dictionary<string, int>();
        for (var i = 0; i < 1 + r.Estrelas; i++)
        {
            var id = ItensRaros[rnd.Next(ItensRaros.Length)];
            itens[id] = (itens.TryGetValue(id, out var n) ? n : 0) + 1;
        }
        // Itens de missão: todo chefe derrotado solta um Black Gear; às vezes vem um fragmento de brasão (Crest).
        itens[Itens.BlackGear] = 1;
        if (rnd.NextDouble() < ChanceFragmento(r.Estrelas))
            itens[Itens.IdFragmento(Itens.Brasoes[rnd.Next(Itens.Brasoes.Length)])] = 1;
        // Raro: um Digi-Egg (digivolução de armadura). Sorteia entre os que o jogador ainda não tem (se já tiver
        // todos, qualquer um).
        // (Só os ovos que funcionam hoje: alguma armadura deles existe no jogo.)
        var ativos = Digivolucao.OvosQueFuncionam();
        if (ativos.Count > 0 && rnd.NextDouble() < ChanceDigiEgg(r.Estrelas))
        {
            var faltam = ativos.Where(b => p.Quantidade(Itens.IdDigiEgg(b)) == 0).ToArray();
            var lista = faltam.Length > 0 ? faltam : ativos.ToArray();
            itens[Itens.IdDigiEgg(lista[rnd.Next(lista.Length)])] = 1;
        }
        // Raro: um Accelerator (adianta a digivolução em 1 h).
        if (rnd.NextDouble() < ChanceAcelerador(r.Estrelas)) itens[Itens.Acelerador] = 1;
        p.GanharXp(xp);
        p.bits += bits;
        foreach (var kv in itens) p.AdicionarItem(kv.Key, kv.Value);
        Missoes.RegistrarItem(Itens.BlackGear, itens.TryGetValue(Itens.BlackGear, out var gears) ? gears : 0); // missões "Get a Black Gear from a Raid"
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
            { "sala", r.Sala ?? "" },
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
                Sala = Rede.Ler(d, "sala", ""),
            };
            if (string.IsNullOrEmpty(r.Sala)) r.Sala = null;
            if (r.Fim <= Rede.Agora || r.Ficha == null) { col.Document(d.Id).DeleteAsync(); continue; }
            lista.Add((r, Rede.Ler(d, "de", "A friend")));
        }
        fim?.Invoke(lista);
    }

    public static void ApagarConvite(InfoRaid r)
    {
        if (Rede.Online) Rede.Banco.Collection("publico").Document(Rede.Uid).Collection("convites").Document(r.Id).DeleteAsync();
    }

    // ------------------------------------------------------------ Passe de raid

    /// <summary>Item "Raid Pass" (um grátis por dia; os outros vêm de prêmios).</summary>
    public const string ItemPasse = "raid_pass";
    /// <summary>Quantos Raid Pass cabem na Bag (o grátis do dia não conta).</summary>
    public const int MaxPassesBag = 2;
    private static string Hoje => DateTime.Now.ToString("yyyy-MM-dd");
    public static bool PasseGratisHoje => PerfilJogador.Atual.passeGratisDia != Hoje;
    /// <summary>Quantos passes dá para usar agora (o grátis do dia + os da Bag).</summary>
    public static int Passes => (PasseGratisHoje ? 1 : 0) + PerfilJogador.Atual.Quantidade(ItemPasse);

    /// <summary>
    /// Gasta um passe para entrar na raid (primeiro o grátis do dia). Retorna "gratis", "item", "pago" (já entrou
    /// nesta raid antes: tentar de novo não gasta) ou null se não tiver nenhum.
    /// </summary>
    public static string GastarPasse(InfoRaid r)
    {
        var p = PerfilJogador.Atual;
        if (Paga(r)) return "pago";
        if (PasseGratisHoje) { p.passeGratisDia = Hoje; p.Salvar(); return "gratis"; }
        if (p.GastarItem(ItemPasse)) { p.Salvar(); return "item"; }
        return null;
    }

    /// <summary>Devolve o passe (saiu da sala antes de a luta começar).</summary>
    public static void DevolverPasse(string tipo, InfoRaid r)
    {
        var p = PerfilJogador.Atual;
        if (tipo == "gratis") p.passeGratisDia = "";
        else if (tipo == "item") p.AdicionarItem(ItemPasse);
        else return; // "pago": não gastou nada nesta entrada
        p.Salvar();
        if (Paga(r)) Desmarcar(); // devolveu o passe: a raid não está mais paga
    }

    // ------------------------------------------------------------ Sala (lobby): todos lutam juntos quando o tempo acaba

    /// <summary>Segundos de espera na sala antes de todos lutarem juntos.</summary>
    public const int TempoSala = 360; // 6 min de espera na sala (o host pode começar antes)
    public const int MaxNaSala = 6;

    /// <summary>Um Tamer na sala e o parceiro dele (status e técnicas, para aparecer lutando ao lado dos outros).</summary>
    public class MembroSala
    {
        public string Uid, Nome, Especie;
        public float[] Status;
        public int Amizade;
        public readonly List<string> Equipadas = new List<string>();
        public bool SouEu => Uid == (Rede.Online ? Rede.Uid : "eu");

        /// <summary>O parceiro dele como um Digimon de luta (só para esta batalha).</summary>
        public DigimonSalvo ComoDigimon() => new DigimonSalvo
        {
            id = "aliado_" + Uid, especie = Especie, status = Status != null ? (float[])Status.Clone() : null, amizade = Amizade,
            vida = 1f, tecnicas = new List<string>(Equipadas), equipadas = new List<string>(Equipadas),
        };
    }

    public class SalaRaid
    {
        public string Host;
        public long Inicio;
        public readonly List<MembroSala> Membros = new List<MembroSala>();
        /// <summary>Ainda dá para entrar (faltam mais de 3 s).</summary>
        public bool Aberta => Rede.Agora < Inicio - 3;
        public int Resta => (int)Math.Max(0, Inicio - Rede.Agora);
        /// <summary>Eu sou o host (quem entrou primeiro e criou a sala): posso começar antes do tempo acabar.</summary>
        public bool SouHost => Host == (Rede.Online ? Rede.Uid : "eu");
    }

    private static Dictionary<string, object> DadosDoMembro()
    {
        var p = PerfilJogador.Atual;
        var d = p.Parceiro;
        TecnicasDigimon.Garantir(d);
        return new Dictionary<string, object>
        {
            { "nome", p.nome }, { "especie", d.especie }, { "amizade", d.amizade }, { "em", Rede.Agora },
            { "status", CrescimentoDigimon.Status(d).Select(v => (object)(double)v).ToList() },
            { "equipadas", d.equipadas.Select(v => (object)v).ToList() },
        };
    }

    public static MembroSala EuNaSala()
    {
        var p = PerfilJogador.Atual;
        var d = p.Parceiro;
        TecnicasDigimon.Garantir(d);
        var m = new MembroSala { Uid = Rede.Online ? Rede.Uid : "eu", Nome = p.nome, Especie = d.especie, Status = CrescimentoDigimon.Status(d), Amizade = d.amizade };
        m.Equipadas.AddRange(d.equipadas);
        return m;
    }

    private static Dictionary<string, SalaRaid> SalasDe(DocumentSnapshot snap)
    {
        var salas = new Dictionary<string, SalaRaid>();
        if (snap == null || !snap.Exists) return salas;
        var todas = Rede.Ler<Dictionary<string, object>>(snap, "salas");
        if (todas == null) return salas;
        foreach (var kv in todas)
        {
            if (!(kv.Value is Dictionary<string, object> s)) continue;
            var sala = new SalaRaid { Host = kv.Key, Inicio = s.TryGetValue("inicio", out var i) ? Convert.ToInt64(i) : 0L };
            if (s.TryGetValue("membros", out var mm) && mm is Dictionary<string, object> membros)
                foreach (var m in membros)
                    if (m.Value is Dictionary<string, object> md) sala.Membros.Add(MembroDe(m.Key, md));
            salas[kv.Key] = sala;
        }
        return salas;
    }

    /// <summary>Um membro gravado no Firestore (o mesmo formato de <see cref="DadosDeMembro"/>).</summary>
    public static MembroSala MembroDe(string uid, Dictionary<string, object> md)
    {
        var membro = new MembroSala
        {
            Uid = uid,
            Nome = md.TryGetValue("nome", out var n) ? n?.ToString() : "Tamer",
            Especie = md.TryGetValue("especie", out var e) ? e?.ToString() : "",
            Amizade = md.TryGetValue("amizade", out var a) ? Convert.ToInt32(a) : 0,
        };
        if (md.TryGetValue("status", out var st) && st is IList<object> lista)
            membro.Status = lista.Select(v => Convert.ToSingle(v)).ToArray();
        if (md.TryGetValue("equipadas", out var eq) && eq is IList<object> eqs)
            membro.Equipadas.AddRange(eqs.Select(v => v?.ToString()).Where(v => !string.IsNullOrEmpty(v)));
        return membro;
    }

    /// <summary>Um membro no formato do Firestore (o contrário de <see cref="MembroDe"/>).</summary>
    public static Dictionary<string, object> DadosDeMembro(MembroSala m) => new Dictionary<string, object>
    {
        { "nome", m.Nome ?? "Tamer" }, { "especie", m.Especie ?? "" }, { "amizade", m.Amizade },
        { "status", (m.Status ?? new float[0]).Select(v => (object)(double)v).ToList() },
        { "equipadas", m.Equipadas.Select(v => (object)v).ToList() },
    };

    /// <summary>
    /// Quem simula a luta do grupo (raid ao vivo): o host da sala, se ainda estiver nela; senão o primeiro da sala
    /// (pela ordem do uid, igual em todos os celulares).
    /// </summary>
    public static string AnfitriaoDa(SalaRaid sala)
    {
        if (sala == null || sala.Membros.Count == 0) return null;
        if (sala.Membros.Exists(m => m.Uid == sala.Host)) return sala.Host;
        return sala.Membros.Select(m => m.Uid).OrderBy(u => u, StringComparer.Ordinal).First();
    }

    /// <summary>
    /// Entra numa sala da raid: a do convite (se ainda estiver aberta), senão a sala aberta com mais gente, senão cria
    /// uma nova (a contagem começa agora). Sem conta conectada, a sala é só sua. fim(sala, erro).
    /// </summary>
    public static IEnumerator EntrarNaSala(InfoRaid r, Action<SalaRaid, string> fim)
    {
        if (!Rede.Online)
        {
            var solo = new SalaRaid { Host = "eu", Inicio = Rede.Agora + 10 };
            solo.Membros.Add(EuNaSala());
            fim?.Invoke(solo, null);
            yield break;
        }
        var ler = Doc(r).GetSnapshotAsync();
        string erro = null;
        yield return Rede.Esperar(ler, e => erro = e);
        if (erro != null) { fim?.Invoke(null, "Couldn't reach the raid. Try again."); yield break; }
        var salas = SalasDe(ler.Result);
        SalaRaid escolhida = null;
        if (!string.IsNullOrEmpty(r.Sala) && salas.TryGetValue(r.Sala, out var doConvite) && doConvite.Aberta && doConvite.Membros.Count < MaxNaSala)
            escolhida = doConvite;
        if (escolhida == null)
            escolhida = salas.Values.Where(s => s.Aberta && s.Membros.Count < MaxNaSala).OrderByDescending(s => s.Membros.Count).FirstOrDefault();
        var nova = escolhida == null;
        var host = nova ? Rede.Uid : escolhida.Host;
        var sala = new Dictionary<string, object>
        {
            { "host", host },
            { "membros", new Dictionary<string, object> { { Rede.Uid, DadosDoMembro() } } },
        };
        if (nova) sala["inicio"] = Rede.Agora + TempoSala;
        var dados = new Dictionary<string, object>
        {
            { "especie", r.Especie }, { "estrelas", r.Estrelas }, { "hpMax", r.HpMax }, { "inicio", r.Inicio }, { "fim", r.Fim }, { "lugar", r.Lugar ?? "" },
            { "salas", new Dictionary<string, object> { { host, sala } } },
        };
        yield return Rede.Esperar(Doc(r).SetAsync(dados, SetOptions.MergeAll), e => erro = e);
        if (erro != null) { fim?.Invoke(null, "Couldn't join the raid. Try again."); yield break; }
        r.Sala = host;
        SalaRaid lida = null;
        yield return LerSala(r, host, s => lida = s);
        fim?.Invoke(lida, lida == null ? "Couldn't join the raid. Try again." : null);
    }

    /// <summary>Lê a sala (quem está nela e quando começa).</summary>
    public static IEnumerator LerSala(InfoRaid r, string host, Action<SalaRaid> fim)
    {
        if (!Rede.Online || string.IsNullOrEmpty(host)) { fim?.Invoke(null); yield break; }
        var ler = Doc(r).GetSnapshotAsync();
        string erro = null;
        yield return Rede.Esperar(ler, e => erro = e, 10f);
        if (erro != null) { fim?.Invoke(null); yield break; }
        fim?.Invoke(SalasDe(ler.Result).TryGetValue(host, out var s) ? s : null);
    }

    /// <summary>Segundos entre o host apertar "Start" e a luta começar (dá tempo de todos da sala lerem o novo horário).</summary>
    private const int FolgaInicio = 5;

    /// <summary>
    /// O host começa a raid antes do tempo: o horário de início da sala vira "daqui a pouco" e a sala fecha.
    /// Os outros da sala leem o horário novo (na tela da raid ou no mapa) e todos lutam juntos.
    /// </summary>
    public static void ComecarAgora(InfoRaid r, SalaRaid sala)
    {
        if (sala == null || !sala.SouHost || sala.Resta <= FolgaInicio) return;
        sala.Inicio = Rede.Agora + (Rede.Online && sala.Membros.Count > 1 ? FolgaInicio : 0);
        if (Rede.Online)
            Doc(r).UpdateAsync(new Dictionary<string, object> { { $"salas.{sala.Host}.inicio", sala.Inicio } });
    }

    private static bool _lendoGrupo;
    private static float _proximaLeituraGrupo;

    /// <summary>
    /// Chamado pelo mapa a cada quadro: relê a sala do grupo de tempos em tempos (quem entrou e se o host começou
    /// antes), mesmo com a tela da raid fechada.
    /// </summary>
    public static void VigiarGrupo()
    {
        var g = MeuGrupo;
        if (g?.Sala == null || !Rede.Online || _lendoGrupo || Time.unscaledTime < _proximaLeituraGrupo) return;
        _proximaLeituraGrupo = Time.unscaledTime + 3f;
        _lendoGrupo = true;
        Rede.Rodar(LerGrupo(g));
    }

    private static IEnumerator LerGrupo(Grupo g)
    {
        SalaRaid lida = null;
        yield return LerSala(g.Raid, g.Sala.Host, s => lida = s);
        _lendoGrupo = false;
        if (lida == null || MeuGrupo != g) yield break;
        var eu = g.Sala.Membros.Find(m => m.SouEu);
        if (!lida.Membros.Exists(m => m.SouEu) && eu != null) lida.Membros.Insert(0, eu); // ainda gravando
        lida.Inicio = Math.Min(lida.Inicio, g.Sala.Inicio); // o início só adianta (o host pode ter começado e a leitura ser antiga)
        g.Sala = lida;
    }

    /// <summary>Sai da sala antes de começar (o passe é devolvido por quem chama).</summary>
    public static void SairDaSala(InfoRaid r, string host)
    {
        if (!Rede.Online || string.IsNullOrEmpty(host)) return;
        Doc(r).UpdateAsync(new Dictionary<string, object> { { $"salas.{host}.membros.{Rede.Uid}", FieldValue.Delete } });
    }

    /// <summary>O grupo (sala) em que o jogador está esperando a luta começar. Continua valendo fora da tela da raid.</summary>
    public class Grupo
    {
        public InfoRaid Raid;
        public SalaRaid Sala;
        public string Passe;   // "gratis" / "item": devolvido se sair antes de começar ("pago": tentativa grátis)
    }

    public static Grupo MeuGrupo;

    /// <summary>Sai do grupo antes de começar (tira o nome da sala e devolve o passe).</summary>
    public static void SairDoGrupo()
    {
        var g = MeuGrupo;
        if (g == null) return;
        MeuGrupo = null;
        SairDaSala(g.Raid, g.Sala?.Host);
        DevolverPasse(g.Passe, g.Raid);
        PublicarMinhaRaid(); // a sala não está mais aberta
    }

    /// <summary>A contagem do grupo acabou (a luta tem que começar).</summary>
    public static bool GrupoNaHora => MeuGrupo != null && MeuGrupo.Sala != null && MeuGrupo.Sala.Resta <= 0;

    /// <summary>
    /// No mapa: se a contagem do grupo acabou e a tela da raid não está aberta, a luta em grupo começa do mesmo jeito.
    /// </summary>
    public static bool VerificarGrupo()
    {
        var g = MeuGrupo;
        if (!GrupoNaHora) return false;
        if (!g.Raid.Ativa) { MeuGrupo = null; AvisoNaTela.Mostrar("The raid ended before your group started."); return false; }
        return BatalharEmGrupo(g.Raid, g.Sala);
    }

    /// <summary>
    /// A contagem da sala acabou: todos os Tamers da sala lutam juntos (os outros parceiros como aliados).
    /// Cada tentativa começa com o chefe de vida cheia (mais forte com mais gente).
    /// </summary>
    public static bool BatalharEmGrupo(InfoRaid r, SalaRaid sala)
    {
        MeuGrupo = null; // a luta começou: o passe fica gasto (as próximas tentativas nesta raid são grátis)
        PublicarMinhaRaid();
        var perfil = PerfilJogador.Atual;
        var parceiro = perfil.Parceiro;
        if (parceiro?.Ficha == null || r.Ficha == null) return false;
        if (Vencida(r)) { AvisoNaTela.Mostrar("You already beat this raid boss."); return false; }
        var aliados = sala != null ? sala.Membros.Where(m => !m.SouEu && CatalogoDigimon.Buscar(m.Especie) != null).Take(MaxNaSala - 1).ToList() : new List<MembroSala>();
        // Raid ao vivo: com outros Tamers e conectado, um celular simula a luta e os outros veem a mesma luta.
        string luta = null;
        var anfitriao = false;
        if (Rede.Online && aliados.Count > 0)
        {
            luta = $"{r.Id}_{sala.Host}_{sala.Inicio}";
            anfitriao = AnfitriaoDa(sala) == Rede.Uid;
        }
        Encontro.IniciarRaid(r, HpDaLuta(r, aliados.Count), aliados, luta, anfitriao);
        return true;
    }
}
