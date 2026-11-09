using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Balão de fala do parceiro na HUD, no estilo do Digimon World: mostra o que ele está precisando
/// (carne = fome, cocô = sujeira, Zzz = cansado, gotas = triste), com a animação do ícone.
/// Com mais de uma necessidade, alterna entre elas. Sem nenhuma, some.
/// Imagens em Resources/UI/Baloes (geradas por Tools/Digimon Nexus/Gerar balões de necessidade).
/// </summary>
public class BalaoNecessidade : MonoBehaviour
{
    private const string Pasta = "UI/Baloes";
    private const float PassoQuadro = 0.28f;
    private const float TempoPorNecessidade = 2.4f;

    private Image _balao, _icone;
    private RectTransform _rt;
    private Vector2 _posBase;
    private readonly List<Sprite[]> _ativas = new List<Sprite[]>();
    private int _qual, _quadro;
    private float _tempoQuadro, _tempoNecessidade;

    private static readonly Dictionary<string, Sprite[]> _cache = new Dictionary<string, Sprite[]>();

    /// <summary>Monta o balão dentro de <paramref name="area"/> (o ícone fica no corpo do balão, acima do bico).</summary>
    public static BalaoNecessidade Criar(RectTransform area)
    {
        var b = area.gameObject.AddComponent<BalaoNecessidade>();
        b._rt = area;
        b._posBase = area.anchoredPosition;
        var quadros = Quadros("balao", 31);
        b._balao = FigmaUI.Imagem(area, quadros != null ? quadros[0] : null);
        b._balao.preserveAspect = true;
        // Corpo do balão: os 31 x 33 px da imagem; o ícone (16 x 16) vai no meio do corpo, sem o bico.
        var icone = new GameObject("Icone", typeof(RectTransform)).GetComponent<RectTransform>();
        icone.SetParent(area, false);
        icone.anchorMin = new Vector2(7.5f / 31f, 1f - 23.5f / 33f);
        icone.anchorMax = new Vector2(23.5f / 31f, 1f - 7.5f / 33f);
        icone.offsetMin = icone.offsetMax = Vector2.zero;
        b._icone = FigmaUI.Imagem(icone, null);
        b._icone.preserveAspect = true;
        b.gameObject.SetActive(false);
        return b;
    }

    /// <summary>Atualiza pelo estado do parceiro (chame quando o perfil mudar).</summary>
    public void Atualizar(DigimonSalvo d)
    {
        _ativas.Clear();
        if (d != null)
        {
            if (d.fome < 30f) Somar("carne");
            if (d.cocos > 0) Somar("coco");
            if (CuidadoDigimon.HoraDeDormir()) Somar("sono"); // dormindo (dorme junto com o Tamer, 23h às 8h)
            if (d.humor < 30f) Somar("triste");
            if (d.ferido) Somar("ferido"); // curativo: perdeu muitas lutas (cure com Bandage)
        }
        if (_ativas.Count == 0) { gameObject.SetActive(false); return; }
        gameObject.SetActive(true);
        if (_qual >= _ativas.Count) _qual = 0;
        Mostrar();
    }

    private void Somar(string nome)
    {
        var q = Quadros(nome, 16);
        if (q != null) _ativas.Add(q);
    }

    private void Update()
    {
        if (_ativas.Count == 0) return;
        var dt = Time.unscaledDeltaTime;
        _tempoQuadro += dt;
        _tempoNecessidade += dt;
        if (_ativas.Count > 1 && _tempoNecessidade >= TempoPorNecessidade)
        {
            _tempoNecessidade = 0f;
            _qual = (_qual + 1) % _ativas.Count;
            _quadro = 0;
            Mostrar();
        }
        if (_tempoQuadro >= PassoQuadro)
        {
            _tempoQuadro -= PassoQuadro;
            _quadro++;
            Mostrar();
        }
        // Balançando de leve, como um balão de fala.
        if (_rt != null) _rt.anchoredPosition = _posBase + Vector2.up * (Mathf.Round(Mathf.Sin(Time.unscaledTime * 3f) * 2f) * 2f);
    }

    private void Mostrar()
    {
        var q = _ativas[_qual];
        _icone.sprite = q[_quadro % q.Length];
    }

    /// <summary>Corta uma tira de Resources/UI/Baloes em quadros de largura <paramref name="largura"/>.</summary>
    private static Sprite[] Quadros(string nome, int largura)
    {
        if (_cache.TryGetValue(nome, out var q)) return q;
        var tex = Resources.Load<Texture2D>(Pasta + "/" + nome);
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            var n = Mathf.Max(1, tex.width / largura);
            q = new Sprite[n];
            for (var i = 0; i < n; i++)
                q[i] = Sprite.Create(tex, new Rect(i * largura, 0, largura, tex.height), new Vector2(0.5f, 0.5f), largura);
        }
        _cache[nome] = q;
        return q;
    }
}
