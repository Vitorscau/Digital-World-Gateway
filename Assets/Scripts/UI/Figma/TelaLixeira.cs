using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lixeira (Recycle Bin) da área de trabalho: os Digimon que o Tamer soltou (PerfilJogador.lixeira), do mais recente
/// para o mais antigo, 6 por página. "Restore" (dois toques) devolve o Digimon ao Storage pelos mesmos BIT que ele
/// rendeu; "Empty Recycle Bin" (dois toques) apaga todos de vez.
/// </summary>
public class TelaLixeira : TelaFigma
{
    private const float CartaoX = 87f, CartaoW = 855f, CartaoH = 230f, Topo = 215f, Vao = 24f;
    private const int PorPagina = 6;

    private int _pagina;
    private int _confirmar = -1;     // índice (na lixeira) esperando o segundo toque de Restore
    private bool _confirmarEsvaziar;

    protected override void Construir()
    {
        MontarMolduraComTitulo("Recycle Bin");
        Montar();
    }

    private void Montar()
    {
        foreach (Transform f in Raiz)
            if (f.name.StartsWith("Lix_")) Destroy(f.gameObject);
        var p = PerfilJogador.Atual;
        var lista = p.lixeira;
        var paginas = Mathf.Max(1, Mathf.CeilToInt(lista.Count / (float)PorPagina));
        _pagina = Mathf.Clamp(_pagina, 0, paginas - 1);

        FigmaUI.TextoEm(Raiz, CartaoX, 135f, CartaoW, 50f,
            lista.Count == 0 ? "Released Digimon go here." : $"{lista.Count} released Digimon  ·  restore for {PerfilJogador.BitsAoSoltar} BIT",
            30f, FigmaUI.Peso.Normal).transform.name = "Lix_Info";

        if (lista.Count == 0)
            FigmaUI.TextoEm(Raiz, CartaoX, 800f, CartaoW, 200f, "The Recycle Bin is empty.", 40f, FigmaUI.Peso.Normal).transform.name = "Lix_Vazio";

        for (var i = 0; i < PorPagina; i++)
        {
            var indice = _pagina * PorPagina + i;
            if (indice >= lista.Count) break;
            Cartao(i, indice, lista[indice]);
        }

        // Páginas e "Empty Recycle Bin".
        var yBaixo = Topo + PorPagina * (CartaoH + Vao) + 10f;
        if (paginas > 1)
        {
            Botao(CartaoX, yBaixo, "< Prev", () => { _pagina--; _confirmar = -1; Montar(); }, _pagina > 0);
            FigmaUI.TextoEm(Raiz, CartaoX + 300f, yBaixo + 10f, CartaoW - 600f, 50f, $"{_pagina + 1}/{paginas}", 32f, FigmaUI.Peso.Negrito).transform.name = "Lix_Pagina";
            Botao(CartaoX + CartaoW - 395f * 0.6f, yBaixo, "Next >", () => { _pagina++; _confirmar = -1; Montar(); }, _pagina < paginas - 1);
        }
        if (lista.Count > 0)
            FigmaUI.BotaoLargo(Raiz, CartaoX, 1895f, _confirmarEsvaziar ? "Sure? Delete them all forever" : "Empty Recycle Bin", Esvaziar)
                .transform.name = "Lix_Esvaziar";

        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar).transform.name = "Lix_Voltar";
    }

    private void Botao(float x, float y, string rotulo, System.Action acao, bool ativo, float escala = 0.6f)
    {
        var b = FigmaUI.BotaoBack(Raiz, x, y, () => { if (ativo) acao(); }, rotulo, escala);
        b.transform.name = "Lix_Botao";
        b.interactable = ativo;
    }

    private void Cartao(int i, int indice, DigimonSalvo d)
    {
        var y = Topo + i * (CartaoH + Vao);
        var caixa = FigmaUI.CaixaVidro(Raiz, CartaoX, y, CartaoW, CartaoH);
        caixa.name = "Lix_Cartao" + i;

        var ficha = d.Ficha;
        var fundo = FigmaUI.Local(caixa, "Retrato", 20f, 20f, 190f, 190f);
        FigmaUI.Imagem(fundo, FigmaUI.Arredondado(), TelaStorage.CorClaraDoElemento(ficha)).type = Image.Type.Sliced;
        if (ficha != null)
        {
            var img = FigmaUI.Local(caixa, "Foto", 20f, 20f, 190f, 190f).gameObject.AddComponent<RawImage>();
            img.texture = RetratoDigimon.Obter(ficha, 256);
            img.raycastTarget = false;
        }

        var nome = ficha != null ? ficha.Name.Trim() : d.especie;
        var estagio = ficha != null ? CrescimentoDigimon.NomeEstagio(ficha.Stage) : "";
        var t = FigmaUI.TextoLocal(caixa, 235f, 25f, 400f, 170f, $"{nome}\n<size=75%>Lv {d.nivel}  ·  {estagio}</size>",
            36f, FigmaUI.Peso.Negrito, TextAlignmentOptions.TopLeft);
        t.textWrappingMode = TextWrappingModes.Normal;

        var rotulo = _confirmar == indice ? "Sure?" : "Restore";
        var b = FigmaUI.BotaoBack(caixa, 0f, 0f, () => Restaurar(indice), rotulo, 0.55f);
        var rt = (RectTransform)b.transform;
        rt.SetParent(caixa, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(CartaoW - 395f * 0.55f - 20f, -(CartaoH - 115f * 0.55f) / 2f);
    }

    private void Restaurar(int indice)
    {
        var p = PerfilJogador.Atual;
        if (indice < 0 || indice >= p.lixeira.Count) return;
        _confirmarEsvaziar = false;
        if (_confirmar != indice) { _confirmar = indice; Montar(); return; }
        _confirmar = -1;
        var d = p.lixeira[indice];
        var nome = d.Ficha != null ? d.Ficha.Name.Trim() : d.especie;
        var erro = p.Restaurar(d);
        if (erro == null) Sons.Win95("item-deleted");
        AvisoNaTela.Mostrar(erro ?? $"{nome} is back in your Storage! -{PerfilJogador.BitsAoSoltar} BIT");
        Montar();
    }

    private void Esvaziar()
    {
        _confirmar = -1;
        if (!_confirmarEsvaziar) { _confirmarEsvaziar = true; Montar(); return; }
        _confirmarEsvaziar = false;
        PerfilJogador.Atual.EsvaziarLixeira();
        Sons.Win95("trash-empty");
        AvisoNaTela.Mostrar("Recycle Bin emptied.");
        _pagina = 0;
        Montar();
    }
}
