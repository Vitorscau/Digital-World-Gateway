using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Janela de missões (no lugar do painel que subia de baixo): moldura do projeto como Bag/Storage, abas
/// Story / Daily / Special no topo e a lista de cartões (<see cref="ListaMissoes"/>) rolando embaixo.
/// </summary>
public class TelaMissoes : TelaFigma
{
    private static readonly (string rotulo, CategoriaMissao cat)[] Abas =
    {
        ("Story", CategoriaMissao.Historia), ("Daily", CategoriaMissao.Diaria), ("Special", CategoriaMissao.Especial),
    };

    private ListaMissoes _lista;
    private CategoriaMissao _atual = CategoriaMissao.Historia;
    private readonly List<(TMP_Text texto, CategoriaMissao cat)> _rotulos = new List<(TMP_Text, CategoriaMissao)>();

    /// <summary>Abre já numa aba.</summary>
    public static TelaMissoes Abrir(CategoriaMissao aba)
    {
        var t = Abrir<TelaMissoes>();
        t.Trocar(aba);
        return t;
    }

    protected override void Construir()
    {
        MontarMolduraComTitulo("Missions");

        // Abas (tocar troca a lista; a escolhida fica sublinhada).
        const float e = 0.62f, w = 395f * e, gap = 18f;
        var x0 = (FigmaUI.Largura - (Abas.Length * w + (Abas.Length - 1) * gap)) / 2f;
        for (var i = 0; i < Abas.Length; i++)
        {
            var (rotulo, cat) = Abas[i];
            var b = FigmaUI.BotaoBack(Raiz, x0 + i * (w + gap), 215f, () => Trocar(cat), rotulo, e);
            _rotulos.Add((b.GetComponentInChildren<TMP_Text>(), cat));
        }
        FigmaUI.Divisor(Raiz, 335f);

        // Lista dos cartões (mesma largura dos cartões do painel antigo: 935).
        const float largura = 935f;
        var area = FigmaUI.Ret(Raiz, "Lista", (FigmaUI.Largura - largura) / 2f, 360f, largura, 1660f);
        var conteudo = TelaStorage.Rolagem(area);
        var v = conteudo.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 40f;
        v.padding = new RectOffset(0, 0, 0, 40);
        v.childControlHeight = false;
        v.childControlWidth = false;
        v.childForceExpandHeight = false;
        v.childForceExpandWidth = false;
        _lista = ListaMissoes.NaLista(conteudo, _atual);

        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);
        MarcarAba();
        Tutoriais.Mostrar("menu_missoes"); // explica as missões na primeira vez
    }

    private void Trocar(CategoriaMissao cat)
    {
        _atual = cat;
        if (_lista != null) _lista.Mostrar(cat);
        MarcarAba();
    }

    private void MarcarAba()
    {
        foreach (var (t, cat) in _rotulos)
            if (t != null) t.fontStyle = cat == _atual ? FontStyles.Bold | FontStyles.Underline : FontStyles.Normal;
    }
}
