using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tela de conquistas: um cartão por conquista com a medalha do nível atual, o que falta para o próximo nível
/// (barra de progresso) e as 4 medalhas (bronze, prata, ouro e platina).
/// </summary>
public class TelaConquistas : TelaFigma
{
    private const float CartaoW = 884f, CartaoH = 250f;

    protected override void Construir()
    {
        MontarMolduraComTitulo("Achievements");
        var p = PerfilJogador.Atual;
        var total = 0;
        foreach (var c in Conquistas.Todas) total += Conquistas.Nivel(p, c);
        FigmaUI.TextoEm(Raiz, 87f, 215f, 855f, 60f, $"Medals: {total} / {Conquistas.Todas.Length * 4}", 40f, FigmaUI.Peso.Negrito);

        var area = FigmaUI.Ret(Raiz, "Lista", 71f, 300f, CartaoW, 1700f);
        var lista = TelaStorage.Rolagem(area);
        var v = lista.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 18f;
        v.childControlHeight = v.childControlWidth = false;
        v.childForceExpandHeight = false;
        foreach (var c in Conquistas.Todas) Cartao(lista, p, c);

        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);
    }

    private static void Cartao(RectTransform lista, PerfilJogador p, DefinicaoConquista c)
    {
        var rt = (RectTransform)new GameObject(c.Id, typeof(RectTransform)).transform;
        rt.SetParent(lista, false);
        rt.sizeDelta = new Vector2(CartaoW, CartaoH);
        FigmaUI.PainelAzul(rt, false);

        var nivel = Conquistas.Nivel(p, c);
        var valor = c.Valor(p);

        // Medalha grande: octógono na cor do nível (cinza se ainda não tem nenhum).
        var cor = nivel > 0 ? Conquistas.CoresNivel[nivel - 1] : new Color(0.35f, 0.42f, 0.5f);
        var medalha = FigmaUI.Local(rt, "Medalha", 24f, 35f, 180f, 180f);
        FigmaUI.Imagem(medalha, FigmaUI.S("hud_icone_missao_fundo"), cor).preserveAspect = true;
        FigmaUI.TextoLocal(medalha, 0f, 0f, 180f, 180f, nivel > 0 ? Conquistas.NomesNivel[nivel - 1].Substring(0, 1) : "?", 80f, FigmaUI.Peso.Negrito);

        FigmaUI.TextoLocal(rt, 228f, 22f, 630f, 56f, c.Titulo, 42f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left);
        var proxima = nivel < c.Metas.Length ? c.Metas[nivel] : c.Metas[c.Metas.Length - 1];
        var desc = FigmaUI.TextoLocal(rt, 228f, 80f, 630f, 48f, string.Format(c.Descricao, proxima), 32f, FigmaUI.Peso.Normal, TextAlignmentOptions.Left);
        desc.color = new Color(1, 1, 1, 0.9f);

        // Barra até a próxima meta.
        var anterior = nivel > 0 ? c.Metas[nivel - 1] : 0;
        var prog = nivel >= c.Metas.Length ? 1f : Mathf.Clamp01((valor - anterior) / (float)Mathf.Max(1, proxima - anterior));
        FigmaUI.Imagem(FigmaUI.Local(rt, "BarraFundo", 228f, 142f, 480f, 26f), FigmaUI.Arredondado(), new Color(0f, 0.25f, 0.4f)).type = Image.Type.Sliced;
        if (prog > 0.01f)
            FigmaUI.Imagem(FigmaUI.Local(rt, "Barra", 228f, 142f, 480f * prog, 26f), FigmaUI.Arredondado(), cor.a > 0 && nivel > 0 ? cor : Color.white).type = Image.Type.Sliced;
        FigmaUI.TextoLocal(rt, 716f, 130f, 150f, 50f, nivel >= c.Metas.Length ? "MAX" : $"{Mathf.Min(valor, proxima)}/{proxima}", 30f,
            FigmaUI.Peso.Negrito, TextAlignmentOptions.Right);

        // As 4 medalhas pequenas (apagadas as que faltam).
        for (var i = 0; i < 4; i++)
        {
            var m = FigmaUI.Local(rt, "Nivel" + i, 228f + i * 70f, 186f, 50f, 50f);
            var c2 = Conquistas.CoresNivel[i];
            if (i >= nivel) c2 = new Color(c2.r, c2.g, c2.b, 0.25f);
            FigmaUI.Imagem(m, FigmaUI.S("hud_icone_missao_fundo"), c2).preserveAspect = true;
        }
    }
}
