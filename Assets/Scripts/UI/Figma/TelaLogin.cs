using TMPro;
using UnityEngine;

/// <summary>
/// Tela de login (ao abrir o jogo sem conta conectada): só entrar com a conta Google (save na nuvem).
/// </summary>
public class TelaLogin : TelaFigma
{
    private TMP_Text _rotuloGoogle, _aviso;

    protected override void Construir()
    {
        MontarMolduraComTitulo("Account");
        FigmaUI.TextoEm(Raiz, 87f, 330f, 855f, 220f,
            "Sign in with your Google account to play. Your progress is saved in the cloud and continues on any phone.",
            40f, FigmaUI.Peso.Normal);
        _rotuloGoogle = FigmaUI.BotaoLargo(Raiz, 87f, 700f, "Sign in with Google", Entrar).GetComponentInChildren<TMP_Text>();
        _aviso = FigmaUI.TextoEm(Raiz, 87f, 880f, 855f, 200f, "", 32f, FigmaUI.Peso.Normal);
        _aviso.color = new Color(1f, 0.85f, 0.4f);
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
}
