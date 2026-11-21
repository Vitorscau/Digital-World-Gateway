using System;
using System.Collections;
using System.Collections.Generic;
using Firebase.Firestore;
using UnityEngine;

/// <summary>
/// Amigos pela nuvem (precisa de conta Google conectada).
/// - Cada Tamer tem um código de 8 letras (<see cref="MeuCodigo"/>) e uma ficha pública em publico/{uid}
///   (nome, nível, parceiro, código, visto por último).
/// - Pedido: publico/{amigo}/pedidos/{eu}. Aceitar grava publico/{eu}/amigos/{ele} e publico/{ele}/amigos/{eu}.
/// - As regras do Firestore para isso estão em firestore.rules (na raiz do projeto).
/// </summary>
public static class Amigos
{
    public class Ficha
    {
        public string Uid, Nome, Codigo, Parceiro;
        public long Nivel, VistoEm;
        /// <summary>A raid em que o amigo entrou (com a sala aberta, se houver); null = nenhuma agora.</summary>
        public InfoRaid Raid;
        public bool Online => Rede.Agora - VistoEm < 5 * 60;

        public string VistoTexto
        {
            get
            {
                if (VistoEm <= 0) return "";
                var s = Rede.Agora - VistoEm;
                if (s < 5 * 60) return "Online";
                if (s < 3600) return $"{s / 60} min ago";
                if (s < 86400) return $"{s / 3600} h ago";
                return $"{s / 86400} d ago";
            }
        }
    }

    private const string Alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // sem I, O, 0, 1 (não confunde)

    /// <summary>Código de amigo (fixo para cada conta).</summary>
    public static string MeuCodigo => CodigoDe(Rede.Uid);

    public static string CodigoDe(string uid)
    {
        if (string.IsNullOrEmpty(uid)) return "--------";
        ulong h = 1469598103934665603UL;
        foreach (var c in uid) { h ^= c; h *= 1099511628211UL; }
        var s = new char[8];
        for (var i = 0; i < 8; i++) { s[i] = Alfabeto[(int)(h % 32)]; h /= 32; }
        return new string(s);
    }

    public static string Formatar(string codigo) => codigo != null && codigo.Length == 8 ? codigo.Substring(0, 4) + "-" + codigo.Substring(4) : codigo;

    public static string Limpar(string codigo) => (codigo ?? "").ToUpperInvariant().Replace("-", "").Replace(" ", "").Trim();

    private static DocumentReference Publico(string uid) => Rede.Banco.Collection("publico").Document(uid);

    /// <summary>Atualiza a minha ficha pública (nome, nível, parceiro, visto agora) e registra o código.</summary>
    public static IEnumerator Publicar()
    {
        if (!Rede.Online) yield break;
        var p = PerfilJogador.Atual;
        var dados = new Dictionary<string, object>
        {
            { "nome", p.nome }, { "nivel", p.nivel }, { "codigo", MeuCodigo },
            { "parceiro", p.Parceiro?.Ficha != null ? p.Parceiro.Ficha.name : "" }, { "vistoEm", Rede.Agora },
        };
        yield return Rede.Esperar(Publico(Rede.Uid).SetAsync(dados, SetOptions.MergeAll));
        yield return Rede.Esperar(Rede.Banco.Collection("codigos").Document(MeuCodigo)
            .SetAsync(new Dictionary<string, object> { { "uid", Rede.Uid } }));
    }

    private static Ficha FichaDe(DocumentSnapshot d) => new Ficha
    {
        Uid = d.Id,
        Nome = Rede.Ler(d, "nome", "Tamer"),
        Codigo = Rede.Ler(d, "codigo", ""),
        Parceiro = Rede.Ler(d, "parceiro", ""),
        Nivel = Rede.Ler(d, "nivel", 1L),
        VistoEm = Rede.Ler(d, "vistoEm", 0L),
        Raid = Raids.DeDados(Rede.Ler<Dictionary<string, object>>(d, "raid")),
    };

    /// <summary>Quantos pedidos de amizade estão esperando resposta (da última verificação; mostrado no ícone Friends).</summary>
    public static int PedidosPendentes;

    private const string ChaveAvisados = "amigos_pedidos_avisados";

    /// <summary>O jogo já mostrou a janela deste pedido? (para não repetir a cada verificação nem ao reabrir)</summary>
    public static bool JaAvisado(string uid) => ("," + PlayerPrefs.GetString(ChaveAvisados, "") + ",").Contains("," + uid + ",");

    /// <summary>Marca o pedido como mostrado (no jogo e para a notificação do celular não repetir).</summary>
    public static void MarcarAvisado(string uid)
    {
        if (string.IsNullOrEmpty(uid)) return;
        AvisosOnline.MarcarVisto("pedido_" + uid);
        if (JaAvisado(uid)) return;
        var atual = PlayerPrefs.GetString(ChaveAvisados, "");
        var lista = new List<string>(atual.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) { uid };
        if (lista.Count > 100) lista.RemoveRange(0, lista.Count - 100);
        PlayerPrefs.SetString(ChaveAvisados, string.Join(",", lista));
        PlayerPrefs.Save();
    }

    /// <summary>Manda um pedido de amizade pelo código. <paramref name="fim"/> recebe a mensagem para mostrar.</summary>
    public static IEnumerator EnviarPedido(string codigo, Action<string> fim)
    {
        if (!Rede.Online) { fim?.Invoke("Sign in with Google (Settings) to add friends."); yield break; }
        codigo = Limpar(codigo);
        if (codigo.Length != 8) { fim?.Invoke("A friend code has 8 characters."); yield break; }
        if (codigo == MeuCodigo) { fim?.Invoke("That's your own code!"); yield break; }

        var ler = Rede.Banco.Collection("codigos").Document(codigo).GetSnapshotAsync();
        string erro = null;
        yield return Rede.Esperar(ler, e => erro = e);
        if (erro != null) { fim?.Invoke(Motivo(erro, "Couldn't connect")); yield break; }
        var uid = Rede.Ler(ler.Result, "uid", "");
        if (string.IsNullOrEmpty(uid)) { fim?.Invoke("No Tamer found with this code."); yield break; }

        var p = PerfilJogador.Atual;
        var pedido = new Dictionary<string, object> { { "nome", p.nome }, { "codigo", MeuCodigo }, { "nivel", p.nivel }, { "em", Rede.Agora } };
        yield return Rede.Esperar(Publico(uid).Collection("pedidos").Document(Rede.Uid).SetAsync(pedido), e => erro = e);
        fim?.Invoke(erro == null ? "Friend request sent!" : Motivo(erro, "Couldn't send the request"));
    }

    /// <summary>
    /// Mensagem de erro com o motivo: "permissão negada" quase sempre é a regra do Firestore que não foi publicada
    /// (firestore.rules); sem resposta é a internet.
    /// </summary>
    private static string Motivo(string erro, string inicio)
    {
        var e = (erro ?? "").ToLowerInvariant();
        if (e.Contains("permission")) return inicio + ": the server refused it (friend rules not set up on the server).";
        if (e.Contains("no response") || e.Contains("unavailable") || e.Contains("network") || e.Contains("offline"))
            return inicio + ": no internet connection. Try again.";
        if (e.Contains("unauthenticated") || e.Contains("auth")) return inicio + ": sign in again with Google (Settings).";
        return inicio + $" ({(erro.Length > 60 ? erro.Substring(0, 60) : erro)}). Try again.";
    }

    /// <summary>Pedidos de amizade recebidos.</summary>
    public static IEnumerator Pedidos(Action<List<Ficha>> fim)
    {
        var lista = new List<Ficha>();
        if (!Rede.Online) { fim?.Invoke(lista); yield break; }
        var ler = Publico(Rede.Uid).Collection("pedidos").GetSnapshotAsync();
        string erro = null;
        yield return Rede.Esperar(ler, e => erro = e);
        if (erro == null) foreach (var d in ler.Result.Documents) lista.Add(FichaDe(d));
        fim?.Invoke(lista);
    }

    /// <summary>Lista de amigos, com a ficha pública atualizada de cada um.</summary>
    public static IEnumerator Lista(Action<List<Ficha>> fim)
    {
        var lista = new List<Ficha>();
        if (!Rede.Online) { fim?.Invoke(lista); yield break; }
        var ler = Publico(Rede.Uid).Collection("amigos").GetSnapshotAsync();
        string erro = null;
        yield return Rede.Esperar(ler, e => erro = e);
        if (erro != null) { fim?.Invoke(lista); yield break; }
        foreach (var d in ler.Result.Documents)
        {
            var f = FichaDe(d);
            var pub = Publico(d.Id).GetSnapshotAsync();
            yield return Rede.Esperar(pub, null, 8f);
            if (pub.IsCompleted && !pub.IsFaulted && pub.Result.Exists) { f = FichaDe(pub.Result); f.Uid = d.Id; }
            lista.Add(f);
        }
        lista.Sort((a, b) => b.VistoEm.CompareTo(a.VistoEm));
        fim?.Invoke(lista);
    }

    public static IEnumerator Aceitar(Ficha pedido, Action<string> fim)
    {
        if (!Rede.Online) yield break;
        var p = PerfilJogador.Atual;
        var agora = Rede.Agora;
        string erro = null;
        yield return Rede.Esperar(Publico(Rede.Uid).Collection("amigos").Document(pedido.Uid).SetAsync(
            new Dictionary<string, object> { { "nome", pedido.Nome }, { "codigo", pedido.Codigo }, { "desde", agora } }), e => erro ??= e);
        yield return Rede.Esperar(Publico(pedido.Uid).Collection("amigos").Document(Rede.Uid).SetAsync(
            new Dictionary<string, object> { { "nome", p.nome }, { "codigo", MeuCodigo }, { "desde", agora } }), e => erro ??= e);
        yield return Rede.Esperar(Publico(Rede.Uid).Collection("pedidos").Document(pedido.Uid).DeleteAsync());
        fim?.Invoke(erro == null ? $"{pedido.Nome} is now your friend!" : "Couldn't accept. Try again.");
    }

    public static IEnumerator Recusar(Ficha pedido)
    {
        if (!Rede.Online) yield break;
        yield return Rede.Esperar(Publico(Rede.Uid).Collection("pedidos").Document(pedido.Uid).DeleteAsync());
    }

    public static IEnumerator Remover(Ficha amigo)
    {
        if (!Rede.Online) yield break;
        yield return Rede.Esperar(Publico(Rede.Uid).Collection("amigos").Document(amigo.Uid).DeleteAsync());
        yield return Rede.Esperar(Publico(amigo.Uid).Collection("amigos").Document(Rede.Uid).DeleteAsync());
    }
}
