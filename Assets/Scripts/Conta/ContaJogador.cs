using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Conta do jogador: login com conta Google (Firebase Authentication) e o save na nuvem (Firestore,
/// documento jogadores/{uid} com o perfil.json inteiro). Fica viva entre as cenas.
///
/// Ao abrir o jogo (LoadingManager): se já entrou antes, a sessão do Firebase volta sozinha e o save é
/// sincronizado; se nunca escolheu, aparece a TelaLogin ("Sign in with Google" / "Play without account").
/// Sincronização: vale o save mais recente (campo salvoEm). Depois disso, cada Salvar() do perfil sobe
/// para a nuvem (com uma espera curta para juntar vários salvamentos seguidos).
///
/// Precisa do google-services.json em Assets (baixado do console do Firebase). Sem ele, o login fica
/// indisponível e o jogo segue só com o save do aparelho.
/// </summary>
public class ContaJogador : MonoBehaviour
{
    private const string ChaveSemConta = "Conta.JogarSemConta";
    private const string Colecao = "jogadores";
    private const float EsperaParaSubir = 3f;
    private const float EsperaParaTentarDeNovo = 30f;

    public enum Situacao { Iniciando, Indisponivel, Desconectado, Entrando, Conectado }

    private static ContaJogador _instancia;
    public static ContaJogador Instancia
    {
        get
        {
            if (_instancia == null)
            {
                var go = new GameObject("ContaJogador");
                DontDestroyOnLoad(go);
                _instancia = go.AddComponent<ContaJogador>();
            }
            return _instancia;
        }
    }

    public static Situacao Estado { get; private set; } = Situacao.Iniciando;
    public static string Nome { get; private set; } = "";
    public static string Email { get; private set; } = "";
    /// <summary>Último erro (para mostrar na tela de login).</summary>
    public static string UltimoErro { get; private set; } = "";
    /// <summary>O último login trocou o save do aparelho pelo da nuvem (quem entrou pelo Settings recarrega o jogo).</summary>
    public static bool SaveTrocado { get; set; }
    /// <summary>Situação do save na nuvem para mostrar em Settings ("saved at 14:02", erro...).</summary>
    public static string StatusNuvem { get; private set; } = "";
    /// <summary>Disparado quando entra, sai ou muda o estado (as telas atualizam os rótulos).</summary>
    public static event Action Mudou;

    /// <summary>O jogador escolheu jogar sem conta (não pergunta mais ao abrir o jogo).</summary>
    public static bool JogarSemConta
    {
        get => PlayerPrefs.GetInt(ChaveSemConta, 0) == 1;
        set { PlayerPrefs.SetInt(ChaveSemConta, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    private Firebase.Auth.FirebaseAuth _auth;
    private Firebase.Firestore.FirebaseFirestore _banco;

    /// <summary>Banco da nuvem (null sem conta conectada). Usado por amigos e raids.</summary>
    public static Firebase.Firestore.FirebaseFirestore Banco => Estado == Situacao.Conectado && _instancia != null ? _instancia._banco : null;

    /// <summary>Id do jogador na nuvem (null sem conta conectada).</summary>
    public static string Uid => Estado == Situacao.Conectado && _instancia != null && _instancia._auth?.CurrentUser != null ? _instancia._auth.CurrentUser.UserId : null;
    private bool _iniciado;
    private bool _sincronizado; // já leu a nuvem desde que entrou (antes disso nada sobe)
    private float _subirEm = -1f;
    private Action<bool> _aoTerminarLogin;

    private void Awake()
    {
        if (_instancia != null && _instancia != this) { Destroy(gameObject); return; }
        _instancia = this;
        gameObject.name = "ContaJogador"; // o plugin Android responde para este nome
        PerfilJogador.Salvou += AoSalvarPerfil;
    }

    private void OnDestroy()
    {
        if (_instancia == this) PerfilJogador.Salvou -= AoSalvarPerfil;
    }

    // ------------------------------------------------------------ Início

    /// <summary>
    /// Chamado na tela de carregamento, antes de abrir a primeira cena: liga o Firebase, recupera a sessão e
    /// sincroniza o save; se o jogador ainda não escolheu, mostra a tela de login e espera a escolha.
    /// </summary>
    public static IEnumerator AntesDeEntrar()
    {
        yield return Instancia.Iniciar();
        if (Estado == Situacao.Conectado)
        {
            yield return Instancia.Sincronizar();
            yield break;
        }
        // Firebase indisponível neste aparelho: segue sem conta para não travar o jogo.
        if (Estado == Situacao.Indisponivel) yield break;
#if UNITY_EDITOR
        yield break; // no editor o login Google não funciona (só no Android): testa sem conta
#endif
        // Só com conta Google: tela de login até entrar (quem antes escolheu "sem conta" também precisa entrar).
        var tela = TelaFigma.Abrir<TelaLogin>();
        while (tela != null) yield return null;
    }

    /// <summary>Liga o Firebase e recupera a sessão (uma vez só; as próximas chamadas não fazem nada).</summary>
    public IEnumerator Iniciar()
    {
        if (_iniciado) yield break;
        _iniciado = true;
        Estado = Situacao.Iniciando;
        var verificar = Firebase.FirebaseApp.CheckAndFixDependenciesAsync();
        yield return EsperarTarefa(verificar, 12f);
        if (!verificar.IsCompleted || verificar.IsFaulted || verificar.Result != Firebase.DependencyStatus.Available)
        {
            Indisponivel("Firebase indisponível: " + (verificar.IsCompleted && !verificar.IsFaulted ? verificar.Result.ToString() : "sem resposta"));
            yield break;
        }
        try
        {
            _auth = Firebase.Auth.FirebaseAuth.DefaultInstance;
            _banco = Firebase.Firestore.FirebaseFirestore.DefaultInstance;
        }
        catch (Exception e)
        {
            Indisponivel("Firebase sem configuração (falta o google-services.json?): " + e.Message);
            yield break;
        }
        // A sessão de quem já entrou volta sozinha.
        if (_auth.CurrentUser != null) Conectou(_auth.CurrentUser);
        else MudarEstado(Situacao.Desconectado);
    }

    private void Indisponivel(string motivo)
    {
        Debug.LogWarning("[Conta] " + motivo);
        UltimoErro = motivo;
        MudarEstado(Situacao.Indisponivel);
    }

    // ------------------------------------------------------------ Login

    /// <summary>Abre a escolha de conta Google (só no celular Android). <paramref name="fim"/> recebe se entrou.</summary>
    public void EntrarComGoogle(Action<bool> fim = null)
    {
        if (Estado == Situacao.Indisponivel || _auth == null) { UltimoErro = "Login unavailable."; fim?.Invoke(false); return; }
        if (Estado == Situacao.Entrando) return;
        _aoTerminarLogin = fim;
        UltimoErro = "";
        MudarEstado(Situacao.Entrando);
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var atividade = unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var login = new AndroidJavaClass("com.digimongateway.login.LoginGoogle"))
                login.CallStatic("entrar", atividade, gameObject.name, "");
        }
        catch (Exception e)
        {
            AoFalharGoogle("plugin: " + e.Message);
        }
#else
        AoFalharGoogle("Google sign-in only works on the Android phone.");
#endif
    }

    /// <summary>Resposta do plugin Android: o ID token da conta Google escolhida.</summary>
    public void AoEntrarGoogle(string idToken) => StartCoroutine(EntrarNoFirebase(idToken));

    /// <summary>Resposta do plugin Android quando não deu ("cancelado" = fechou a janela).</summary>
    public void AoFalharGoogle(string motivo)
    {
        UltimoErro = motivo == "cancelado" ? "" : motivo == "sem_cliente_web"
            ? "Google sign-in is not enabled in Firebase (no web client id)."
            : motivo;
        if (!string.IsNullOrEmpty(UltimoErro)) Debug.LogWarning("[Conta] Login Google: " + motivo);
        MudarEstado(Situacao.Desconectado);
        Terminar(false);
    }

    private IEnumerator EntrarNoFirebase(string idToken)
    {
        var credencial = Firebase.Auth.GoogleAuthProvider.GetCredential(idToken, null);
        var entrar = _auth.SignInWithCredentialAsync(credencial);
        yield return EsperarTarefa(entrar, 30f);
        if (!entrar.IsCompleted || entrar.IsFaulted || entrar.IsCanceled || _auth.CurrentUser == null)
        {
            var erro = entrar.Exception != null ? entrar.Exception.GetBaseException().Message : "sem resposta";
            AoFalharGoogle("Firebase: " + erro);
            yield break;
        }
        Conectou(_auth.CurrentUser);
        JogarSemConta = false;
        yield return Sincronizar();
        Terminar(true);
    }

    private void Terminar(bool entrou)
    {
        var fim = _aoTerminarLogin;
        _aoTerminarLogin = null;
        fim?.Invoke(entrou);
    }

    private void Conectou(Firebase.Auth.FirebaseUser usuario)
    {
        Nome = usuario.DisplayName ?? "";
        Email = usuario.Email ?? "";
        UltimoErro = "";
        MudarEstado(Situacao.Conectado);
    }

    /// <summary>Sai da conta (o save continua no aparelho; para de subir para a nuvem).</summary>
    public void Sair()
    {
        if (_auth != null) _auth.SignOut();
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var atividade = unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var login = new AndroidJavaClass("com.digimongateway.login.LoginGoogle"))
                login.CallStatic("sair", atividade);
        }
        catch (Exception e) { Debug.LogWarning("[Conta] Sair: " + e.Message); }
#endif
        Nome = Email = "";
        _subirEm = -1f;
        _sincronizado = false;
        StatusNuvem = "";
        MudarEstado(_auth != null ? Situacao.Desconectado : Situacao.Indisponivel);
    }

    private static void MudarEstado(Situacao s)
    {
        Estado = s;
        Mudou?.Invoke();
    }

    // ------------------------------------------------------------ Save na nuvem

    private Firebase.Firestore.DocumentReference Documento =>
        _banco != null && _auth != null && _auth.CurrentUser != null ? _banco.Collection(Colecao).Document(_auth.CurrentUser.UserId) : null;

    /// <summary>
    /// Compara o save do aparelho com o da nuvem e fica com o mais recente: se a nuvem for mais nova (ou o
    /// aparelho ainda for um jogo novo), troca o perfil local; senão, sobe o local.
    /// </summary>
    public IEnumerator Sincronizar() => Sincronizar(false);

    /// <param name="recarregar">Se trocar o save no meio do jogo (nova tentativa depois de falhar), recarrega a cena.</param>
    private IEnumerator Sincronizar(bool recarregar)
    {
        var doc = Documento;
        if (doc == null) yield break;
        var ler = doc.GetSnapshotAsync(Firebase.Firestore.Source.Server);
        yield return EsperarTarefa(ler, 15f);
        if (!ler.IsCompleted || ler.IsFaulted || ler.IsCanceled)
        {
            // Sem ler a nuvem, nada sobe (senão um jogo novo apagaria o save bom). Tenta de novo daqui a pouco.
            var erro = ler.Exception != null ? ler.Exception.GetBaseException().Message : "no response";
            Debug.LogWarning("[Conta] Não consegui ler o save da nuvem: " + erro);
            MudarNuvem("Cloud save: couldn't connect (" + Curto(erro) + "). Retrying...");
            _subirEm = Time.unscaledTime + EsperaParaTentarDeNovo;
            yield break;
        }
        _sincronizado = true;
        var local = PerfilJogador.Atual;
        var foto = ler.Result;
        string jsonNuvem = null;
        long salvoNuvem = 0;
        if (foto.Exists)
        {
            foto.TryGetValue("perfil", out jsonNuvem);
            foto.TryGetValue("salvoEm", out salvoNuvem);
        }
        var nuvemMaisNova = !string.IsNullOrEmpty(jsonNuvem) && (salvoNuvem > local.salvoEm || !local.inicioFeito);
        if (nuvemMaisNova)
        {
            if (PerfilJogador.SubstituirPorJson(jsonNuvem))
            {
                SaveTrocado = true;
                MudarNuvem("Cloud save: progress loaded from the cloud.");
                Debug.Log("[Conta] Save da nuvem carregado.");
                if (recarregar) { SaveTrocado = false; TelaCarregamento.Ir(Cenas.Inicio); }
            }
        }
        else yield return Subir();
    }

    private void AoSalvarPerfil(PerfilJogador p)
    {
        if (Estado == Situacao.Conectado) _subirEm = Time.unscaledTime + EsperaParaSubir;
    }

    private void Update()
    {
        if (_subirEm > 0f && Time.unscaledTime >= _subirEm)
        {
            _subirEm = -1f;
            StartCoroutine(_sincronizado ? Subir() : Sincronizar(true));
        }
    }

    private void OnApplicationPause(bool pausado)
    {
        // Saindo do app com um salvamento pendente: sobe já (só depois de ter lido a nuvem).
        if (pausado && _subirEm > 0f && _sincronizado) { _subirEm = -1f; StartCoroutine(Subir()); }
    }

    private IEnumerator Subir()
    {
        var doc = Documento;
        if (doc == null || !_sincronizado) yield break;
        var p = PerfilJogador.Atual;
        var dados = new Dictionary<string, object>
        {
            { "perfil", PerfilJogador.JsonAtual },
            { "salvoEm", p.salvoEm },
            { "nome", p.nome },
            { "nivel", p.nivel },
            { "atualizado", Firebase.Firestore.FieldValue.ServerTimestamp },
        };
        var gravar = doc.SetAsync(dados);
        yield return EsperarTarefa(gravar, 20f);
        if (!gravar.IsCompleted || gravar.IsFaulted || gravar.IsCanceled)
        {
            var erro = gravar.Exception != null ? gravar.Exception.GetBaseException().Message : "no response";
            Debug.LogWarning("[Conta] Não consegui salvar na nuvem: " + erro);
            MudarNuvem("Cloud save failed (" + Curto(erro) + "). Retrying...");
            _subirEm = Time.unscaledTime + EsperaParaTentarDeNovo;
            yield break;
        }
        MudarNuvem("Cloud save: saved at " + DateTime.Now.ToString("HH:mm") + ".");
    }

    private static void MudarNuvem(string texto)
    {
        StatusNuvem = texto;
        Mudou?.Invoke();
    }

    private static string Curto(string erro) => string.IsNullOrEmpty(erro) ? "" : erro.Length > 90 ? erro.Substring(0, 90) + "..." : erro;

    private static IEnumerator EsperarTarefa(Task tarefa, float limite)
    {
        var fim = Time.realtimeSinceStartup + limite;
        while (!tarefa.IsCompleted && Time.realtimeSinceStartup < fim) yield return null;
    }
}
