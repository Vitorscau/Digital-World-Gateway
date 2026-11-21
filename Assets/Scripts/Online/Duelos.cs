using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Firebase.Firestore;
using UnityEngine;

/// <summary>
/// Duelo entre amigos em tempo real (precisa de conta Google conectada e do amigo no mapa).
/// - Convite: duelos/{id} com de/para, estado ("convite" → "aceito" / "recusado" / "cancelado") e o parceiro de cada um.
/// - Luta: os dois carregam a arena e só começam quando os dois estão prontos (duelos/{id}/lados/{uid}.pronto).
///   Quem desafiou é o anfitrião: simula a luta inteira e grava tudo (<see cref="DueloRede"/>); o convidado toca a
///   mesma luta uns segundos depois — mesmas posições, técnicas, golpes, números e o mesmo vencedor.
/// - Fim: quem cai perde; no fim do tempo ganha quem tem mais vida (decidido no anfitrião);
///   sem notícias do outro por <see cref="LimiteSemResposta"/> s, vitória por desistência.
/// - Duelo é amistoso: não mexe em pontos de PvP nem dá prêmios.
/// </summary>
public static class Duelos
{
    public const float TempoConvite = 60f;
    public const float LimiteSemResposta = 15f;

    public class Convite
    {
        public string Id, De, DeNome;
        public DigimonSalvo Digimon;
        public long Em;
    }

    private static CollectionReference Colecao => Rede.Banco.Collection("duelos");
    private static DocumentReference Lado(string id, string uid) => Colecao.Document(id).Collection("lados").Document(uid);

    /// <summary>Reabrir a tela de amigos ao voltar para o mapa (depois de um duelo).</summary>
    public static bool AbrirAmigosAoVoltar;

    // ------------------------------------------------------------ Convite

    /// <summary>
    /// Desafia um amigo e espera a resposta (até <see cref="TempoConvite"/> s). <paramref name="status"/> recebe o texto
    /// para mostrar; <paramref name="aceito"/> é chamado com o id do duelo e o adversário quando ele aceita.
    /// </summary>
    public static IEnumerator Desafiar(Amigos.Ficha amigo, Action<string> status, Func<bool> cancelado, Action<string, OponentePvp> aceito)
    {
        var p = PerfilJogador.Atual;
        if (!Rede.Online) { status?.Invoke("Sign in with Google (Settings) to duel."); yield break; }
        if (p.Parceiro?.Ficha == null) { status?.Invoke("You need a partner to duel."); yield break; }

        var id = $"{Rede.Uid}_{amigo.Uid}_{Rede.Agora}";
        var doc = Colecao.Document(id);
        var dados = new Dictionary<string, object>
        {
            { "de", Rede.Uid }, { "deNome", p.nome }, { "para", amigo.Uid }, { "paraNome", amigo.Nome },
            { "estado", "convite" }, { "digimonDe", JsonUtility.ToJson(p.Parceiro) }, { "em", Rede.Agora },
        };
        string erro = null;
        yield return Rede.Esperar(doc.SetAsync(dados), e => erro = e);
        if (erro != null) { status?.Invoke("Couldn't send the challenge. Check your internet."); yield break; }

        var t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < TempoConvite)
        {
            if (cancelado()) { doc.UpdateAsync("estado", "cancelado"); yield break; }
            var resta = Mathf.CeilToInt(TempoConvite - (Time.realtimeSinceStartup - t0));
            status?.Invoke($"Waiting for {amigo.Nome} to accept... {resta}s");
            var ler = doc.GetSnapshotAsync();
            yield return Rede.Esperar(ler, null, 6f);
            if (ler.IsCompleted && !ler.IsFaulted && ler.Result.Exists)
            {
                var estado = Rede.Ler(ler.Result, "estado", "");
                if (estado == "aceito")
                {
                    var op = Oponente(Rede.Ler(ler.Result, "digimonPara", ""), amigo.Nome, amigo.Uid);
                    if (op == null) { status?.Invoke("Couldn't read your friend's partner."); yield break; }
                    aceito?.Invoke(id, op);
                    yield break;
                }
                if (estado == "recusado") { status?.Invoke($"{amigo.Nome} declined the duel."); yield break; }
            }
            yield return new WaitForSecondsRealtime(1.5f);
        }
        doc.UpdateAsync("estado", "cancelado");
        status?.Invoke($"{amigo.Nome} didn't answer. Make sure they're on the map.");
    }

    /// <summary>Desafios recebidos que ainda valem (enviados há menos de <see cref="TempoConvite"/> s).</summary>
    public static IEnumerator Recebidos(Action<List<Convite>> fim)
    {
        var lista = new List<Convite>();
        if (!Rede.Online) { fim?.Invoke(lista); yield break; }
        var ler = Colecao.WhereEqualTo("para", Rede.Uid).WhereEqualTo("estado", "convite").GetSnapshotAsync();
        string erro = null;
        yield return Rede.Esperar(ler, e => erro = e, 8f);
        if (erro == null)
            foreach (var d in ler.Result.Documents)
            {
                var em = Rede.Ler(d, "em", 0L);
                if (Rede.Agora - em > TempoConvite) continue;
                DigimonSalvo dig = null;
                try { dig = JsonUtility.FromJson<DigimonSalvo>(Rede.Ler(d, "digimonDe", "")); } catch { }
                lista.Add(new Convite { Id = d.Id, De = Rede.Ler(d, "de", ""), DeNome = Rede.Ler(d, "deNome", "Tamer"), Digimon = dig, Em = em });
            }
        fim?.Invoke(lista);
    }

    /// <summary>Aceita o desafio (se ainda estiver de pé). <paramref name="fim"/> recebe o erro (null = pode começar).</summary>
    public static IEnumerator Aceitar(Convite c, Action<string> fim)
    {
        var p = PerfilJogador.Atual;
        if (p.Parceiro?.Ficha == null) { fim?.Invoke("You need a partner to duel."); yield break; }
        var doc = Colecao.Document(c.Id);
        var ler = doc.GetSnapshotAsync();
        yield return Rede.Esperar(ler, null, 8f);
        if (!ler.IsCompleted || ler.IsFaulted || !ler.Result.Exists || Rede.Ler(ler.Result, "estado", "") != "convite")
        {
            fim?.Invoke("This challenge is no longer available.");
            yield break;
        }
        string erro = null;
        yield return Rede.Esperar(doc.UpdateAsync(new Dictionary<string, object>
        {
            { "estado", "aceito" }, { "digimonPara", JsonUtility.ToJson(p.Parceiro) }, { "aceitoEm", Rede.Agora },
        }), e => erro = e);
        fim?.Invoke(erro == null ? null : "Couldn't accept. Check your internet.");
    }

    public static void Recusar(Convite c)
    {
        if (Rede.Online) Colecao.Document(c.Id).UpdateAsync("estado", "recusado");
    }

    public static OponentePvp Oponente(string json, string nome, string uid)
    {
        DigimonSalvo dig = null;
        try { dig = JsonUtility.FromJson<DigimonSalvo>(json); } catch { }
        if (dig?.Ficha == null) return null;
        dig.vida = 1f;
        return new OponentePvp { Nome = nome, Uid = uid, Digimon = dig, Origem = "duel", Pontos = 0 };
    }

    /// <summary>
    /// Vai para a arena do duelo. <paramref name="anfitriao"/> = quem desafiou: simula a luta e manda para o outro
    /// (<see cref="DueloRede"/>); o convidado só repete.
    /// </summary>
    public static void Comecar(string id, OponentePvp oponente, bool anfitriao)
    {
        PerfilJogador.Atual.batalhas++;
        Digidex.Registrar(PerfilJogador.Atual, oponente.Digimon.especie, false);
        Encontro.IniciarDuelo(id, oponente, anfitriao);
    }

    // ------------------------------------------------------------ Durante a luta (pronto e sinal de vida)

    public static bool ProntoDele;
    /// <summary>Hora local (realtimeSinceStartup) da última notícia do adversário; -1 = nenhuma ainda.</summary>
    public static float RecebidoEm = -1f;

    private static ListenerRegistration _ouvinte;

    /// <summary>Começa a ouvir o lado do adversário (pronto + sinal de vida).</summary>
    public static void Escutar(string id, string uidDele)
    {
        Parar();
        ProntoDele = false;
        RecebidoEm = -1f;
        if (!Rede.Online) return;
        _ouvinte = Lado(id, uidDele).Listen(snap =>
        {
            if (snap == null || !snap.Exists) return;
            ProntoDele = Rede.Ler(snap, "pronto", false);
            RecebidoEm = Time.realtimeSinceStartup;
        });
    }

    public static void Parar()
    {
        _ouvinte?.Stop();
        _ouvinte = null;
    }

    /// <summary>Publica o meu lado: pronto na arena e "ainda estou aqui" (chame a cada ~2 s).</summary>
    public static void Publicar(string id, bool pronto)
    {
        if (!Rede.Online) return;
        Lado(id, Rede.Uid).SetAsync(new Dictionary<string, object> { { "pronto", pronto }, { "em", Rede.Agora } });
    }
}
