using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Digivolução de DNA (aberta pelo item DNA Charger): mostra as fusões possíveis com o Storage
/// ("ExVeemon + Stingmon → Paildramon"), com o mais forte de cada par. Tocar em "Fuse" duas vezes confirma: os dois
/// se fundem (Dna.Fundir), o item é gasto e a animação de digivolução mostra o resultado.
/// </summary>
public class TelaDNA : TelaFigma
{
    private const float CartaoX = 87f, CartaoW = 855f, CartaoH = 300f, Topo = 215f, Vao = 30f;
    private const int Maximo = 5;

    private readonly List<Dna.Fusao> _fusoes = new List<Dna.Fusao>();
    private int _confirmar = -1;

    protected override void Construir()
    {
        MontarMolduraComTitulo("DNA Digivolution");
        Montar();
    }

    private void Montar()
    {
        // Limpa o que já foi montado (menos a moldura e o título), para remontar depois de um toque.
        foreach (Transform f in Raiz)
            if (f.name.StartsWith("DNA_")) Destroy(f.gameObject);
        _fusoes.Clear();
        _fusoes.AddRange(Dna.Possiveis(PerfilJogador.Atual));
        var cargas = PerfilJogador.Atual.Quantidade(Dna.Item);
        FigmaUI.TextoEm(Raiz, CartaoX, 135f, CartaoW, 50f, $"DNA Charger: {cargas}  ·  the stronger one decides the result", 30f, FigmaUI.Peso.Normal)
            .transform.name = "DNA_Info";

        if (_fusoes.Count == 0)
        {
            FigmaUI.TextoEm(Raiz, CartaoX, 700f, CartaoW, 200f, "No DNA pair in your Storage.\nExample: ExVeemon + Stingmon.", 38f, FigmaUI.Peso.Normal)
                .transform.name = "DNA_Vazio";
        }
        for (var i = 0; i < _fusoes.Count && i < Maximo; i++) Cartao(i, _fusoes[i]);

        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar).transform.name = "DNA_Voltar";
    }

    private void Cartao(int i, Dna.Fusao f)
    {
        var y = Topo + i * (CartaoH + Vao);
        var caixa = FigmaUI.CaixaVidro(Raiz, CartaoX, y, CartaoW, CartaoH);
        caixa.name = "DNA_Cartao" + i;

        // Os dois (o mais forte primeiro) → o resultado.
        Retrato(caixa, f.Forte.Ficha, 20f, 20f, true);
        FigmaUI.TextoLocal(caixa, 200f, 70f, 60f, 80f, "+", 60f, FigmaUI.Peso.Negrito);
        Retrato(caixa, f.Fraco.Ficha, 260f, 20f, false);
        FigmaUI.TextoLocal(caixa, 440f, 70f, 70f, 80f, "→", 60f, FigmaUI.Peso.Negrito);
        Retrato(caixa, f.Resultado, 520f, 20f, true);

        var forte = f.Forte.Ficha.Name.Trim();
        var fraco = f.Fraco.Ficha.Name.Trim();
        var t = FigmaUI.TextoLocal(caixa, 20f, 200f, 520f, 90f,
            $"{forte} + {fraco}\n<color=#FFE14D>= {f.Resultado.Name.Trim()}</color>  <size=75%>({forte} is stronger: {Dna.Forca(f.Forte)} vs {Dna.Forca(f.Fraco)})</size>",
            28f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft);
        t.textWrappingMode = TextWrappingModes.Normal;

        var indice = i;
        var rotulo = _confirmar == i ? "Sure?" : "Fuse";
        var b = FigmaUI.BotaoBack(caixa, 0f, 0f, () => Tocar(indice), rotulo, 0.55f);
        var rt = (RectTransform)b.transform;
        rt.SetParent(caixa, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(CartaoW - 395f * 0.55f - 20f, -(CartaoH - 115f * 0.55f - 30f));
    }

    private static void Retrato(RectTransform pai, DigimonBase ficha, float x, float y, bool destaque)
    {
        var fundo = FigmaUI.Local(pai, "Retrato", x, y, 170f, 170f);
        FigmaUI.Imagem(fundo, FigmaUI.Arredondado(), TelaStorage.CorClaraDoElemento(ficha)).type = Image.Type.Sliced;
        if (ficha == null) return;
        var img = FigmaUI.Local(pai, "Foto", x, y, 170f, 170f).gameObject.AddComponent<RawImage>();
        img.texture = RetratoDigimon.Obter(ficha, 256);
        img.raycastTarget = false;
        if (!destaque) img.color = new Color(1f, 1f, 1f, 0.8f);
    }

    private void Tocar(int i)
    {
        if (i < 0 || i >= _fusoes.Count) return;
        if (_confirmar != i) { _confirmar = i; Montar(); return; }
        _confirmar = -1;
        var f = _fusoes[i];
        var nome = f.Resultado.Name.Trim();
        if (!Dna.Fundir(PerfilJogador.Atual, f)) { AvisoNaTela.Mostrar("Couldn't fuse them. Try again."); Montar(); return; }
        AvisoNaTela.Mostrar($"DNA Digivolution! {f.Forte.Ficha?.Name.Trim()} became {nome}!");
        // (Dna.Fundir abriu a animação de digivolução no lugar desta tela.)
    }
}
