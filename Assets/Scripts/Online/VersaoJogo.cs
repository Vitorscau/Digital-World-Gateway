using System.Collections;
using System.Collections.Generic;
using Firebase.Firestore;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Aviso de versão desatualizada. Cada build tem um número (Resources/versao_build.txt, gerado pelo VersaoBuild no
/// editor). O número mais novo fica no Firestore em config/versao ("build"):
/// - quem roda uma build mais nova que a publicada atualiza o documento (a primeira vez que a build nova abre, no
///   celular ou no Play do editor, ela vira "a última");
/// - quem roda uma build mais velha recebe uma janela pedindo para atualizar o jogo na primeira vez que entra no
///   mapa na sessão (de novo só se outra build for publicada; se ele estiver no mapa, na hora). Se o documento tiver o campo "url",
///   o botão "Update" abre esse link.
/// Confere ao abrir o jogo e a cada 15 minutos.
/// </summary>
public static class VersaoJogo
{
    private const float Intervalo = 15f * 60f;
    private const string CenaMapa = "Map_Scene";

    private static int _build = -1;
    private static int _avisada;
    private static string _url;
    private static bool _conferiu;

    /// <summary>O número desta build (0 se o arquivo não existir).</summary>
    public static int Build
    {
        get
        {
            if (_build >= 0) return _build;
            _build = 0;
            var t = Resources.Load<TextAsset>("versao_build");
            if (t != null)
            {
                var texto = t.text.Trim();
                var bar = texto.IndexOf('|');
                int.TryParse(bar >= 0 ? texto.Substring(0, bar) : texto, out _build);
            }
            return _build;
        }
    }

    /// <summary>Texto curto para telas (ex.: "Build 12").</summary>
    public static string Texto => $"v{Application.version} (build {Build})";

    /// <summary>Número da build mais nova publicada (0 = ainda não leu).</summary>
    public static int Ultima { get; private set; }

    public static bool Desatualizada => Ultima > Build && Build > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        if (Build <= 0) return; // sem número (ainda não houve build): não confere
        Rede.Rodar(Vigiar());
        SceneManager.sceneLoaded += (cena, _) => { if (cena.name == CenaMapa) Rede.Rodar(AvisarNoMapa()); };
        if (NoMapa) Rede.Rodar(AvisarNoMapa());
    }

    private static bool NoMapa => SceneManager.GetActiveScene().name == CenaMapa;

    /// <summary>Ao entrar no mapa: espera a conferência (se ainda não houve) e avisa se a build estiver velha.</summary>
    private static IEnumerator AvisarNoMapa()
    {
        var limite = Time.realtimeSinceStartup + 60f;
        while (!_conferiu && Time.realtimeSinceStartup < limite) yield return new WaitForSecondsRealtime(0.5f);
        if (!Desatualizada || _avisada >= Ultima) yield break; // uma vez por sessão (de novo só se sair outra build)
        yield return new WaitForSecondsRealtime(1f); // deixa o mapa terminar de montar
        while (Dialogo.Aberto) yield return new WaitForSecondsRealtime(1f); // não atrapalha uma conversa
        if (!NoMapa || _avisada >= Ultima) yield break;
        _avisada = Ultima;
        Avisar(Ultima, _url);
    }

    private static IEnumerator Vigiar()
    {
        while (true)
        {
            while (!Rede.Online) yield return new WaitForSecondsRealtime(5f);
            yield return Conferir();
            yield return new WaitForSecondsRealtime(Intervalo);
        }
    }

    private static IEnumerator Conferir()
    {
        var doc = Rede.Banco.Collection("config").Document("versao");
        var ler = doc.GetSnapshotAsync();
        string erro = null;
        yield return Rede.Esperar(ler, e => erro = e);
        if (erro != null) yield break;
        var snap = ler.Result;
        var ultima = (int)Rede.Ler<long>(snap, "build", 0);
        var url = Rede.Ler<string>(snap, "url", null);

        if (Build > ultima)
        {
            // Esta é a build mais nova: publica para as outras saberem que existe uma versão nova.
            var dados = new Dictionary<string, object> { { "build", Build }, { "versao", Application.version }, { "quando", Rede.Agora } };
            yield return Rede.Esperar(doc.SetAsync(dados, SetOptions.MergeAll));
            Ultima = Build;
            _conferiu = true;
            yield break;
        }
        Ultima = ultima;
        _url = url;
        var primeira = !_conferiu;
        _conferiu = true;
        // Na primeira conferência quem avisa é a entrada no mapa (AvisarNoMapa). Depois, uma build publicada
        // enquanto o jogador está no mapa é avisada na hora.
        if (primeira || !Desatualizada || _avisada >= ultima || !NoMapa) yield break;
        _avisada = ultima;
        while (Dialogo.Aberto) yield return new WaitForSecondsRealtime(1f);
        if (NoMapa) Avisar(ultima, url);
    }

    private static void Avisar(int ultima, string url)
    {
        var texto = $"A new version of Digimon World Gateway is available!\n\nYour version: build {Build}\nNew version: build {ultima}\n\nPlease update the game to keep playing online with everyone.";
        if (!string.IsNullOrEmpty(url))
            Win95Shell.Pergunta("Update available", texto, "aviso", null, ("Update", () => Application.OpenURL(url)), ("Later", null));
        else
            Win95Shell.Mensagem("Update available", texto, "aviso");
        AvisoNaTela.Mostrar($"Your game is out of date (build {Build}). Update to build {ultima}!");
    }
}
