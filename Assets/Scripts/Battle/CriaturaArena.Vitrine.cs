using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Apoio à Vitrine de técnicas (Tools > Digimon Nexus > Vitrine de técnicas): ver cada Digimon usando as técnicas
/// numa arena de teste, sem a luta andar sozinha e sem ninguém morrer.
/// </summary>
public partial class CriaturaArena
{
    /// <summary>Não morre: a vida volta ao máximo quando chegaria a zero (só na vitrine).</summary>
    [HideInInspector] public bool Imortal;

    /// <summary>Técnicas que o Digimon usa na luta (golpe básico + as da espécie/ficha).</summary>
    public IReadOnlyList<Tecnica> Repertorio => _repertorio ?? (IReadOnlyList<Tecnica>)new List<Tecnica>();

    /// <summary>Volta a vida e o MP ao máximo (entre um teste e outro).</summary>
    public void RestaurarVitrine()
    {
        vidaAtual = vidaMaxima;
        _mp = _mpMax;
        if (hpBar != null) hpBar.SetHP(vidaAtual);
    }
}
