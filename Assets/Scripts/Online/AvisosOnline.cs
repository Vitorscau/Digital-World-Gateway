using UnityEngine;

/// <summary>
/// Liga/desliga os avisos de pedidos de amizade e convites de raid com o jogo fechado (Assets/Plugins/Android/AvisoAmigos.java:
/// o Android consulta o Firestore a cada ~15 min e mostra uma notificação). Segue a opção de notificações de Settings
/// e só vale com conta Google conectada. Fora do Android (editor) não faz nada.
/// </summary>
public static class AvisosOnline
{
    private const string Classe = "com.digimongateway.avisos.AvisoAmigos";
    private static bool? _ligado;

    /// <summary>Agenda ou cancela a verificação conforme a opção de notificações e o login.</summary>
    public static void Atualizar()
    {
        var ligar = PerfilJogador.Atual != null && PerfilJogador.Atual.notificacoes && Rede.Online;
        if (_ligado == ligar) return;
        _ligado = ligar;
        Chamar(ligar ? "agendar" : "cancelar");
    }

    /// <summary>O jogo já mostrou este pedido (ou convite): o celular não precisa notificar depois.</summary>
    public static void MarcarVisto(string id) => Chamar("marcarVisto", id);

    private static void Chamar(string metodo, string id = null)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var atividade = unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var contexto = atividade.Call<AndroidJavaObject>("getApplicationContext");
            using var classe = new AndroidJavaClass(Classe);
            if (id == null) classe.CallStatic(metodo, contexto);
            else classe.CallStatic(metodo, contexto, id);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[AvisosOnline] " + metodo + ": " + e.Message);
        }
#endif
    }
}
