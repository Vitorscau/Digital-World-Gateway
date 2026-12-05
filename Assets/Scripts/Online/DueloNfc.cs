using UnityEngine;

/// <summary>
/// Ponte com o plugin Android do duelo por NFC (Plugins/Android/DueloNfc.java): procura outro celular encostado,
/// troca "uid|nome" dos dois Tamers e devolve quem é o outro. Só funciona no Android com NFC; no editor não faz nada.
/// </summary>
public static class DueloNfc
{
    public enum Estado { SemNfc, Desligado, Pronto }

    public struct Par
    {
        public string Uid, Nome;
        /// <summary>Quem manda o convite: o de menor uid (os dois celulares chegam na mesma resposta).</summary>
        public bool SouAnfitriao;
    }

    private const string Classe = "com.digimongateway.nfc.DueloNfc";

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject Atividade()
    {
        using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            return unity.GetStatic<AndroidJavaObject>("currentActivity");
    }
#endif

    public static Estado Situacao()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var c = new AndroidJavaClass(Classe))
            using (var a = Atividade())
                return (Estado)c.CallStatic<int>("estado", a);
        }
        catch { return Estado.SemNfc; }
#else
        return Estado.SemNfc;
#endif
    }

    /// <summary>Começa a procurar outro celular com a tela NFC Duel aberta.</summary>
    public static void Ligar()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        var nome = (PerfilJogador.Atual.nome ?? "Tamer").Replace("|", "/");
        if (nome.Length > 24) nome = nome.Substring(0, 24);
        try
        {
            using (var c = new AndroidJavaClass(Classe))
            using (var a = Atividade())
                c.CallStatic("ligar", a, $"{Rede.Uid}|{nome}");
        }
        catch (System.Exception e) { Debug.LogWarning("[NFC] " + e.Message); }
#endif
    }

    public static void Desligar()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var c = new AndroidJavaClass(Classe))
            using (var a = Atividade())
                c.CallStatic("desligar", a);
        }
        catch { }
#endif
    }

    /// <summary>O outro celular encostado (uma vez), ou null.</summary>
    public static Par? Pegar()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        string r = null;
        try { using (var c = new AndroidJavaClass(Classe)) r = c.CallStatic<string>("pegar"); }
        catch { }
        if (string.IsNullOrEmpty(r)) return null;
        var partes = r.Split('|');
        if (partes.Length < 3 || string.IsNullOrEmpty(partes[1]) || partes[1] == Rede.Uid) return null;
        return new Par
        {
            Uid = partes[1],
            Nome = string.IsNullOrEmpty(partes[2]) ? "Tamer" : partes[2],
            SouAnfitriao = string.CompareOrdinal(Rede.Uid, partes[1]) < 0,
        };
#else
        return null;
#endif
    }
}
