using UnityEngine;

/// <summary>Resultado de um golpe decidido pelo anfitrião do duelo (o convidado só repete).</summary>
public class ResultadoGolpe
{
    public bool Desviou, Critico, Defendeu, Firme, Derrubou;
    public int Dano;
}

/// <summary>
/// Duelo ao vivo — lado do convidado ("espelho"): a IA não roda; tudo o que acontece com este Digimon vem do
/// anfitrião, que simula a luta inteira (<see cref="DueloRede"/>). Posição, rotação, vida, MP e "andando" chegam
/// em quadros; técnicas, reações, golpes, dano, status e cura chegam como eventos, e aqui são repetidos com as
/// mesmas animações e efeitos.
/// </summary>
public partial class CriaturaArena
{
    /// <summary>Convidado do duelo: este Digimon só repete o que o anfitrião mandou.</summary>
    public bool Espelho { get; private set; }

    /// <summary>Andando agora? (anfitrião: para gravar; convidado: o que chegou)</summary>
    public bool Movendo => Espelho ? MovendoRemoto : estaMovendo && _estado == Estado.Livre;

    private bool MovendoRemoto;
    private int _perdaForcada;
    private bool _temPoseRemota;
    private Vector3 _posRemota;
    private Quaternion _giroRemoto;

    /// <summary>Liga o modo espelho (antes da luta): sem IA, sem física própria.</summary>
    public void PrepararEspelho()
    {
        Espelho = true;
        podeLutar = false;
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.linearVelocity = Vector3.zero;
        }
    }

    // ------------------------------------------------------------ Quadros (posição, vida, MP)

    public void DefinirPoseRemota(Vector3 pos, Quaternion giro, bool movendo)
    {
        _posRemota = pos;
        _giroRemoto = giro;
        _temPoseRemota = true;
        MovendoRemoto = movendo;
    }

    private void AplicarPoseRemota()
    {
        transform.SetPositionAndRotation(_posRemota, _giroRemoto);
        if (rb != null) { rb.position = _posRemota; rb.rotation = _giroRemoto; }
    }

    public void DefinirMpRemoto(float fracao) => _mp = _mpMax * Mathf.Clamp01(fracao);

    public float FracaoMp => _mpMax > 0 ? _mp / _mpMax : 0f;

    // ------------------------------------------------------------ Eventos

    /// <summary>Técnica pela chave gravada ("#b" = golpe básico; senão o nome).</summary>
    public Tecnica TecnicaPorChave(string chave)
    {
        if (chave == "#b")
            return _repertorio?.Find(x => x.Basica) ?? Tecnica.Basico(Dados != null ? Dados.Base.Atribute : DigimonAttribute.Null);
        return _repertorio?.Find(x => x.Nome == chave) ?? Tecnica.PorNome(chave);
    }

    /// <summary>Usou uma técnica no anfitrião: faz a mesma aqui (animação, disparos e efeitos).</summary>
    public void AgirRemoto(Tecnica t, int perda)
    {
        if (t == null || !Vivo) return;
        _perdaForcada = perda;
        StopCoroutine(nameof(Cambalear));
        StartCoroutine(Agir(t));
    }

    /// <summary>Reagiu a um golpe vindo: 1 = esquiva, 2 = guarda (por <paramref name="duracao"/> s).</summary>
    public void ReagirRemoto(int tipo, bool deDisparo, float duracao)
    {
        if (!Vivo) return;
        if (tipo == 1) { StartCoroutine(Esquivar(inimigo, deDisparo)); return; }
        _estado = Estado.Defendendo;
        _fimDefesa = Time.time + duracao;
        Animar("Guard");
        EfeitosBatalha.Escudo(transform, Vector3.up * _altura * 0.5f, _altura * 1.2f, duracao);
    }

    /// <summary>Um golpe chegou no anfitrião: mesmo resultado aqui (efeitos, empurrão, queda).</summary>
    public void GolpeRemoto(CriaturaArena atacante, Tecnica t, float fracao, ResultadoGolpe r) => ReceberGolpeInterno(atacante, t, fracao, r);

    /// <summary>Número do dano (e o "Held on!") como no anfitrião; a vida vem nos quadros.</summary>
    public void DanoRemoto(int dano, bool aguentou)
    {
        if (aguentou) TextoDeBatalha.Mostrar(Topo() + Vector3.up * _altura * 0.3f, "Held on!", new Color(1f, 0.6f, 0.8f), 44f);
        var tamanho = Mathf.Lerp(56f, 96f, Mathf.Clamp01(dano / (float)Mathf.Max(1, vidaMaxima) * 3f));
        TextoDeBatalha.Mostrar(Topo(), dano.ToString(), EhParceiro() ? TextoDeBatalha.CorDanoParceiro : TextoDeBatalha.CorDanoInimigo, tamanho);
        RecebeuDano?.Invoke(this, dano);
    }

    /// <summary>Golpe de perto que não alcançou (no anfitrião).</summary>
    public void ErrouRemoto() => TextoDeBatalha.Mostrar(Topo(), "Miss", TextoDeBatalha.CorDefesa, 44f);

    public void StatusRemoto(EfeitoStatus e) { if (Vivo) PegarStatus(e); }

    public void StatusFimRemoto(EfeitoStatus e, bool comTexto) => TirarStatus(e, comTexto ? "Woke up!" : null);

    public void PurificarRemoto() => Purificar();

    public void CuraRemota(int cura) { if (Vivo) MostrarCura(cura); }
}
