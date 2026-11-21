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

    /// <summary>Até este nível do Tamer os selvagens ficam abaixo do parceiro (começo do jogo).</summary>
    public const int NivelFimDoComeco = 10;

    /// <summary>Fração máxima dos status do parceiro para os Kuramons da infestação do prólogo.</summary>
    public const float TetoInfestacao = 0.55f;

    /// <summary>
    /// Fração máxima dos status do parceiro que um selvagem pode ter: 75% até o nível 3 do Tamer, subindo até 100% no
    /// nível <see cref="NivelFimDoComeco"/>; depois, sem limite (float.MaxValue).
    /// </summary>
    public static float TetoSelvagem(int nivelTamer)
    {
        if (nivelTamer >= NivelFimDoComeco) return float.MaxValue;
        return Mathf.Lerp(0.75f, 1f, Mathf.InverseLerp(3f, NivelFimDoComeco, nivelTamer));
    }

    /// <summary>
    /// Selvagem do mapa: como <see cref="Digimon(DigimonBase, int)"/>, mas no começo do jogo cada status (já com o
    /// talento da espécie) fica abaixo do mesmo status do parceiro, para as primeiras lutas serem ganháveis.
    /// </summary>
    public static Digimon Selvagem(DigimonBase ficha, int nivel)
    {
        var d = new Digimon(ficha, nivel);
        var perfil = PerfilJogador.Atual;
        var parceiro = perfil != null ? perfil.Parceiro : null;
        if (parceiro == null || parceiro.Ficha == null) return d;
        var teto = TetoSelvagem(perfil.nivel);
        // Kuramon da infestação (primeira missão do prólogo): bem mais fraco que o parceiro, em qualquer nível.
        if (Missoes.EhDaInfestacao(ficha.name)) teto = Mathf.Min(teto, TetoInfestacao);
        if (teto >= float.MaxValue) return d;
        var p = new Digimon(parceiro);
        var mudou = false;
        for (var s = 0; s < d.Bruto.Length; s++)
        {
            var meu = CrescimentoDigimon.NaLuta(ficha, d.Bruto[s], s);
            var limite = CrescimentoDigimon.NaLuta(p.Base, p.Bruto[s], s) * teto;
            if (meu <= limite || meu <= 0) continue;
            d.Bruto[s] *= limite / meu;
            mudou = true;
        }
        if (mudou) d.Iniciar();
        return d;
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
    /// Quanto um status já foi treinado (0 a 1): o caminho andado no estágio atual e um pouco por cada estágio
    /// acima de Rookie (digivolver não deixa ele "esquecer" o que aprendeu).
    /// </summary>
    public float Experiencia(StatusEspecie.Status s)
    {
        var i = (int)s;
        if (Base == null || Bruto == null || i >= Bruto.Length) return 0f;
        var ini = CrescimentoDigimon.Inicio(Base.Stage, i);
        var teto = CrescimentoDigimon.Teto(Base.Stage, i);
        var caminho = teto > ini ? Mathf.Clamp01((Bruto[i] - ini) / (teto - ini)) : 1f;
        var estagios = Mathf.Max(0, CrescimentoDigimon.Estagio(Base.Stage) - 2);
        return Mathf.Clamp01(0.6f * caminho + 0.13f * estagios);
    }

    /// <summary>
    /// Esperteza com técnicas de longe: a da espécie + o treino de INT (Brains). Mira onde o inimigo vai estar,
    /// escolhe a técnica de longe certa e evita as que ele desviaria.
    /// </summary>
    public float EspertezaLonge => Mathf.Clamp(Esperteza + 0.4f * Experiencia(StatusEspecie.Status.INT), 0.3f, 0.98f);

    /// <summary>
    /// Esperteza no corpo a corpo: a da espécie + o treino de ATK (Offense). Aproveita o inimigo atordoado, circula
    /// e escolhe bem o golpe de perto, e espera a guarda cair.
    /// </summary>
    public float EspertezaPerto => Mathf.Clamp(Esperteza + 0.4f * Experiencia(StatusEspecie.Status.ATK), 0.3f, 0.98f);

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
