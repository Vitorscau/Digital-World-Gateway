using UnityEngine;

/// <summary>Fórmulas de combate: dano, vantagem de tipo e de atributo, crítico, desvio.</summary>
public static class CalculoDano
{
    /// <summary>Poder de um ataque normal e de um especial (usado pela fórmula antiga).</summary>
    public const float PoderNormal = 30f;
    public const float PoderEspecial = 65f;

    /// <summary>Dano = Poder x FatorDano x (ataque/defesa)^0,75 x (1 + nível/NivelDobraDano).</summary>
    public const float FatorDano = 0.08f;
    public const float NivelDobraDano = 45f;

    /// <summary>
    /// Triângulo de tipos de Digimon: Vacina vence Vírus, Vírus vence Data, Data vence Vacina.
    /// Free é neutro.
    /// </summary>
    public static float VantagemTipo(DigimonType atacante, DigimonType defensor)
    {
        if (atacante == DigimonType.Free || defensor == DigimonType.Free || atacante == defensor) return 1f;
        var vence = (atacante == DigimonType.Vaccine && defensor == DigimonType.Virus) ||
                    (atacante == DigimonType.Virus && defensor == DigimonType.Data) ||
                    (atacante == DigimonType.Data && defensor == DigimonType.Vaccine);
        return vence ? 1.3f : 0.85f;
    }

    /// <summary>Atributos: Fogo > Planta > Água > Fogo; Luz e Trevas se anulam com mais força.</summary>
    public static float VantagemAtributo(DigimonAttribute atacante, DigimonAttribute defensor)
    {
        bool V(DigimonAttribute a, DigimonAttribute d) => atacante == a && defensor == d;
        if (V(DigimonAttribute.Fire, DigimonAttribute.Plant) || V(DigimonAttribute.Plant, DigimonAttribute.Water) ||
            V(DigimonAttribute.Water, DigimonAttribute.Fire) || V(DigimonAttribute.Electric, DigimonAttribute.Water) ||
            V(DigimonAttribute.Wind, DigimonAttribute.Plant) || V(DigimonAttribute.Earth, DigimonAttribute.Electric) ||
            V(DigimonAttribute.Light, DigimonAttribute.Dark) || V(DigimonAttribute.Dark, DigimonAttribute.Light))
            return 1.15f;
        if (V(DigimonAttribute.Plant, DigimonAttribute.Fire) || V(DigimonAttribute.Water, DigimonAttribute.Plant) ||
            V(DigimonAttribute.Fire, DigimonAttribute.Water) || V(DigimonAttribute.Water, DigimonAttribute.Electric) ||
            V(DigimonAttribute.Electric, DigimonAttribute.Earth))
            return 0.9f;
        return 1f;
    }

    /// <summary>
    /// Dano médio de uma técnica (sem sorte nem crítico). Usado pela IA para comparar opções.
    /// Física: ATK contra DEF. De longe: média de ATK e INT contra o SPI do alvo
    /// (no Digimon Story o Brains dos lutadores é baixo; só ele deixaria o Pepper Breath do Agumon fraco demais).
    /// A força geral (Digimon.Level, o "nível" escondido do crescimento) aumenta o dano, junto com o HP.
    /// </summary>
    public static float Estimar(Digimon atacante, Digimon defensor, Tecnica t, float bonusAtaque = 1f)
    {
        if (t == null || t.Tipo == TipoTecnica.Suporte) return 0f;
        float atk, def;
        if (t.Tipo == TipoTecnica.Magica)
        {
            atk = (atacante.Offense * bonusAtaque + atacante.Brains) * 0.5f;
            def = defensor.Spirit; // SPI (treino Resolve)
        }
        else
        {
            // Corpo a corpo: no Digimon Story o ATK costuma ser bem maior que a DEF; 0,85 deixa perto dos golpes de longe
            // (continua um pouco mais forte, já que precisa chegar perto).
            atk = atacante.Offense * bonusAtaque * 0.85f;
            def = defensor.Defense;
        }
        var razao = Mathf.Pow(Mathf.Max(1f, atk) / Mathf.Max(1f, def), 0.75f);
        var nivel = 1f + atacante.Level / NivelDobraDano;
        var bruto = t.Poder * FatorDano * razao * nivel;
        // Técnica do mesmo elemento do Digimon é mais forte.
        if (!t.Basica && t.Atributo == atacante.Base.Atribute && t.Atributo != DigimonAttribute.Null) bruto *= 1.2f;
        var atributo = t.Basica ? DigimonAttribute.Null : t.Atributo; // golpe básico é Null (como no Time Stranger)
        return bruto * VantagemTipo(atacante.Base.Type, defensor.Base.Type) * VantagemElemento(atributo, defensor.Base);
    }

    /// <summary>
    /// Elemento do golpe contra quem leva: pelas afinidades da espécie no Time Stranger (DadosTS: fraco, resiste,
    /// imune...); espécie sem esses dados usa a tabela antiga pelo elemento dela.
    /// </summary>
    public static float VantagemElemento(DigimonAttribute elemento, DigimonBase defensor)
    {
        if (defensor == null) return 1f;
        return DadosTS.Multiplicador(defensor, elemento) ?? VantagemAtributo(elemento, defensor.Atribute);
    }

    public static int Calcular(Digimon atacante, Digimon defensor, Tecnica t, bool critico, float bonusAtaque = 1f)
    {
        var dano = Estimar(atacante, defensor, t, bonusAtaque) * Random.Range(0.9f, 1.1f) * (critico ? 1.5f : 1f);
        var final = Mathf.Max(1, Mathf.RoundToInt(dano));
        CrescimentoDigimon.Registrar(atacante, defensor, t, final); // o que o parceiro usou e sofreu (crescimento na vitória)
        return final;
    }

    /// <summary>Fórmula antiga (ataque normal ou especial), mantida para quem ainda usa.</summary>
    public static int Calcular(Digimon atacante, Digimon defensor, bool especial)
    {
        var t = especial
            ? new Tecnica { Nome = "Special", Poder = (int)PoderEspecial, Tipo = TipoTecnica.Magica, Atributo = atacante.Base.Atribute }
            : Tecnica.Basico(atacante.Base.Atribute);
        return Calcular(atacante, defensor, t, false);
    }

    /// <summary>Chance de crítico: um pouco maior para quem é mais esperto e mais rápido.</summary>
    public static float ChanceCritico(Digimon a, Digimon d)
    {
        var c = 0.05f + 0.06f * Relativo(a.Speed, d.Speed) + 0.04f * a.Esperteza;
        if (a.Personalidade == DigimonPersonalities.Searcher) c += 0.07f;
        c += a.Amizade * 0.0008f; // parceiro amigo acerta mais em cheio
        return Mathf.Clamp(c, 0.03f, 0.25f);
    }

    /// <summary>Chance de desviar: depende de quanto o defensor é mais rápido que o atacante.</summary>
    public static float ChanceDesvio(Digimon atacante, Digimon defensor, Tecnica t)
    {
        var c = 0.05f + 0.3f * Mathf.Max(0f, Relativo(defensor.Speed, atacante.Speed) - 0.5f) * 2f;
        if (defensor.Personalidade == DigimonPersonalities.Nimble) c += 0.08f;
        if (t != null && t.ADistancia) c += 0.05f; // dá para ver o disparo vindo
        return Mathf.Clamp(c, 0.02f, 0.35f);
    }

    /// <summary>a / (a + b): 0,5 quando iguais.</summary>
    public static float Relativo(float a, float b) => a / Mathf.Max(1f, a + b);
}
