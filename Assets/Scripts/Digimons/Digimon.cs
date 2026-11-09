using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Um Digimon na luta. Status do Digimon Story: HP, SP (MaxMp), ATK (Offense), DEF (Defense),
/// INT (Brains: técnicas de longe e decisões na luta), SPI (Spirit: defesa contra técnicas de longe) e SPD (Speed).
/// Estilo Next Order (CrescimentoDigimon): status brutos acumulados x talento da espécie. O parceiro usa os dele
/// (salvos); um selvagem usa o começo do estágio + o "nível" do spawn. <see cref="Level"/> não aparece para o jogador:
/// é a força equivalente, usada no bônus de dano e para liberar os golpes da ficha.
/// </summary>
public class Digimon
{
    public DigimonBase Base { get; set; }
    public int Level { get; set; }

    public int HP { get; set; }

    public List<DigimonMove> Moves { get; set; }

    /// <summary>Status brutos (HP, SP, ATK, DEF, INT, SPD, SPI; veja StatusEspecie.Status).</summary>
    public float[] Bruto { get; private set; }

    /// <summary>O Digimon salvo do jogador (null = selvagem).</summary>
    public DigimonSalvo Salvo { get; private set; }

    /// <summary>Selvagem (ou teste): começo do estágio + crescimento até o "nível" do spawn.</summary>
    public Digimon(DigimonBase dBase, int dLevel)
    {
        Base = dBase;
        Bruto = new float[CrescimentoDigimon.N];
        for (var s = 0; s < Bruto.Length; s++) Bruto[s] = CrescimentoDigimon.NoNivel(dBase.Stage, s, Mathf.Max(1, dLevel));
        Iniciar();
    }

    /// <summary>Um Digimon da coleção (parceiro): os status acumulados dele, a amizade e a espécie atual.</summary>
    public Digimon(DigimonSalvo d)
    {
        Salvo = d;
        Base = d.Ficha;
        Bruto = CrescimentoDigimon.Status(d);
        Amizade = d.amizade;
        Iniciar();
    }

    private void Iniciar()
    {
        Level = CrescimentoDigimon.NivelEquivalente(Bruto);
        HP = MaxHp;

        Moves = new List<DigimonMove>();
        foreach (var move in Base.LearnableMoves)
        {
            if (move.movebase == null) continue;
            if (move.level <= Level)
                Moves.Add(new DigimonMove(move.movebase));

            if (Moves.Count >= 4)
                break;
        }
    }

    // ------------------------------------------------------------ Status

    /// <summary>Amizade do parceiro (0 a 100). Selvagens ficam em 0.</summary>
    public int Amizade;

    private int Valor(StatusEspecie.Status s) => CrescimentoDigimon.NaLuta(Base, Bruto[(int)s], (int)s);

    /// <summary>HP (treino Physical).</summary>
    public int MaxHp => Valor(StatusEspecie.Status.HP);
    /// <summary>SP: pontos para usar técnicas (treino Wisdom).</summary>
    public int MaxMp => Valor(StatusEspecie.Status.SP);
    /// <summary>ATK: força dos golpes de perto (treino Offense).</summary>
    public int Offense => Valor(StatusEspecie.Status.ATK);
    /// <summary>DEF: defesa contra golpes de perto (treino Defense).</summary>
    public int Defense => Valor(StatusEspecie.Status.DEF);
    /// <summary>SPD: agir mais vezes, andar mais rápido e desviar (treino Agility).</summary>
    public int Speed => Valor(StatusEspecie.Status.SPD);
    /// <summary>INT: força das técnicas de longe e qualidade das decisões na luta (treino Mental).</summary>
    public int Brains => Valor(StatusEspecie.Status.INT);
    /// <summary>SPI: defesa contra técnicas de longe (treino Resolve).</summary>
    public int Spirit => Valor(StatusEspecie.Status.SPI);

    /// <summary>
    /// Quão bem ele escolhe o que fazer (0 a 1), pela inteligência da espécie.
    /// Um Digimon "burro" erra a técnica, gasta MP à toa e quase não se defende.
    /// </summary>
    public float Esperteza
    {
        get
        {
            var e = 0.25f + Base.Inteligence / 130f;
            if (Personalidade == DigimonPersonalities.Brainy) e += 0.1f;
            return Mathf.Clamp(e, 0.3f, 0.95f);
        }
    }

    /// <summary>
    /// Jeito de lutar. Se a ficha não tiver um definido (Durable é o padrão), vem do status mais forte da espécie.
    /// </summary>
    public DigimonPersonalities Personalidade
    {
        get
        {
            if (Base.Personalities != DigimonPersonalities.Durable) return Base.Personalities;
            // Compara cada status com o valor típico (Offense costuma ser o maior de todos).
            var atk = Base.Attack / 46f;
            var def = Base.Defense / 36f;
            var inte = Base.Inteligence / 32f;
            var spd = Base.SpecialDefense / 42f;
            var hp = Base.MaxHp / 450f;
            var maior = Mathf.Max(atk, def, inte, spd, hp);
            var menor = Mathf.Min(atk, def, inte, spd, hp);
            if (maior - menor < 0.08f)
            {
                // Equilibrado: um jeito próprio da espécie, sempre o mesmo.
                var h = (uint)(Base.name ?? "").GetHashCode() % 3;
                return h == 0 ? DigimonPersonalities.Lively : h == 1 ? DigimonPersonalities.Builder : DigimonPersonalities.Searcher;
            }
            if (maior == atk) return DigimonPersonalities.Fighter;
            if (maior == inte) return DigimonPersonalities.Brainy;
            if (maior == spd) return DigimonPersonalities.Nimble;
            if (maior == def) return DigimonPersonalities.Defender;
            return DigimonPersonalities.Durable;
        }
    }

    // ------------------------------------------------------------ Nomes antigos (usados por outras telas)

    public int Attack => Offense;
    public int Inteligence => Brains;
    public int SpecialPoints => MaxMp;
    public int SpecialDefense => Mathf.FloorToInt((Defense + Brains) / 2f);
}
