using UnityEngine;

/// <summary>
/// Segura um osso do modelo onde o código mandar, por cima da animação (roda no LateUpdate, depois do Animator).
/// Usado para o míssil que já faz parte do modelo (ex.: J_tomahawk do MetalGarurumon) voar até o inimigo.
/// </summary>
public class OssoGuiado : MonoBehaviour
{
    public Vector3 Posicao;
    public Quaternion Rotacao = Quaternion.identity;
    public Vector3 Escala = Vector3.one;
    /// <summary>Escondido (escala zero): depois que o míssil explode, ele não volta a aparecer na animação.</summary>
    public bool Escondido;

    private void LateUpdate()
    {
        if (Escondido)
        {
            transform.localScale = Vector3.zero;
            return;
        }
        transform.SetPositionAndRotation(Posicao, Rotacao);
        transform.localScale = Escala;
    }
}
