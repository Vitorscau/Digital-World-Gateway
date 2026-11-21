using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Feed" da Care: lista as comidas da Bag (ícone, quantidade, o que cada uma dá em números e a descrição).
/// Tocar numa comida fecha a tela e devolve a escolha (a Care faz ele comer).
/// </summary>
public class TelaComida : TelaFigma
{
    private Action<DefinicaoItem> _aoEscolher;
    private RectTransform _lista;

    /// <summary>Abre a escolha de comida. <paramref name="aoEscolher"/> recebe a comida tocada.</summary>
    public static void Escolher(Action<DefinicaoItem> aoEscolher) => Abrir<TelaComida>()._aoEscolher = aoEscolher;

    protected override void Construir()
    {
        MontarMolduraComTitulo("Feed");
        var p = PerfilJogador.Atual;
        var d = p.Parceiro;
        var nome = d?.Ficha != null ? d.Ficha.Name.Trim() : "your partner";
        var fome = d != null ? Mathf.RoundToInt(d.fome) : 0;
        FigmaUI.TextoEm(Raiz, 71f, 200f, 884f, 50f, $"What will {nome} eat?  ·  Hunger {fome}/100", 34f, FigmaUI.Peso.Normal);

        var area = FigmaUI.Ret(Raiz, "Lista", 71f, 270f, 884f, 1740f);
        _lista = TelaStorage.Rolagem(area);
        var v = _lista.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 24f;
        v.childControlHeight = false;
        v.childControlWidth = false;
        v.childForceExpandHeight = false;
        v.childForceExpandWidth = false;
        Montar();

        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);
    }

    protected override void AoMudarPerfil() => Montar();

    private void Montar()
    {
        if (_lista == null) return;
        foreach (Transform c in _lista) Destroy(c.gameObject);
        var todos = Itens.Todos.ToList();
        var comidas = PerfilJogador.Atual.itens.Where(i => i.quantidade > 0)
            .Select(i => (qtd: i.quantidade, def: Itens.Buscar(i.id)))
            .Where(x => x.def != null && x.def.Categoria == CategoriaItem.Comida)
            .OrderBy(x => todos.IndexOf(x.def)).ToList();
        foreach (var (qtd, def) in comidas) Linha(def, qtd);
        if (comidas.Count == 0)
        {
            var vazio = FigmaUI.Local(_lista, "Vazio", 0f, 0f, 884f, 160f);
            var t = FigmaUI.Texto(vazio, "No food in your Bag. Win battles or decode Encrypted Data to get more.", 36f, FigmaUI.Peso.Normal, TextAlignmentOptions.Left);
            t.textWrappingMode = TextWrappingModes.Normal;
            FigmaUI.Esticar(t.rectTransform);
        }
    }

    private void Linha(DefinicaoItem def, int quantidade)
    {
        var rt = (RectTransform)new GameObject(def.Id, typeof(RectTransform)).transform;
        rt.SetParent(_lista, false);
        rt.sizeDelta = new Vector2(884f, 200f);
        FigmaUI.Imagem(rt, FigmaUI.Arredondado(), new Color(1f, 1f, 1f, 0.08f)).type = Image.Type.Sliced;

        TelaBag.IconeRecortado(FigmaUI.Local(rt, "Icone", 10f, 10f, 180f, 180f), def.Id);
        if (TemaUI.Win95) FigmaUI.Imagem(FigmaUI.Local(rt, "Moldura", 5f, 5f, 190f, 190f), Win95UI.MolduraAfundada);

        var nome = FigmaUI.TextoLocal(rt, 215f, 12f, 650f, 50f, $"{def.Nome}  <size=80%>x{quantidade}</size>", 40f, FigmaUI.Peso.Negrito, TextAlignmentOptions.TopLeft);
        nome.raycastTarget = false;
        var efeitos = FigmaUI.TextoLocal(rt, 215f, 66f, 650f, 50f, Itens.EfeitosDaComida(def), 32f, FigmaUI.Peso.Negrito, TextAlignmentOptions.TopLeft);
        efeitos.color = def.Humor < 0 ? new Color(0.85f, 0.25f, 0.2f) : new Color(0.15f, 0.6f, 0.25f);
        efeitos.textWrappingMode = TextWrappingModes.Normal;
        efeitos.raycastTarget = false;
        var desc = FigmaUI.TextoLocal(rt, 215f, 120f, 650f, 70f, def.Descricao, 30f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft);
        desc.textWrappingMode = TextWrappingModes.Normal;
        desc.raycastTarget = false;

        var alvo = def;
        FigmaUI.BotaoEm(rt, () =>
        {
            var acao = _aoEscolher;
            Fechar();
            acao?.Invoke(alvo);
        });
    }
}
