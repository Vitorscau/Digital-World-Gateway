using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Rolagem vertical dentro de uma página arrastável: arrasto mais de lado do que para cima/baixo vai para as páginas
/// (<see cref="PaginasArrastaveis"/>), o resto rola a lista normalmente.
/// </summary>
public class RolagemPaginas : ScrollRect
{
    public PaginasArrastaveis Paginas;
    private bool _deLado;

    public override void OnBeginDrag(PointerEventData e)
    {
        _deLado = Paginas != null && UnityEngine.Mathf.Abs(e.delta.x) > UnityEngine.Mathf.Abs(e.delta.y);
        if (_deLado) Paginas.OnBeginDrag(e);
        else base.OnBeginDrag(e);
    }

    public override void OnDrag(PointerEventData e)
    {
        if (_deLado) Paginas.OnDrag(e);
        else base.OnDrag(e);
    }

    public override void OnEndDrag(PointerEventData e)
    {
        if (_deLado) Paginas.OnEndDrag(e);
        else base.OnEndDrag(e);
        _deLado = false;
    }
}
