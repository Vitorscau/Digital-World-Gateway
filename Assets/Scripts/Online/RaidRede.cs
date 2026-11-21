using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Firebase.Firestore;
using UnityEngine;

/// <summary>
/// Raid ao vivo (em grupo): a mesma luta em todos os celulares da sala.
///
/// O anfitrião (host da sala) abre raidLutas/{luta} com a escalação (a ordem do grupo, os dados de cada parceiro e
/// a vida do chefe), espera os outros chegarem na arena (raidLutas/{luta}/prontos/{uid}) e simula a luta inteira:
/// a IA do chefe e de todos os parceiros. A gravação é a do duelo (<see cref="DueloRede"/>), com N Digimon:
/// 0 = chefe, depois o grupo na ordem da escalação.
///
/// Os outros leem a escalação, montam o mesmo grupo (cada um vê o próprio parceiro com a câmera atrás dele), deixam
/// todos em modo espelho e tocam os blocos com um <see cref="ReprodutorDuelo"/>. O fim (e o dano de cada um, para a
/// tela de resultado) vem do anfitrião.
/// </summary>
public static class RaidRede
{
    /// <summary>Quanto o anfitrião espera os outros chegarem na arena.</summary>
    public const float EsperaGrupo = 15f;
    /// <summary>Quanto os outros esperam o anfitrião abrir a luta (senão lutam sozinhos, como antes).</summary>
    public const float EsperaLuta = 30f;
    /// <summary>Sem blocos novos do anfitrião por este tempo: a conexão caiu.</summary>
    public const float LimiteSemDados = 20f;

    public class Escalacao
    {
        public int Hp;
        /// <summary>O grupo na ordem da gravação (índice 1 em diante; 0 é o chefe).</summary>
        public readonly List<Raids.MembroSala> Grupo = new List<Raids.MembroSala>();
    }

    private static DocumentReference Doc(string luta) => Rede.Banco.Collection("raidLutas").Document(luta);

    public static CollectionReference Quadros(string luta) => Rede.Online ? Doc(luta).Collection("quadros") : null;

    /// <summary>Anfitrião: grava a escalação da luta. fim(erro).</summary>
    public static IEnumerator Abrir(string luta, int hp, List<Raids.MembroSala> grupo, Action<string> fim)
    {
        if (!Rede.Online) { fim?.Invoke("offline"); yield break; }
        var membros = new Dictionary<string, object>();
        foreach (var m in grupo) membros[m.Uid] = Raids.DadosDeMembro(m);
        var dados = new Dictionary<string, object>
        {
            { "host", Rede.Uid }, { "hp", hp }, { "em", Rede.Agora },
            { "ordem", grupo.Select(m => (object)m.Uid).ToList() },
            { "membros", membros },
        };
        yield return Rede.Esperar(Doc(luta).SetAsync(dados), fim);
    }

    /// <summary>Os outros: espera o anfitrião abrir a luta (até <paramref name="limite"/> s). fim(null) = não abriu.</summary>
    public static IEnumerator EsperarLuta(string luta, float limite, Action<Escalacao> fim)
    {
        var t0 = Time.realtimeSinceStartup;
        while (Rede.Online && Time.realtimeSinceStartup - t0 < limite)
        {
            var ler = Doc(luta).GetSnapshotAsync();
            string erro = null;
            yield return Rede.Esperar(ler, e => erro = e, 8f);
            if (erro == null && ler.Result != null && ler.Result.Exists)
            {
                var snap = ler.Result;
                var esc = new Escalacao { Hp = (int)Rede.Ler<long>(snap, "hp", 0) };
                var ordem = Rede.Ler<List<object>>(snap, "ordem");
                var membros = Rede.Ler<Dictionary<string, object>>(snap, "membros");
                if (ordem != null && membros != null)
                    foreach (var o in ordem)
                    {
                        var uid = o?.ToString();
                        if (!string.IsNullOrEmpty(uid) && membros.TryGetValue(uid, out var md) && md is Dictionary<string, object> d)
                            esc.Grupo.Add(Raids.MembroDe(uid, d));
                    }
                fim?.Invoke(esc.Hp > 0 && esc.Grupo.Count > 0 ? esc : null);
                yield break;
            }
            yield return new WaitForSecondsRealtime(1f);
        }
        fim?.Invoke(null);
    }

    /// <summary>Os outros: "cheguei na arena".</summary>
    public static void Pronto(string luta)
    {
        if (!Rede.Online) return;
        Doc(luta).Collection("prontos").Document(Rede.Uid).SetAsync(new Dictionary<string, object> { { "em", Rede.Agora } });
    }

    /// <summary>
    /// Anfitrião: espera todos de <paramref name="uids"/> chegarem na arena (ou o tempo acabar).
    /// progresso(prontos, total) a cada leitura.
    /// </summary>
    public static IEnumerator EsperarProntos(string luta, ICollection<string> uids, float limite, Action<int, int> progresso)
    {
        var t0 = Time.realtimeSinceStartup;
        while (Rede.Online && Time.realtimeSinceStartup - t0 < limite)
        {
            var ler = Doc(luta).Collection("prontos").GetSnapshotAsync();
            string erro = null;
            yield return Rede.Esperar(ler, e => erro = e, 5f);
            if (erro == null && ler.Result != null)
            {
                var prontos = ler.Result.Documents.Count(d => uids.Contains(d.Id));
                progresso?.Invoke(prontos, uids.Count);
                if (prontos >= uids.Count) yield break;
            }
            yield return new WaitForSecondsRealtime(1f);
        }
    }
}
