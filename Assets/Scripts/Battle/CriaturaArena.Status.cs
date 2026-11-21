using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Efeitos de status na arena, os do Digimon Story: Time Stranger (veneno, paralisia, sono, confusão, cristalização)
/// e as técnicas de suporte que curam (Heal) ou tiram os efeitos (Meditator / Restore).
/// </summary>
public partial class CriaturaArena
{
    private readonly Dictionary<EfeitoStatus, float> _status = new Dictionary<EfeitoStatus, float>(); // efeito -> fim (Time.time)
    private float _proximoTique;

    /// <summary>Efeitos ativos agora (para a HUD).</summary>
    public IEnumerable<EfeitoStatus> StatusAtivos => _status.Keys;

    public bool TemStatus(EfeitoStatus e) => _status.ContainsKey(e);
    /// <summary>Cristalizado: não usa técnicas, só o golpe básico (como no Time Stranger).</summary>
    private bool Silenciado => TemStatus(EfeitoStatus.Cristalizacao);
    /// <summary>Dormindo: não anda nem age.</summary>
    private bool Imobilizado => TemStatus(EfeitoStatus.Sono);
    private bool TemEfeitoRuim => _status.Count > 0;
    /// <summary>Paralisado anda mais devagar.</summary>
    private float FatorParalisia => TemStatus(EfeitoStatus.Paralisia) ? 0.6f : 1f;

    /// <summary>Quanto a barra de ação enche (0 = parada).</summary>
    private float RitmoBarraStatus => Imobilizado ? 0f : TemStatus(EfeitoStatus.Paralisia) ? 0.55f : 1f;

    /// <summary>Tenta causar o efeito (a chance cai um pouco com o SPI de quem leva). true se pegou.</summary>
    public bool AplicarStatus(EfeitoStatus e, float chance, CriaturaArena causador)
    {
        if (Espelho) return false; // duelo (convidado): os efeitos chegam do anfitrião (StatusRemoto)
        if (e == EfeitoStatus.Nenhum || !Vivo || chance <= 0f) return false;
        if (ImuneStatus) // Safety Guard
        {
            TextoDeBatalha.Mostrar(Topo(), "Guarded", TextoDeBatalha.CorDefesa, 40f);
            return false;
        }
        if (causador != null && causador.Dados != null && Dados != null)
            chance *= Mathf.Lerp(0.6f, 1.4f, CalculoDano.Relativo(causador.Dados.Brains, Dados.Spirit));
        if (Random.value >= chance) return false;
        PegarStatus(e);
        return true;
    }

    /// <summary>O efeito pegou: marca, mostra e (no anfitrião do duelo) grava.</summary>
    private void PegarStatus(EfeitoStatus e)
    {
        DueloRede.Status(this, e);
        var novo = !_status.ContainsKey(e);
        _status[e] = Time.time + InfoStatus.Duracao(e);
        var cor = InfoStatus.Cor(e);
        TextoDeBatalha.Mostrar(Topo() + Vector3.up * _altura * 0.25f, InfoStatus.AoPegar(e), cor, 42f);
        BrilhoStatus(cor, novo ? 26 : 12);
        if (e == EfeitoStatus.Sono)
        {
            _estado = Estado.Livre;
            _barraAcao = 0f;
        }
        if (e == EfeitoStatus.Cristalizacao)
        {
            EfeitosBatalha.Impacto(Centro(), _altura * 0.7f, cor, true);
            if (_plano != null && !_plano.Basica) _plano = null; // troca para o golpe básico
        }
    }

    private void TirarStatus(EfeitoStatus e, string texto = null)
    {
        if (!_status.Remove(e)) return;
        DueloRede.StatusFim(this, e, !string.IsNullOrEmpty(texto));
        if (!string.IsNullOrEmpty(texto)) TextoDeBatalha.Mostrar(Topo(), texto, InfoStatus.Cor(e), 38f);
    }

    /// <summary>Tira todos os efeitos (técnica Meditator / Restore).</summary>
    private void Purificar()
    {
        if (_status.Count == 0) return;
        _status.Clear();
        DueloRede.Purificou(this);
        TextoDeBatalha.Mostrar(Topo() + Vector3.up * _altura * 0.2f, "Status cured!", new Color(0.6f, 1f, 0.85f), 40f);
    }

    /// <summary>Recupera essa fração da vida máxima (técnica Heal).</summary>
    private void Curar(float fracao)
    {
        if (!Vivo || fracao <= 0f) return;
        var cura = Mathf.Max(1, Mathf.RoundToInt(vidaMaxima * fracao));
        cura = Mathf.Min(cura, vidaMaxima - vidaAtual);
        vidaAtual += cura;
        if (hpBar != null) hpBar.SetHP(vidaAtual);
        if (doJogador) FeelBatalha.VidaParceiro(vidaAtual / (float)Mathf.Max(1, vidaMaxima));
        DueloRede.Curou(this, cura);
        MostrarCura(cura);
    }

    private void MostrarCura(int cura)
    {
        TextoDeBatalha.Mostrar(Topo(), "+" + cura, new Color(0.4f, 1f, 0.5f), 60f);
        BrilhoStatus(new Color(0.45f, 1f, 0.55f), 30);
    }

    /// <summary>A cada quadro: o veneno tira vida e os efeitos vencidos acabam.</summary>
    private void AtualizarStatus()
    {
        if (_status.Count == 0) return;
        List<EfeitoStatus> vencidos = null;
        foreach (var kv in _status)
            if (Time.time >= kv.Value) (vencidos ??= new List<EfeitoStatus>()).Add(kv.Key);
        if (vencidos != null)
            foreach (var e in vencidos)
                TirarStatus(e, e == EfeitoStatus.Sono ? "Woke up!" : null);

        if (Time.time < _proximoTique) return;
        _proximoTique = Time.time + 1.5f;
        if (TemStatus(EfeitoStatus.Sono)) TextoDeBatalha.Mostrar(Topo(), "Zzz...", InfoStatus.Cor(EfeitoStatus.Sono), 34f);
        if (TemStatus(EfeitoStatus.Paralisia)) BrilhoStatus(InfoStatus.Cor(EfeitoStatus.Paralisia), 6);
        if (TemStatus(EfeitoStatus.Confusao)) BrilhoStatus(InfoStatus.Cor(EfeitoStatus.Confusao), 6);
        if (TemStatus(EfeitoStatus.Cristalizacao)) BrilhoStatus(InfoStatus.Cor(EfeitoStatus.Cristalizacao), 8);
        if (TemStatus(EfeitoStatus.Veneno))
        {
            BrilhoStatus(InfoStatus.Cor(EfeitoStatus.Veneno), 10);
            if (vidaAtual > 1) ReceberDano(Mathf.Clamp(Mathf.RoundToInt(vidaMaxima * 0.035f), 1, vidaAtual - 1)); // sozinho não derruba
        }
    }

    /// <summary>
    /// Na hora de agir: paralisado às vezes trava, confuso às vezes se acerta.
    /// 0 = age normalmente; 1 = travou (paralisia); 2 = se acertou (confusão).
    /// </summary>
    private int PerdaPorStatus()
    {
        if (TemStatus(EfeitoStatus.Paralisia) && Random.value < 0.25f)
        {
            MostrarPerda(1);
            return 1;
        }
        if (TemStatus(EfeitoStatus.Confusao) && Random.value < 0.33f)
        {
            MostrarPerda(2);
            if (Dados != null && vidaAtual > 1)
            {
                var dano = Mathf.Max(1, Mathf.RoundToInt(CalculoDano.Estimar(Dados, Dados, Tecnica.Basico(Dados.Base.Atribute)) * 0.8f));
                ReceberDano(Mathf.Min(dano, vidaAtual - 1));
            }
            return 2;
        }
        return 0;
    }

    /// <summary>O que aparece quando perde a vez (no convidado do duelo, sem o dano: ele vem como evento).</summary>
    private void MostrarPerda(int codigo)
    {
        if (codigo == 1)
        {
            TextoDeBatalha.Mostrar(Topo(), "Can't move!", InfoStatus.Cor(EfeitoStatus.Paralisia), 40f);
            BrilhoStatus(InfoStatus.Cor(EfeitoStatus.Paralisia), 20);
        }
        else if (codigo == 2)
        {
            TextoDeBatalha.Mostrar(Topo() + Vector3.up * _altura * 0.2f, "Hurt itself!", InfoStatus.Cor(EfeitoStatus.Confusao), 40f);
            Animar("Damage");
        }
    }

    /// <summary>Levou um golpe: acorda, e a técnica pode causar o efeito dela.</summary>
    private void StatusAoLevarGolpe(CriaturaArena atacante, Tecnica t, float fracao = 1f)
    {
        if (!Vivo) return;
        if (TemStatus(EfeitoStatus.Sono)) TirarStatus(EfeitoStatus.Sono, "Woke up!");
        if (t != null && t.Efeito != EfeitoStatus.Nenhum) AplicarStatus(t.Efeito, t.ChanceEfeito * Mathf.Clamp01(fracao), atacante); // vários acertos dividem a chance
    }

    private void BrilhoStatus(Color cor, int quantidade)
    {
        EfeitosBatalha.Emitir("Status", Centro(), Quaternion.identity, new EfeitosBatalha.Particulas
        {
            Cor = cor, Tamanho = _altura * 0.07f, Vida = 0.7f, Velocidade = _altura * 0.8f, Rajada = quantidade,
            Forma = ParticleSystemShapeType.Sphere, Raio = _altura * 0.35f, Duracao = 0.1f, Gravidade = -0.15f,
            Textura = EfeitosBatalha.Tex("spark_01")
        });
    }

    /// <summary>Nota da IA para uma técnica de suporte que cura ou purifica.</summary>
    private float NotaSuporteCura(Tecnica t, float basico, float minhaVida)
    {
        var nota = 0f;
        if (t.Cura > 0f && minhaVida < 0.6f) nota += basico * 6f * t.Cura * (1f - minhaVida) * 2f;
        if (t.Purifica && TemEfeitoRuim) nota += basico * 2.2f;
        return nota;
    }
}
