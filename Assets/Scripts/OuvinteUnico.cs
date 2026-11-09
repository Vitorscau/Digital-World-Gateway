using UnityEngine;

/// <summary>
/// Garante um só AudioListener ligado (com dois, o Unity reclama e o som pode falhar ou sair do lugar errado).
/// Fica o da câmera principal; os outros são desligados. Confere de tempos em tempos, porque câmeras e
/// cenas aparecem durante o jogo (batalha, AR, cenas carregadas por cima).
/// </summary>
public class OuvinteUnico : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        var go = new GameObject("OuvinteUnico") { hideFlags = HideFlags.HideInHierarchy };
        DontDestroyOnLoad(go);
        go.AddComponent<OuvinteUnico>();
    }

    private float _proxima;

    private void Update()
    {
        if (Time.unscaledTime < _proxima) return;
        _proxima = Time.unscaledTime + 0.5f;

        var ouvintes = FindObjectsByType<AudioListener>(FindObjectsSortMode.None);
        if (ouvintes.Length == 0)
        {
            // Cena sem nenhum (ex.: câmera criada por código): põe um na câmera principal.
            var cam = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
            if (cam != null) cam.gameObject.AddComponent<AudioListener>();
            return;
        }
        if (ouvintes.Length == 1) { ouvintes[0].enabled = true; return; } // sobrou um que tinha sido desligado

        // Preferência: o da câmera principal; senão, o primeiro ligado.
        AudioListener fica = null;
        var principal = Camera.main;
        if (principal != null) fica = principal.GetComponent<AudioListener>();
        // (o da câmera principal vale mesmo se foi desligado antes, quando ela ainda não era a principal)
        if (fica == null || !fica.gameObject.activeInHierarchy)
            fica = null;
        if (fica == null)
            foreach (var o in ouvintes)
                if (o.isActiveAndEnabled) { fica = o; break; }
        if (fica == null) fica = ouvintes[0];

        foreach (var o in ouvintes)
            if (o != fica && o.enabled) o.enabled = false;
        if (fica != null && !fica.enabled) fica.enabled = true;
    }
}
