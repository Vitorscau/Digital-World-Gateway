using System.Collections;
using UnityEngine;
using UnityEngine.XR.Management;

/// <summary>
/// Liga o AR (ARCore + Lightship) só quando o jogador vai entrar numa cena de AR, durante a tela de carregamento.
/// Ligar o AR na abertura do app ("Initialize XR on Startup") travava o celular alguns segundos logo depois das
/// splash screens, antes do login; por isso essa opção fica desligada no Android.
/// </summary>
public static class XrSobDemanda
{
    public static bool EhCenaAR(string cena) => cena == Cenas.AR || cena == Cenas.BatalhaAR;

    /// <summary>Inicia o AR se ainda não estiver ligado (devagar, sem travar a tela de carregamento).</summary>
    public static IEnumerator Garantir()
    {
        var s = XRGeneralSettings.Instance;
        if (s == null || s.Manager == null || s.Manager.activeLoader != null) yield break;
        yield return s.Manager.InitializeLoader();
        if (s.Manager.activeLoader != null) s.Manager.StartSubsystems();
        else Debug.LogWarning("[XR] Não consegui ligar o AR neste aparelho.");
    }
}
