using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sons do jogo (todos em Resources):
/// - Sons/Digimon/&lt;Especie&gt;/: vozes e efeitos de cada Digimon (Digimon Rumble Arena 2): fx_special_attack_side/up/down
///   _sfx (efeito do especial) e _dialog (o grito), ouch_tlk_N (dor), deathknell_tlk (nocaute), intro_tlk (entrada),
///   gotit_tlk (vitória), digivolve_tlk (digivolução)... Formas sem pasta usam a da forma base (WarGreymon_X → WarGreymon).
/// - Sons/Comum/: golpes genéricos (weak_hit, strong_hit, fist_hit_flesh..., able_to_evolve).
/// - Sons/Win95/: sons do Windows 95 da interface (só no tema Windows 95).
/// - Musica/: músicas (battle_theme = tema de batalha).
/// O volume geral segue o "Sound On/Off" (AudioListener.volume).
/// </summary>
public static class Sons
{
    public const string PastaDigimon = "Sons/Digimon/";
    /// <summary>Estouro de bolha (do Gomamon): padrão de todas as técnicas de estilo Bolhas.</summary>
    public const string Bolha = "Sons/Digimon/Gomamon/GomamonBubblePop";

    private static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
    private static readonly Dictionary<string, AudioClip[]> _pastas = new Dictionary<string, AudioClip[]>();
    private static readonly Dictionary<string, float> _ultimaVez = new Dictionary<string, float>();

    // ------------------------------------------------------------ Tocar

    /// <summary>Um clip pelo caminho em Resources (sem extensão), ex.: "Sons/Comum/strong_hit". null se não existe.</summary>
    public static AudioClip Clip(string caminho)
    {
        if (string.IsNullOrEmpty(caminho)) return null;
        if (_clips.TryGetValue(caminho, out var c)) return c;
        c = Resources.Load<AudioClip>(caminho);
        _clips[caminho] = c;
        return c;
    }

    /// <summary>Toca um efeito (2D). <paramref name="caminho"/> relativo a Resources (ou a Sons/, ex.: "Comum/strong_hit").</summary>
    public static void Tocar(string caminho, float volume = 1f, float pitch = 1f)
    {
        var c = Clip(caminho) ?? Clip("Sons/" + caminho);
        Tocar(c, volume, pitch);
    }

    public static void Tocar(AudioClip clip, float volume = 1f, float pitch = 1f)
    {
        if (clip == null) return;
        // O mesmo som duas vezes no mesmo instante (ex.: rajada de balas) só soa uma vez.
        if (_ultimaVez.TryGetValue(clip.name, out var t) && Time.unscaledTime - t < 0.05f) return;
        _ultimaVez[clip.name] = Time.unscaledTime;
        var fonte = Fontes.Livre();
        fonte.pitch = pitch;
        fonte.PlayOneShot(clip, volume);
    }

    // ------------------------------------------------------------ Digimon

    /// <summary>Todos os sons da espécie (ou da forma base dela). Vazio se não tiver.</summary>
    public static AudioClip[] DaEspecie(DigimonBase ficha) => ficha == null ? Array.Empty<AudioClip>() : DaEspecie(ficha.name);

    public static AudioClip[] DaEspecie(string especie)
    {
        if (string.IsNullOrEmpty(especie)) return Array.Empty<AudioClip>();
        if (_pastas.TryGetValue(especie, out var l)) return l;
        // WarGreymon_X → WarGreymon; Gallantmon_Crimson_Mode → Gallantmon_Crimson → Gallantmon.
        var nome = especie;
        l = Resources.LoadAll<AudioClip>(PastaDigimon + nome);
        while (l.Length == 0 && nome.LastIndexOf('_') > 0)
        {
            nome = nome.Substring(0, nome.LastIndexOf('_'));
            l = Resources.LoadAll<AudioClip>(PastaDigimon + nome);
        }
        _pastas[especie] = l;
        return l;
    }

    /// <summary>Um som da espécie que começa com <paramref name="prefixo"/> (sorteia entre ouch_tlk_1, _2, _3...).</summary>
    public static AudioClip DoDigimon(DigimonBase ficha, string prefixo)
    {
        var l = DaEspecie(ficha);
        if (l.Length == 0) return null;
        AudioClip achou = null;
        var n = 0;
        foreach (var c in l)
            if (c != null && c.name.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase) && UnityEngine.Random.Range(0, ++n) == 0) achou = c;
        return achou;
    }

    /// <summary>Toca a voz/efeito do Digimon (ex.: "ouch", "deathknell", "intro"). false se ele não tem esse som.</summary>
    public static bool Digimon(DigimonBase ficha, string prefixo, float volume = 1f)
    {
        var c = DoDigimon(ficha, prefixo);
        if (c == null) return false;
        Tocar(c, volume);
        return true;
    }

    // ------------------------------------------------------------ Técnicas

    /// <summary>
    /// Som ao usar a técnica: o grito (voz=) e o efeito (som=) escolhidos na Vitrine; sem escolha, o especial da
    /// espécie (lado = de longe, cima = de perto, baixo = suporte), e nos golpes de perto um "whoosh" genérico.
    /// </summary>
    public static void Tecnica(DigimonBase ficha, Tecnica t)
    {
        if (t == null) return;
        if (t.Basica)
        {
            if (t.Tipo == TipoTecnica.Fisica) Tocar("Sons/Comum/speed_arm_0" + UnityEngine.Random.Range(1, 8), 0.5f);
            return;
        }
        var lado = t.Tipo == TipoTecnica.Magica ? "side" : t.Tipo == TipoTecnica.Fisica ? "up" : "down";
        // Grito: só nas técnicas especiais (as da espécie, tecnicas.txt), a não ser que a Vitrine escolha um.
        if (t.Voz == "-") { }
        else if (!string.IsNullOrEmpty(t.Voz)) Tocar(t.Voz, 0.9f);
        else if (global::Tecnica.Especial(t.Nome)) Digimon(ficha, $"fx_special_attack_{lado}_dialog", 0.9f);

        if (t.Som == "-") return;
        if (!string.IsNullOrEmpty(t.Som)) { Tocar(t.Som); return; }
        // Bolhas (Bubble Blow, Soap Flower...): o estouro de bolha sai a cada bolha, no próprio estilo (EstiloBolhas).
        if (t.Estilo == EstiloTecnica.Bolhas) return;
        // Heavy Strike (I, II, III...): soco pesado genérico.
        if (t.Nome != null && t.Nome.StartsWith("Heavy Strike", StringComparison.OrdinalIgnoreCase)) { Tocar("Sons/Comum/ironfisthit", 0.85f); return; }
        if (Digimon(ficha, $"fx_special_attack_{lado}_sfx")) return;
        if (t.Tipo == TipoTecnica.Fisica) Tocar("Sons/Comum/fireup_swing1", 0.7f);
    }

    /// <summary>Som do golpe acertando: pela força (fração da vida) e se foi crítico ou defendido.</summary>
    public static void Golpe(float peso, bool critico, bool defendeu, bool fisico)
    {
        string nome;
        if (defendeu) nome = "fist_hit_block";
        else if (critico) nome = "fist_hit_flesh_super_hard";
        else if (peso > 0.6f) nome = fisico ? "fist_hit_flesh_hard" : "strong_hit";
        else if (peso > 0.25f) nome = fisico ? "fist_hit_flesh_medium" : "strong_hit";
        else nome = fisico ? "fist_hit_flesh" : "weak_hit";
        Tocar("Sons/Comum/" + nome, 0.8f, UnityEngine.Random.Range(0.94f, 1.06f));
    }

    /// <summary>Lista para a Vitrine: todos os sons (caminhos relativos a Resources, sem extensão).</summary>
    public static List<string> Todos(DigimonBase especie = null)
    {
        var l = new List<string> ();
        if (especie != null)
            foreach (var c in DaEspecie(especie)) if (c != null) l.Add(PastaDigimon + EspecieDaPasta(especie) + "/" + c.name);
        foreach (var c in Resources.LoadAll<AudioClip>("Sons/Comum")) l.Add("Sons/Comum/" + c.name);
        return l;
    }

    /// <summary>A pasta de sons que a espécie usa (ela mesma ou a forma base).</summary>
    public static string EspecieDaPasta(DigimonBase ficha)
    {
        if (ficha == null) return null;
        var nome = ficha.name;
        while (Resources.LoadAll<AudioClip>(PastaDigimon + nome).Length == 0 && nome.LastIndexOf('_') > 0)
            nome = nome.Substring(0, nome.LastIndexOf('_'));
        return nome;
    }

    // ------------------------------------------------------------ Som em loop (sopro, raio, tornado...)

    /// <summary>
    /// Toca <paramref name="caminho"/> em loop enquanto <paramref name="ativo"/> for verdadeiro (checado a cada quadro).
    /// Com <paramref name="particulas"/>, só enquanto alguma delas estiver soltando partículas. Para com um fade curto.
    /// </summary>
    public static SomLoop Loop(string caminho, Func<bool> ativo, GameObject particulas = null, float volume = 0.8f)
    {
        if (string.IsNullOrEmpty(caminho) || caminho == "-") return null;
        var clip = Clip(caminho) ?? Clip("Sons/" + caminho);
        if (clip == null) return null;
        var go = new GameObject("SomLoop_" + clip.name);
        SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
        var s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.Play();
        var l = go.AddComponent<SomLoop>();
        l.Iniciar(s, volume, ativo, particulas);
        return l;
    }

    // ------------------------------------------------------------ Windows 95

    /// <summary>Som do Windows 95 (Sons/Win95/&lt;nome&gt;), só no tema Windows 95.</summary>
    public static void Win95(string nome, float volume = 0.8f)
    {
        if (!TemaUI.Win95) return;
        Tocar("Sons/Win95/" + nome, volume);
    }

    /// <summary>O som da caixa de mensagem pelo ícone dela ("erro", "aviso", pergunta...).</summary>
    public static void MensagemWin95(string icone, bool pergunta)
    {
        switch (icone)
        {
            case "erro": Win95("dialog-error"); break;
            case "aviso": case "exclamacao": Win95("dialog-warning"); break;
            default: Win95(pergunta ? "dialog-question" : "dialog-information"); break;
        }
    }

    // ------------------------------------------------------------ Música

    private static AudioSource _musica;

    /// <summary>Toca uma música em loop nesta cena (some com a cena). Ex.: Sons.Musica("Musica/battle_theme").</summary>
    public static void Musica(string caminho, float volume = 0.55f)
    {
        var clip = Clip(caminho);
        if (clip == null) return;
        if (_musica == null)
        {
            var go = new GameObject("Musica");
            SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
            _musica = go.AddComponent<AudioSource>();
            _musica.loop = true;
            _musica.playOnAwake = false;
            _musica.spatialBlend = 0f;
            _musica.priority = 0;
        }
        if (_musica.clip == clip && _musica.isPlaying) return;
        _musica.clip = clip;
        _musica.volume = 0f;
        _musica.Play();
        Fontes.Livre().gameObject.GetComponent<Fontes>().StartCoroutine(Fade(_musica, volume, 1.2f));
    }

    /// <summary>Abaixa a música até parar.</summary>
    public static void PararMusica(float tempo = 0.8f)
    {
        if (_musica == null) return;
        var m = _musica;
        Fontes.Livre().gameObject.GetComponent<Fontes>().StartCoroutine(Fade(m, 0f, tempo, true));
    }

    private static IEnumerator Fade(AudioSource s, float alvo, float tempo, bool parar = false)
    {
        if (s == null) yield break;
        var de = s.volume;
        for (float t = 0; t < tempo && s != null; t += Time.unscaledDeltaTime)
        {
            s.volume = Mathf.Lerp(de, alvo, t / tempo);
            yield return null;
        }
        if (s == null) yield break;
        s.volume = alvo;
        if (parar) s.Stop();
    }

    // ------------------------------------------------------------ Fontes de áudio (persistentes)

    private class Fontes : MonoBehaviour
    {
        private static Fontes _instancia;
        private readonly List<AudioSource> _lista = new List<AudioSource>();
        private int _proxima;

        public static AudioSource Livre()
        {
            if (_instancia == null)
            {
                var go = new GameObject("Sons");
                go.hideFlags = HideFlags.HideInHierarchy;
                DontDestroyOnLoad(go);
                _instancia = go.AddComponent<Fontes>();
                for (var i = 0; i < 8; i++)
                {
                    var s = go.AddComponent<AudioSource>();
                    s.playOnAwake = false;
                    s.spatialBlend = 0f;
                    _instancia._lista.Add(s);
                }
            }
            var f = _instancia._lista[_instancia._proxima];
            _instancia._proxima = (_instancia._proxima + 1) % _instancia._lista.Count;
            return f;
        }
    }
}
