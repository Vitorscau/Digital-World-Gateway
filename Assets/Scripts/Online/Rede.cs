using System;
using System.Collections;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

/// <summary>Ajudas para falar com o Firestore em corrotinas (amigos e raids).</summary>
public static class Rede
{
    public static bool Online => ContaJogador.Banco != null && !string.IsNullOrEmpty(ContaJogador.Uid);
    public static FirebaseFirestore Banco => ContaJogador.Banco;
    public static string Uid => ContaJogador.Uid;

    public static long Agora => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    /// <summary>Espera a tarefa (até <paramref name="limite"/> s) e chama <paramref name="fim"/> com o erro (null = deu certo).</summary>
    public static IEnumerator Esperar(Task tarefa, Action<string> fim = null, float limite = 15f)
    {
        var t0 = Time.realtimeSinceStartup;
        while (!tarefa.IsCompleted && Time.realtimeSinceStartup - t0 < limite) yield return null;
        string erro = null;
        if (!tarefa.IsCompleted) erro = "no response";
        else if (tarefa.IsFaulted || tarefa.IsCanceled) erro = tarefa.Exception != null ? tarefa.Exception.GetBaseException().Message : "failed";
        if (erro != null) Debug.LogWarning("[Rede] " + erro);
        fim?.Invoke(erro);
    }

    /// <summary>Roda uma corrotina sem dono (sobrevive à troca de cena).</summary>
    public static Coroutine Rodar(IEnumerator rotina) => Executor.Instancia.StartCoroutine(rotina);

    private class Executor : MonoBehaviour
    {
        private static Executor _instancia;
        public static Executor Instancia
        {
            get
            {
                if (_instancia == null)
                {
                    var go = new GameObject("Rede");
                    go.hideFlags = HideFlags.HideInHierarchy;
                    UnityEngine.Object.DontDestroyOnLoad(go);
                    _instancia = go.AddComponent<Executor>();
                }
                return _instancia;
            }
        }
    }

    public static T Ler<T>(DocumentSnapshot doc, string campo, T padrao = default)
    {
        if (doc == null || !doc.Exists) return padrao;
        try { return doc.TryGetValue(campo, out T v) ? v : padrao; }
        catch { return padrao; }
    }
}
