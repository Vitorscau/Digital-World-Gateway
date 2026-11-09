using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// O toque no mapa (Digimon selvagem, Encrypted Data) deve ser ignorado? Sim quando há uma tela aberta ou quando o
/// dedo está em cima de qualquer elemento da interface. Faz o raycast da UI na hora (o IsPointerOverGameObject falha no
/// celular com o Input System: o toque chega ao OnMouseDown antes da UI saber onde o dedo está).
/// </summary>
public static class ToqueUI
{
    private static readonly List<RaycastResult> _resultados = new List<RaycastResult>();

    public static bool Bloqueado()
    {
        if (TelaFigma.AlgumaAberta) return true;
        var es = EventSystem.current;
        if (es == null) return false;
        if (es.IsPointerOverGameObject()) return true;
        Vector2 posicao;
        if (Input.touchCount > 0)
        {
            var t = Input.GetTouch(0);
            if (es.IsPointerOverGameObject(t.fingerId)) return true;
            posicao = t.position;
        }
        else posicao = Input.mousePosition;
        _resultados.Clear();
        es.RaycastAll(new PointerEventData(es) { position = posicao }, _resultados);
        return _resultados.Count > 0;
    }
}
