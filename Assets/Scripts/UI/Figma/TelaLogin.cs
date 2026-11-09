using TMPro;
using UnityEngine;

/// <summary>
/// Tela de login (ao abrir o jogo pela primeira vez): entrar com a conta Google (save na nuvem) ou jogar
/// sem conta (save só no aparelho; dá para entrar depois em Settings).
/// </summary>
public class TelaLogin : TelaFigma
{
    private TMP_Text _rotuloGoogle, _aviso;

    protected override void Construir()
    {
        MontarMolduraComTitulo("Account");
        FigmaUI.TextoEm(Raiz, 87f, 330f, 855f, 220f,
            "Sign in with your Google account to save your progress in the cloud and continue on any phone.",
            40f, FigmaUI.Peso.Normal);
        _rotuloGoogle = FigmaUI.BotaoLargo(Raiz, 87f, 700f, "Sign in with Google", Entrar).GetComponentInChildren<TMP_Text>();
        FigmaUI.BotaoLargo(Raiz, 87f, 880f, "Play without account", JogarSemConta);
        _aviso = FigmaUI.TextoEm(Raiz, 87f, 1060f, 855f, 200f, "", 32f, FigmaUI.Peso.Normal);
        _aviso.color = new Color(1f, 0.85f, 0.4f);
        FigmaUI.TextoEm(Raiz, 87f, 1300f, 855f, 120f, "You can sign in later in Settings.", 32f, FigmaUI.Peso.Normal)
            .color = new Color(1, 1, 1, 0.75f);
        ContaJogador.Mudou += Atualizar;
        Atualizar();
    }

    private void OnDestroy() => ContaJogador.Mudou -= Atualizar;

    private void Atualizar()
    {
        if (_rotuloGoogle == null) return;
        _rotuloGoogle.text = ContaJogador.Estado == ContaJogador.Situacao.Entrando ? "Signing in..." : "Sign in with Google";
        _aviso.text = ContaJogador.UltimoErro;
    }

    private void Entrar() => ContaJogador.Instancia.EntrarComGoogle(entrou => { if (entrou && this != null) Fechar(); });

    private void JogarSemConta()
    {
        ContaJogador.JogarSemConta = true;
        Fechar();
    }
}
