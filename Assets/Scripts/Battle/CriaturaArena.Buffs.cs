using UnityEngine;

/// <summary>
/// Buffs e debuffs da luta (como no Time Stranger): Attack Charge (ataque +), Guard Field (defesa +), Speed Charge
/// (velocidade +), Speed Bind (velocidade do inimigo -) e Safety Guard (não pega efeitos de status). Cada um dura
/// alguns segundos; usar de novo renova o tempo (não acumula).
/// </summary>
public partial class CriaturaArena
{
    private readonly float[] _buffMod = new float[4];
    private readonly float[] _buffFim = new float[4];
    private float _fimImune;

    private float Buff(StatusBuff b) => Time.time < _buffFim[(int)b] ? _buffMod[(int)b] : 0f;

    /// <summary>Multiplicador de ataque dos buffs (1 = normal).</summary>
    private float BuffAtaque => Mathf.Max(0.3f, 1f + Buff(StatusBuff.Ataque));
    private float BuffDefesa => Mathf.Max(0.3f, 1f + Buff(StatusBuff.Defesa));
    private float BuffVelocidade => Mathf.Max(0.3f, 1f + Buff(StatusBuff.Velocidade));

    /// <summary>Safety Guard ativo: não pega efeitos de status.</summary>
    public bool ImuneStatus => Time.time < _fimImune;

    /// <summary>Este buff (ou debuff) ainda está valendo?</summary>
    private bool BuffAtivo(StatusBuff b, bool negativo) =>
        b != StatusBuff.Nenhum && Time.time < _buffFim[(int)b] && (_buffMod[(int)b] < 0f) == negativo;

    /// <summary>Aplica o efeito de uma técnica de suporte (em si mesmo ou, no debuff, no alvo).</summary>
    private void AplicarSuporte(Tecnica t, Color cor)
    {
        var b = t.BuffEfetivo;
        if (t.BuffNoInimigo)
        {
            if (InimigoVivo && b != StatusBuff.Nenhum) inimigo.ReceberBuff(b, -t.BuffMod, t.TempoEfeito, cor);
            return;
        }
        if (b != StatusBuff.Nenhum) ReceberBuff(b, t.BuffMod, t.TempoEfeito, cor);
        if (t.ImuneStatus)
        {
            _fimImune = Time.time + t.TempoEfeito;
            EfeitosBatalha.Escudo(transform, Vector3.up * _altura * 0.5f, _altura * 1.3f, 0.8f);
            TextoDeBatalha.Mostrar(Topo() + Vector3.up * _altura * 0.2f, "Status guard", TextoDeBatalha.CorDefesa, 40f);
        }
        if (b == StatusBuff.Ataque) _fimFirmeza = Time.time + t.TempoEfeito; // Attack Charge: não cambaleia (como antes)
    }

    /// <summary>Recebe um buff (mod &gt; 0) ou debuff (mod &lt; 0) por alguns segundos.</summary>
    public void ReceberBuff(StatusBuff b, float mod, float segundos, Color cor)
    {
        if (b == StatusBuff.Nenhum || !Vivo) return;
        _buffMod[(int)b] = mod;
        _buffFim[(int)b] = Time.time + segundos;
        var sobe = mod >= 0f;
        if (sobe)
        {
            EfeitosBatalha.Aura(transform, _altura, cor);
            VfxBatalha.Tocar("aura", transform.position, Quaternion.identity, _altura, transform);
        }
        else EfeitosBatalha.Aura(transform, _altura, new Color(0.55f, 0.35f, 0.75f));
        TextoDeBatalha.Mostrar(Topo(), Tecnica.NomeBuff(b) + (sobe ? " ↑" : " ↓"),
            sobe ? TextoDeBatalha.CorDefesa : new Color(0.75f, 0.55f, 1f), 44f);
    }

    /// <summary>Nota da IA para uma técnica de buff/debuff (0 = não vale agora).</summary>
    private float NotaBuff(Tecnica t, float basico, float minhaVida)
    {
        var golpesParaVencer = InimigoVivo ? inimigo.vidaAtual / Mathf.Max(1f, basico) : 0f;
        // Luta quase no fim ou vida baixa: melhor atacar.
        if (golpesParaVencer < 4f || minhaVida < 0.35f) return 0f;
        var b = t.BuffEfetivo;
        var nota = 0f;
        if (t.BuffNoInimigo)
        {
            if (InimigoVivo && !inimigo.BuffAtivo(b, true)) nota = basico * 1.3f;
        }
        else
        {
            if (b != StatusBuff.Nenhum && !BuffAtivo(b, false))
                nota = b == StatusBuff.Ataque ? basico * 1.5f
                    : b == StatusBuff.Defesa ? basico * (1f + (1f - minhaVida)) * 1.2f
                    : basico * 1.3f;
            // Safety Guard: vale mais se o inimigo tem técnicas de status.
            if (t.ImuneStatus && !ImuneStatus) nota = Mathf.Max(nota, InimigoUsaStatus ? basico * 1.6f : basico * 0.5f);
        }
        // Velocidade (Speed Charge em si, Speed Bind no inimigo): quem luta de perto precisa alcançar o alvo, então
        // vale bem mais para ele — ainda mais com o inimigo longe. Quem ataca de longe quase não precisa.
        if (b == StatusBuff.Velocidade && nota > 0f)
        {
            nota *= Mathf.Lerp(0.6f, 2.2f, FracaoCorpoACorpo);
            if (InimigoVivo && FracaoCorpoACorpo > 0.5f && DistanciaAte(inimigo) > Perto * 2f) nota *= 1.3f;
        }
        if (Personalidade == DigimonPersonalities.Builder) nota *= 1.6f;
        return nota;
    }

    /// <summary>Quanto do repertório de ataque é corpo a corpo (0 = só de longe, 1 = só de perto).</summary>
    private float FracaoCorpoACorpo
    {
        get
        {
            if (_repertorio == null) return 0.5f;
            int perto = 0, total = 0;
            foreach (var x in _repertorio)
            {
                if (x.Tipo == TipoTecnica.Suporte) continue;
                total++;
                if (!x.ADistancia) perto++;
            }
            return total > 0 ? perto / (float)total : 0.5f;
        }
    }

    private bool InimigoUsaStatus => InimigoVivo && inimigo._repertorio != null &&
                                     inimigo._repertorio.Exists(x => x.Efeito != EfeitoStatus.Nenhum && x.ChanceEfeito > 0f);
}
