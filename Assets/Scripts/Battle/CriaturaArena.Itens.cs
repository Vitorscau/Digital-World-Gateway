using UnityEngine;

/// <summary>
/// Itens de batalha ativados na Bag antes da luta (Bandage, disquetes de recuperação/MP, discos de ataque, defesa e
/// velocidade). Valem só para a próxima batalha: Itens.AplicarNaBatalha chama isto no começo da luta.
/// </summary>
public partial class CriaturaArena
{
    private float _ataqueItem = 1f, _defesaItem = 1f, _velocidadeItem = 1f;

    /// <summary>Começa a luta com só esta fração do HP (o que sobrou da última luta; cura fora de combate com itens).</summary>
    public void AjustarVidaInicial(float fracao)
    {
        vidaAtual = Mathf.Clamp(Mathf.RoundToInt(vidaMaxima * Mathf.Clamp01(fracao)), 1, vidaMaxima);
        if (hpBar != null) hpBar.SetHP(vidaAtual);
        if (doJogador) FeelBatalha.VidaParceiro(vidaAtual / (float)Mathf.Max(1, vidaMaxima));
    }

    /// <summary>Multiplicadores da luta: vida e MP máximos (e atuais), dano causado, dano recebido (divide) e velocidade.</summary>
    public void AplicarItensDeBatalha(float vida, float mp, float ataque, float defesa, float velocidade)
    {
        if (!Mathf.Approximately(vida, 1f)) AumentarVida(Mathf.Max(0.1f, vida)); // < 1 = ferido
        if (mp > 1.001f)
        {
            _mpMax = Mathf.Max(1, Mathf.RoundToInt(_mpMax * mp));
            _mp = _mpMax;
        }
        _ataqueItem = Mathf.Max(0.1f, ataque);
        _defesaItem = Mathf.Max(0.1f, defesa);
        _velocidadeItem = Mathf.Max(0.1f, velocidade);
        if (ataque > 1.001f || defesa > 1.001f || velocidade > 1.001f || vida > 1.001f || mp > 1.001f)
            TextoDeBatalha.Mostrar(Topo(), "Items!", TextoDeBatalha.CorDefesa, 40f);
    }
}
