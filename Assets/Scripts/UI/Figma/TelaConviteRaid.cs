using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Popup no mapa: um amigo convidou para uma raid. "Join" abre a raid (de qualquer lugar); "Later" descarta.</summary>
public class TelaConviteRaid : TelaFigma
{
    private const float X = 79f, Y = 560f, W = 872f, H = 877f;

    private InfoRaid _raid;
    private RetratoVivo _retrato;

    public static void Mostrar(InfoRaid raid, string de)
    {
        var t = Abrir<TelaConviteRaid>();
        t._raid = raid;
        t.Preencher(de);
    }

    protected override void Construir()
    {
        var veu = FigmaUI.Ret(Raiz, "Veu", 0, 0, 1, 1);
        FigmaUI.TelaCheia(veu);
        FigmaUI.Imagem(veu, null, new Color(0, 0, 0, 0.5f)).raycastTarget = true;
    }

    private void Preencher(string de)
    {
        var sprite = FigmaUI.S("painel_recompensa");
        FigmaUI.Imagem(FigmaUI.Ret(Raiz, "Borda", X - 4f, Y - 4f, W + 8f, H + 8f), sprite, Color.white);
        var painel = FigmaUI.Ret(Raiz, "Painel", X, Y, W, H);
        FigmaUI.Imagem(painel, sprite);

        var f = _raid.Ficha;
        FigmaUI.TextoLocal(painel, 40f, 95f, W - 80f, 60f, $"{de} invited you!", 46f, FigmaUI.Peso.Negrito);
        FigmaUI.TextoLocal(painel, 40f, 160f, W - 80f, 50f, $"{_raid.Estrelas}-Star Raid  ·  {f?.Name.Trim()}", 38f, FigmaUI.Peso.Normal)
            .color = new Color(1f, 0.6f, 0.62f);
        if (f != null)
        {
            _retrato = RetratoVivo.Criar(f, 512, true);
            var foto = FigmaUI.Local(painel, "Chefe", (W - 400f) / 2f, 220f, 400f, 400f).gameObject.AddComponent<RawImage>();
            foto.texture = _retrato.Textura;
            foto.raycastTarget = false;
        }
        var r = _raid.Resta;
        FigmaUI.TextoLocal(painel, 40f, 625f, W - 80f, 50f,
            (string.IsNullOrEmpty(_raid.Lugar) ? "" : _raid.Lugar + "  ·  ") + $"ends in {(int)r.TotalMinutes} min", 32f, FigmaUI.Peso.Normal);

        const float e = 0.8f, w = 395f * e;
        FigmaUI.BotaoBack(Raiz, X + 60f, Y + 710f, () => { Raids.ApagarConvite(_raid); TelaRaid.Abrir(_raid, null); }, "Join", e);
        FigmaUI.BotaoBack(Raiz, X + W - 60f - w, Y + 710f, () => { Raids.ApagarConvite(_raid); Fechar(); }, "Later", e);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (_retrato != null) Destroy(_retrato.gameObject);
    }
}
