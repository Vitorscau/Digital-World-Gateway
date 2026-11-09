using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Páginas lado a lado que trocam arrastando o dedo para o lado (ou por <see cref="Ir"/>), com os pontinhos de
/// página. Fica numa área transparente atrás das páginas; listas com rolagem dentro delas usam
/// <see cref="RolagemPaginas"/> para passar o arrasto de lado para cá.
/// </summary>
public class PaginasArrastaveis : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public RectTransform[] Paginas;
    public Image[] Pontos;
    /// <summary>Chamado quando a página muda (índice novo).</summary>
    public System.Action<int> AoMudar;

    public int Atual { get; private set; }

    private float _deslocamento; // quanto as páginas estão fora do lugar (arrasto ou animação)
    private float _velocidade;
    private bool _arrastando;
    private Canvas _canvas;

    private const float Distancia = FigmaUI.Largura;

    private void Start() => Posicionar();

    public void Ir(int pagina)
    {
        pagina = Mathf.Clamp(pagina, 0, Paginas.Length - 1);
        if (pagina == Atual) return;
        _deslocamento += (pagina - Atual) * Distancia; // continua de onde está e desliza até o lugar
        Atual = pagina;
        Ativar(true);
        AoMudar?.Invoke(Atual);
        AtualizarPontos();
    }

    public void OnBeginDrag(PointerEventData e)
    {
        _arrastando = true;
        Ativar(true);
    }

    public void OnDrag(PointerEventData e)
    {
        if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
        var dx = e.delta.x / (_canvas != null ? _canvas.scaleFactor : 1f);
        // Nas pontas a página resiste (não tem para onde ir).
        var naPonta = (Atual == 0 && _deslocamento + dx > 0) || (Atual == Paginas.Length - 1 && _deslocamento + dx < 0);
        _deslocamento += naPonta ? dx * 0.3f : dx;
        Posicionar();
    }

    public void OnEndDrag(PointerEventData e)
    {
        _arrastando = false;
        var limite = Distancia * 0.15f;
        if (_deslocamento < -limite && Atual < Paginas.Length - 1) Ir(Atual + 1);
        else if (_deslocamento > limite && Atual > 0) Ir(Atual - 1);
    }

    private void Update()
    {
        if (_arrastando || Mathf.Abs(_deslocamento) < 0.5f && _velocidade == 0f) return;
        _deslocamento = Mathf.SmoothDamp(_deslocamento, 0f, ref _velocidade, 0.12f, Mathf.Infinity, Time.unscaledDeltaTime);
        if (Mathf.Abs(_deslocamento) < 0.5f)
        {
            _deslocamento = 0f;
            _velocidade = 0f;
            Ativar(false); // parou: só a página atual fica ligada
        }
        Posicionar();
    }

    private void Posicionar()
    {
        for (var i = 0; i < Paginas.Length; i++)
        {
            var p = Paginas[i];
            if (p == null) continue;
            p.anchoredPosition = new Vector2((i - Atual) * Distancia + _deslocamento, p.anchoredPosition.y);
        }
        if (!_arrastando && _deslocamento == 0f) Ativar(false);
        AtualizarPontos();
    }

    /// <summary>Durante o arrasto/animação todas aparecem; parado, só a atual.</summary>
    private void Ativar(bool todas)
    {
        for (var i = 0; i < Paginas.Length; i++)
            if (Paginas[i] != null) Paginas[i].gameObject.SetActive(todas || i == Atual);
    }

    private void AtualizarPontos()
    {
        if (Pontos == null) return;
        for (var i = 0; i < Pontos.Length; i++)
            if (Pontos[i] != null) Pontos[i].color = new Color(1, 1, 1, i == Atual ? 1f : 0.4f);
    }
}
