using System;
using UnityEngine;

/// <summary>
/// Um som em loop que acompanha um efeito (Sons.Loop): entra com um fade curto, toca enquanto o efeito existe e
/// sai com fade quando ele acaba (as partículas param de sair, a condição fica falsa ou passam <see cref="Maximo"/> s).
/// </summary>
public class SomLoop : MonoBehaviour
{
    private const float Maximo = 8f, Entrada = 0.08f, Saida = 0.25f;

    private AudioSource _fonte;
    private float _volume, _inicio;
    private Func<bool> _ativo;
    private ParticleSystem[] _particulas;
    private bool _seguiaParticulas, _viuEmitir, _parando;

    public void Iniciar(AudioSource fonte, float volume, Func<bool> ativo, GameObject particulas)
    {
        _fonte = fonte;
        _volume = volume;
        _ativo = ativo;
        _inicio = Time.time;
        _seguiaParticulas = particulas != null;
        if (_seguiaParticulas) _particulas = particulas.GetComponentsInChildren<ParticleSystem>(true);
    }

    /// <summary>Para o som (com fade).</summary>
    public void Parar() => _parando = true;

    private void Update()
    {
        if (_fonte == null) { Destroy(gameObject); return; }
        if (!_parando) _parando = !Continua();
        var alvo = _parando ? 0f : _volume;
        var passo = Time.deltaTime * _volume / (_parando ? Saida : Entrada);
        _fonte.volume = Mathf.MoveTowards(_fonte.volume, alvo, passo);
        if (_parando && _fonte.volume <= 0.001f) Destroy(gameObject);
    }

    private bool Continua()
    {
        if (Time.time - _inicio > Maximo) return false;
        if (_ativo != null && !_ativo()) return false;
        if (!_seguiaParticulas) return true;
        // Só com a partícula: enquanto alguma estiver soltando (e o objeto existir).
        var emitindo = false;
        if (_particulas != null)
            foreach (var p in _particulas)
                if (p != null && p.isEmitting) { emitindo = true; break; }
        if (emitindo) _viuEmitir = true;
        return emitindo || (!_viuEmitir && Time.time - _inicio < 0.5f); // espera a partícula começar
    }
}
