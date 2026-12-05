using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using S = StatusEspecie.Status;

/// <summary>
/// Crescimento no estilo Digimon World Next Order: o Digimon não tem nível. Os status (HP, SP, ATK, DEF, INT, SPD, SPI)
/// são acumulados com treino, batalhas, comida e digivolução, até o teto do estágio atual.
///
/// - Status "bruto" (salvo no DigimonSalvo.status): igual para qualquer espécie; na luta vale bruto x talento.
/// - Talento da espécie: o perfil dela no Digimon Story (ex.: Garurumon rápido), comparado com a média do estágio.
///   Multiplica o ganho do treino e o status na luta.
/// - Começo e teto de cada estágio: média das espécies do estágio no Cyber Sleuth (níveis 1 e <see cref="NivelTeto"/>).
/// - Rendimento: Ultimate cresce 70% e Mega 50% (os outros estágios 100%).
/// - Digivolver dá +10% em todos os status.
/// - Os selvagens usam a mesma regra: começo do estágio + um tanto de crescimento ("nível" do spawn), vezes o talento.
/// </summary>
public static class CrescimentoDigimon
{
    public const int N = 7; // StatusEspecie.Status: HP, SP, ATK, DEF, INT, SPD, SPI

    /// <summary>Um treino perfeito (10 pontos) anda 8% do caminho entre o começo e o teto do estágio.</summary>
    private const float FracaoPorPonto = 0.008f;
    /// <summary>Digivolver: +10% em tudo.</summary>
    public const float BonusDigivolucao = 0.10f;
    /// <summary>Uma vitória vale ~8 pontos de treino espalhados pelo que foi usado na luta (vezes a força do inimigo).</summary>
    private const float PontosPorVitoria = 8f;
    /// <summary>Quanto do crescimento de uma vitória os Digimon do Storage também ganham (40%).</summary>
    private const float FracaoStorage = 0.4f;

    // Escala da batalha (HP x0,1 e SP x0,5 dos números do Digimon Story, como antes).
    private static float Escala(int s) => s == (int)S.HP ? 0.1f : s == (int)S.SP ? 0.5f : 1f;

    // ------------------------------------------------------------ Estágios

    private enum Grupo { Fresh, InTraining, Rookie, Champion, Ultimate, Mega }
    private const int Grupos = 6;

    private static Grupo GrupoDe(DigimonStage e)
    {
        switch (e)
        {
            case DigimonStage.Fresh: return Grupo.Fresh;
            case DigimonStage.InTraining: return Grupo.InTraining;
            case DigimonStage.Rookie: return Grupo.Rookie;
            case DigimonStage.Champion:
            case DigimonStage.Armor: return Grupo.Champion;
            case DigimonStage.Ultimate: return Grupo.Ultimate;
            default: return Grupo.Mega;
        }
    }

    /// <summary>Nível do Cyber Sleuth que vira o teto de cada estágio (o começo é o nível 1).</summary>
    private static int NivelTeto(Grupo g)
    {
        switch (g)
        {
            case Grupo.Fresh: return 10;
            case Grupo.InTraining: return 15;
            case Grupo.Rookie: return 40;
            case Grupo.Champion: return 50;
            case Grupo.Ultimate: return 60;
            default: return 99;
        }
    }

    /// <summary>Quanto o treino e as batalhas rendem em cada estágio.</summary>
    public static float Rendimento(DigimonStage e)
    {
        var g = GrupoDe(e);
        return g == Grupo.Ultimate ? 0.7f : g == Grupo.Mega ? 0.5f : 1f;
    }

    public static string NomeEstagio(DigimonStage e) => e == DigimonStage.InTraining ? "In-Training" : e.ToString();

    /// <summary>Nome curto do estágio (etiqueta da HUD de batalha).</summary>
    public static string EstagioCurto(DigimonStage e)
    {
        switch (e)
        {
            case DigimonStage.Fresh: return "Baby";
            case DigimonStage.InTraining: return "In-Tr.";
            case DigimonStage.Champion: return "Champ.";
            case DigimonStage.Ultimate: return "Ult.";
            default: return e.ToString();
        }
    }

    // ------------------------------------------------------------ Médias por estágio e talento

    private static float[][][] _media;           // [grupo][ponto 1/50/99][status], já na escala da batalha
    private static Dictionary<string, float[]> _talento;
    private static readonly int[] Pontos = { 1, 50, 99 };

    private static void Carregar()
    {
        if (_media != null) return;
        _media = new float[Grupos][][];
        _talento = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase);
        var fichas = CatalogoDigimon.Todos.Distinct().Where(f => f != null && StatusEspecie.Tem(f)).ToList();
        for (var g = 0; g < Grupos; g++)
        {
            _media[g] = new float[3][];
            // A média do Champion não conta as armaduras (elas são mais fortes que um Champion comum, veja BonusArmadura).
            var doGrupo = fichas.Where(f => (int)GrupoDe(f.Stage) == g && f.Stage != DigimonStage.Armor).ToList();
            for (var p = 0; p < 3; p++)
            {
                _media[g][p] = new float[N];
                for (var s = 0; s < N; s++)
                    _media[g][p][s] = doGrupo.Count > 0
                        ? doGrupo.Average(f => StatusEspecie.Valor(f, (S)s, Pontos[p])) * Escala(s)
                        : Padrao(g, p, s);
            }
        }
    }

    // (só se a tabela não carregar: números parecidos com a média do Rookie)
    private static float Padrao(int g, int p, int s)
    {
        float[] rookie1 = { 39f, 17f, 43f, 37f, 33f, 40f, 35f };
        return rookie1[s] * (1f + g * 0.35f) * (1f + p * 1.2f);
    }

    private static float Media(Grupo g, int s, float nivel)
    {
        Carregar();
        nivel = Mathf.Clamp(nivel, 1f, 99f);
        var m = _media[(int)g];
        return nivel <= 50f
            ? Mathf.Lerp(m[0][s], m[1][s], (nivel - 1f) / 49f)
            : Mathf.Lerp(m[1][s], m[2][s], (nivel - 50f) / 49f);
    }

    /// <summary>Status bruto de quem acabou de chegar ao estágio.</summary>
    public static float Inicio(DigimonStage e, int s) => Media(GrupoDe(e), s, 1);

    /// <summary>Estágio como número: Fresh 0, In-Training 1, Rookie 2, Champion/Armor 3, Ultimate 4, Mega 5.</summary>
    public static int Estagio(DigimonStage e) => (int)GrupoDe(e);

    /// <summary>Teto do status bruto no estágio (para passar dele, só digivolvendo).</summary>
    public static float Teto(DigimonStage e, int s) => Media(GrupoDe(e), s, NivelTeto(GrupoDe(e)));

    /// <summary>Status bruto de um selvagem com esse "nível" de spawn (1 = começo do estágio, até o teto).</summary>
    public static float NoNivel(DigimonStage e, int s, int nivel) => Media(GrupoDe(e), s, Mathf.Min(nivel, NivelTeto(GrupoDe(e))));

    /// <summary>
    /// Talento da espécie em um status: o valor dela no nível 99 do Digimon Story dividido pela média do estágio
    /// (0,7 a 1,4). Garurumon tem SPD alto, Greymon tem ATK alto...
    /// </summary>
    public static float Talento(DigimonBase f, int s)
    {
        if (f == null || !StatusEspecie.Tem(f)) return 1f;
        Carregar();
        if (!_talento.TryGetValue(f.name, out var t))
        {
            t = new float[N];
            var g = GrupoDe(f.Stage);
            for (var i = 0; i < N; i++)
            {
                var media = Media(g, i, 99) / Escala(i);
                t[i] = media > 0f ? Mathf.Clamp(StatusEspecie.Valor(f, (S)i, 99) / media, 0.7f, 1.4f) : 1f;
                if (f.Stage == DigimonStage.Armor) t[i] *= BonusArmadura;
            }
            _talento[f.name] = t;
        }
        return t[s];
    }

    /// <summary>Digimon de armadura ficam no grupo do Champion, mas com este multiplicador em todos os status.</summary>
    public const float BonusArmadura = 1.25f;

    // ------------------------------------------------------------ Status do parceiro (salvos)

    /// <summary>Os status brutos do Digimon (cria na primeira vez, inclusive para saves antigos).</summary>
    public static float[] Status(DigimonSalvo d)
    {
        Garantir(d);
        return d.status;
    }

    /// <summary>
    /// Save antigo (nível + treino) ou Digimon novo: cria os status brutos com a força que ele tinha
    /// (valor da espécie no nível, com o bônus antigo de treino), descontando o talento.
    /// </summary>
    public static void Garantir(DigimonSalvo d)
    {
        if (d == null || (d.status != null && d.status.Length == N)) return;
        var f = d.Ficha;
        d.status = new float[N];
        int[] treino = { d.treinoPhysical, d.treinoWisdom, d.treinoOffense, d.treinoDefense, d.treinoBrains, d.treinoSpeed, d.treinoSpirit };
        for (var s = 0; s < N; s++)
        {
            var nivel = Mathf.Max(1, d.nivel);
            float valor;
            if (f != null && StatusEspecie.Tem(f))
                valor = StatusEspecie.Valor(f, (S)s, nivel) * Escala(s) * (1f + Mathf.Clamp(treino[s], 0, 100) / 200f) / Talento(f, s);
            else
                valor = NoNivel(f != null ? f.Stage : DigimonStage.Rookie, s, nivel);
            d.status[s] = Mathf.Max(1f, valor);
        }
    }

    /// <summary>Valor na luta (bruto x talento da espécie atual x bônus da personalidade dela: DadosTS.BonusPersonalidade).</summary>
    public static int NaLuta(DigimonBase f, float bruto, int s) => Mathf.Max(1, Mathf.RoundToInt(bruto * Talento(f, s) * DadosTS.BonusPersonalidade(f, s)));

    public static int NaLuta(DigimonSalvo d, int s) => NaLuta(d.Ficha, Status(d)[s], s);

    /// <summary>Teto do status na luta (teto bruto x talento).</summary>
    public static int TetoNaLuta(DigimonSalvo d, int s)
    {
        var f = d.Ficha;
        return f == null ? 0 : NaLuta(f, Teto(f.Stage, s), s);
    }

    /// <summary>
    /// Valor na luta (o que o jogador vê) de um status desta espécie quando ele está em <paramref name="fracao"/> do
    /// caminho do estágio (0 = começo, 1 = teto). Para mostrar os requisitos da digivolução em números.
    /// </summary>
    public static int ValorNoProgresso(DigimonBase f, int s, float fracao)
    {
        if (f == null) return 0;
        var ini = Inicio(f.Stage, s);
        return NaLuta(f, ini + Mathf.Clamp01(fracao) * (Teto(f.Stage, s) - ini), s);
    }

    /// <summary>Quanto do caminho do estágio (começo → teto) o status já andou: 0 a 1.</summary>
    public static float Progresso(DigimonSalvo d, int s)
    {
        var f = d?.Ficha;
        if (f == null) return 0f;
        var ini = Inicio(f.Stage, s);
        var teto = Teto(f.Stage, s);
        return teto > ini ? Mathf.Clamp01((Status(d)[s] - ini) / (teto - ini)) : 1f;
    }

    public static bool NoTeto(DigimonSalvo d, int s)
    {
        var f = d?.Ficha;
        return f != null && Status(d)[s] >= Teto(f.Stage, s) - 0.001f;
    }

    // ------------------------------------------------------------ Ganhos

    /// <summary>
    /// Soma <paramref name="pontos"/> de treino num status (um treino perfeito = 10): o ganho é uma fração do caminho
    /// do estágio, vezes o talento da espécie e o rendimento do estágio, sem passar do teto. Retorna o ganho bruto.
    /// </summary>
    public static float Crescer(DigimonSalvo d, int s, float pontos)
    {
        var f = d?.Ficha;
        if (f == null || pontos <= 0f) return 0f;
        var st = Status(d);
        var ini = Inicio(f.Stage, s);
        var teto = Teto(f.Stage, s);
        if (st[s] >= teto) return 0f;
        var ganho = pontos * FracaoPorPonto * (teto - ini) * Talento(f, s) * Rendimento(f.Stage);
        var antes = st[s];
        st[s] = Mathf.Min(teto, st[s] + ganho);
        return st[s] - antes;
    }

    /// <summary>Quanto um status subiu na luta (valor mostrado depois - antes).</summary>
    public static int DiferencaNaLuta(DigimonSalvo d, int s, float brutoAntes) =>
        NaLuta(d.Ficha, Status(d)[s], s) - NaLuta(d.Ficha, brutoAntes, s);

    /// <summary>Status que cada treino sobe (o principal) e o vizinho (metade do ganho), como as academias do Next Order.</summary>
    public static int DoTreino(StatusTreino t)
    {
        switch (t)
        {
            case StatusTreino.Physical: return (int)S.HP;
            case StatusTreino.Wisdom: return (int)S.SP;
            case StatusTreino.Offense: return (int)S.ATK;
            case StatusTreino.Defense: return (int)S.DEF;
            case StatusTreino.Brains: return (int)S.INT;
            case StatusTreino.Spirit: return (int)S.SPI;
            default: return (int)S.SPD;
        }
    }

    public static int VizinhoDoTreino(StatusTreino t)
    {
        switch (t)
        {
            case StatusTreino.Physical: return (int)S.DEF;
            case StatusTreino.Wisdom: return (int)S.INT;
            case StatusTreino.Offense: return (int)S.SPD;
            case StatusTreino.Defense: return (int)S.HP;
            case StatusTreino.Brains: return (int)S.SP;
            case StatusTreino.Spirit: return (int)S.DEF;
            default: return (int)S.ATK;
        }
    }

    /// <summary>Sigla de cada status.</summary>
    public static string Sigla(int s) => ((S)s).ToString();

    /// <summary>Uma cópia dos status brutos (para mostrar quanto subiu depois).</summary>
    public static float[] Copia(DigimonSalvo d) => (float[])Status(d).Clone();

    /// <summary>Texto "ATK +3  SPD +1" com o que subiu (valores da luta) desde <paramref name="antes"/>.</summary>
    public static string TextoGanhos(DigimonSalvo d, float[] antes, string separador = "  ")
    {
        if (d == null || antes == null) return "";
        var partes = new List<string>();
        foreach (var s in OrdemTela)
        {
            var dif = DiferencaNaLuta(d, s, antes[s]);
            if (dif > 0) partes.Add($"{Sigla(s)} +{dif}");
        }
        return string.Join(separador, partes);
    }

    /// <summary>Ordem dos status nas telas: HP, SP, ATK, DEF, INT, SPI, SPD.</summary>
    public static readonly int[] OrdemTela = { (int)S.HP, (int)S.SP, (int)S.ATK, (int)S.DEF, (int)S.INT, (int)S.SPI, (int)S.SPD };

    /// <summary>Digivolveu: +10% em todos os status (pode passar do teto do estágio novo).</summary>
    public static void AoDigivolver(DigimonSalvo d)
    {
        var st = Status(d);
        for (var s = 0; s < N; s++) st[s] *= 1f + BonusDigivolucao;
    }

    // ------------------------------------------------------------ Força ("nível" escondido)

    /// <summary>
    /// "Nível" equivalente (1 a 120) pela força bruta, comparada com a curva média do Rookie. Não aparece para o
    /// jogador: serve para o bônus de dano da fórmula e para liberar os golpes da ficha.
    /// </summary>
    public static int NivelEquivalente(float[] bruto)
    {
        if (bruto == null || bruto.Length < N) return 1;
        var r = 0f;
        for (var s = 0; s < 6; s++) r += bruto[s] / Mathf.Max(1f, Media(Grupo.Rookie, s, 1));
        r /= 6f;
        return Mathf.Clamp(Mathf.RoundToInt(1f + (r - 1f) / 0.0275f), 1, 120);
    }

    /// <summary>
    /// Em que ponto da curva de um estágio (1 a 99) ficariam os status do parceiro. Usado para os selvagens não
    /// passarem muito do parceiro no começo.
    /// </summary>
    public static int NivelNoEstagio(DigimonSalvo d, DigimonStage e)
    {
        if (d == null) return 1;
        var st = Status(d);
        var g = GrupoDe(e);
        var soma = 0f;
        for (var s = 0; s < 6; s++)
        {
            float a = Media(g, s, 1), b = Media(g, s, 50), c = Media(g, s, 99);
            var v = st[s];
            float n;
            if (v <= b) n = b > a ? 1f + (v - a) / (b - a) * 49f : 1f;
            else n = c > b ? 50f + (v - b) / (c - b) * 49f : 50f;
            soma += Mathf.Clamp(n, 1f, 99f);
        }
        return Mathf.RoundToInt(soma / 6f);
    }

    /// <summary>
    /// DP (Digimon Power): um número que resume a força, no lugar do nível (como o poder mostrado no Next Order).
    /// Parte da soma dos status da luta (SP vale metade) e passa por uma curva com âncoras nos selvagens comuns:
    /// Agumon ~1100, Greymon ~4000, MetalGreymon ~7000, WarGreymon ~10000 (e ~14500 num Mega no teto).
    /// Entre os estágios cada ponto de status vale ~17 DP; um Rookie muito treinado pode passar de um Champion fraco.
    /// </summary>
    public static int DP(Digimon d)
    {
        if (d == null) return 0;
        var soma = d.MaxHp + d.MaxMp * 0.5f + d.Offense + d.Defense + d.Brains + d.Speed + d.Spirit;
        return Mathf.Max(1, Mathf.RoundToInt(CurvaDP(soma) / 10f) * 10);
    }

    // (soma dos status, DP): bebê, Rookie comum, Champion comum, Ultimate comum, Mega comum.
    private static readonly Vector2[] AncorasDP =
    {
        new Vector2(150f, 100f), new Vector2(280f, 1100f), new Vector2(455f, 4000f), new Vector2(632f, 7000f), new Vector2(880f, 10000f)
    };

    private static float CurvaDP(float soma)
    {
        var a = AncorasDP;
        if (soma <= a[0].x) return a[0].y * soma / a[0].x;
        for (var i = 1; i < a.Length; i++)
            if (soma <= a[i].x) return Mathf.Lerp(a[i - 1].y, a[i].y, (soma - a[i - 1].x) / (a[i].x - a[i - 1].x));
        var u = a.Length - 1;
        var inclinacao = (a[u].y - a[u - 1].y) / (a[u].x - a[u - 1].x);
        return a[u].y + (soma - a[u].x) * inclinacao;
    }

    public static int DP(DigimonSalvo d) => d?.Ficha == null ? 0 : DP(new Digimon(d));

    /// <summary>Força geral (média dos status da luta, sem HP e SP) para comparar dois Digimon.</summary>
    public static float Forca(Digimon d) => d == null ? 1f : (d.Offense + d.Defense + d.Brains + d.Speed + d.Spirit) / 5f;

    // ------------------------------------------------------------ Batalha

    // O que o parceiro usou e sofreu na luta atual (para saber quais status sobem na vitória).
    private static float _fisicos, _deLonge, _comSp, _danoFisico, _danoDeLonge;

    /// <summary>Começo de uma batalha: zera o registro.</summary>
    public static void IniciarBatalha() => _fisicos = _deLonge = _comSp = _danoFisico = _danoDeLonge = 0f;

    /// <summary>Chamado a cada golpe que acerta (CalculoDano.Calcular).</summary>
    public static void Registrar(Digimon atacante, Digimon defensor, Tecnica t, int dano)
    {
        if (t == null) return;
        var deLonge = t.Tipo == TipoTecnica.Magica;
        if (atacante != null && atacante.Salvo != null)
        {
            if (deLonge) _deLonge++; else _fisicos++;
            if (t.CustoMP > 0) _comSp++;
        }
        if (defensor != null && defensor.Salvo != null && defensor.MaxHp > 0)
        {
            var parte = dano / (float)defensor.MaxHp;
            if (deLonge) _danoDeLonge += parte; else _danoFisico += parte;
        }
    }

    /// <summary>
    /// Vitória: o parceiro cresce no que usou (golpes de perto → ATK, de longe → INT, técnicas → SP, apanhar → HP e
    /// DEF/SPI, e sempre um pouco de SPD). Inimigo mais forte rende mais. Retorna os status de antes (para o texto).
    /// </summary>
    public static float[] DepoisDaVitoria(DigimonSalvo d, Digimon parceiro, Digimon inimigo)
    {
        if (d == null || d.Ficha == null) return null;
        var antes = Copia(d);
        var forca = Mathf.Clamp(Forca(inimigo) / Mathf.Max(1f, Forca(parceiro)), 0.5f, 1.6f) * EventosJogo.MultCrescimento; // (x bônus de evento)
        var peso = new float[N];
        peso[(int)S.ATK] = _fisicos;
        peso[(int)S.INT] = _deLonge;
        peso[(int)S.SP] = _comSp * 0.5f;
        peso[(int)S.HP] = (_danoFisico + _danoDeLonge) * 3f;
        peso[(int)S.DEF] = _danoFisico * 3f;
        peso[(int)S.SPI] = _danoDeLonge * 3f;
        var golpes = Mathf.Max(1f, _fisicos + _deLonge);
        peso[(int)S.SPD] = golpes * 0.25f;
        if (_fisicos + _deLonge <= 0f) peso[(int)S.ATK] = 1f; // (luta sem registro: ATK e SPD)
        var total = peso.Sum();
        for (var s = 0; s < N; s++)
            if (peso[s] > 0f) Crescer(d, s, PontosPorVitoria * forca * peso[s] / total);
        // Os do Storage aprendem um pouco assistindo: uma fração do que o parceiro ganhou, nos mesmos status.
        var colecao = PerfilJogador.Atual != null ? PerfilJogador.Atual.colecao : null;
        if (colecao != null)
            foreach (var outro in colecao)
            {
                if (outro == null || outro == d || outro.Ficha == null) continue;
                for (var s = 0; s < N; s++)
                    if (peso[s] > 0f) Crescer(outro, s, PontosPorVitoria * FracaoStorage * forca * peso[s] / total);
            }
        IniciarBatalha();
        return antes;
    }
}
