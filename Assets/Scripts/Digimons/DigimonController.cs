using UnityEngine;
using Niantic.Lightship.Maps.SampleAssets.Player;

public class DigimonController : MonoBehaviour
{
    [SerializeField]
    private DigimonBase digimon;

    private Animator animator;

    [SerializeField]
    private Transform spawnPoint;

    [Tooltip("Usa o parceiro salvo no perfil do jogador (em vez do Digimon fixo acima).")]
    [SerializeField]
    private bool usarParceiroDoPerfil = true;

    private void Start()
    {
        animator = GetComponent<Animator>();

        if (usarParceiroDoPerfil)
        {
            var ficha = PerfilJogador.Atual.Parceiro?.Ficha;
            if (ficha != null) digimon = ficha;
        }

        if (digimon != null)
        {
            SetDigimonController();
        }
    }
    public DigimonBase GetDigimon()
    {
        return digimon;
    }
    [Tooltip("Altura no mapa de um Digimon de tamanho de referência da régua (tamanho 1). Os outros ficam proporcionais ao tamanho da régua de tamanhos.")]
    [SerializeField]
    private float alturaNoMapa = 14f;

    private GameObject instanciaAtual;
    private bool iniciado;

    private void SetDigimonController()
    {
        iniciado = true;
        if (instanciaAtual != null) Destroy(instanciaAtual); // troca de parceiro

        if (digimon.Prefab != null)
        {
            // Instanciar o GameObject do DigimonBase
            GameObject digimonInstance = Instantiate(digimon.Prefab, spawnPoint.position, spawnPoint.rotation);
            instanciaAtual = digimonInstance;

            // Scripts de mapa/batalha que vêm em alguns prefabs não servem para o parceiro.
            foreach (var c in digimonInstance.GetComponents<CriaturaArena>()) Destroy(c);
            foreach (var c in digimonInstance.GetComponents<DigimonMapa>()) Destroy(c);
            foreach (var c in digimonInstance.GetComponents<WildDigimon>()) Destroy(c);

            // Tornar o DigimonInstance um filho do DigimonController
            digimonInstance.transform.parent = transform;
            digimonInstance.transform.localScale = Vector3.one;
            AjustarAltura(digimonInstance);

            // Obtém o Animator do GameObject instanciado
            Animator digimonAnimator = digimonInstance.GetComponentInChildren<Animator>();

            // Verifica se o GameObject instanciado possui um Animator
            if (digimonAnimator != null)
            {
                // Configurar o Animator do GameObject instanciado
                if (digimon.Animator != null)
                    digimonAnimator.runtimeAnimatorController = digimon.Animator.runtimeAnimatorController;
                digimonAnimator.enabled = true;

                // Acessar o componente PlayerModel no mesmo GameObject
                PlayerModel playerModel = GetComponent<PlayerModel>();
                if (playerModel == null) playerModel = FindFirstObjectByType<PlayerModel>();

                 //Verificar se o componente PlayerModel foi encontrado
                if (playerModel != null)
                {
                    // Atribuir o Animator do GameObject instanciado ao parâmetro _animator no PlayerModel
                    playerModel.SetAnimator(digimonAnimator);
                }
                else
                {
                    Debug.LogWarning("O componente PlayerModel não foi encontrado.");
                }
            }
            else
            {
                Debug.LogWarning("O GameObject instanciado não possui um Animator.");
            }
        }
        else
        {
            Debug.LogWarning("DigimonBase não possui um Prefab associado.");
        }
    }

    public void SetDigimon(DigimonBase newDigimon)
    {
        digimon = newDigimon;

        if (iniciado && digimon != null)
        {
            SetDigimonController();
        }
    }

    /// <summary>
    /// Altura no mundo de um Digimon de tamanho 1 da régua. Os selvagens usam a mesma
    /// medida, para ficarem do mesmo tamanho que o parceiro da mesma espécie. 0 = ainda sem parceiro no mapa.
    /// </summary>
    public static float AlturaMundoReferencia
    {
        get
        {
            // Os selvagens podem nascer antes do parceiro: lê direto do controlador da cena.
            if (_alturaReferencia <= 0f)
            {
                var c = FindFirstObjectByType<DigimonController>();
                if (c != null) _alturaReferencia = c.alturaNoMapa;
            }
            return _alturaReferencia;
        }
        private set => _alturaReferencia = value;
    }
    private static float _alturaReferencia;

    /// <summary>Deixa o modelo com a altura definida, com os pés no ponto de spawn.</summary>
    private void AjustarAltura(GameObject go)
    {
        CorDificuldade.PrepararMapa(go); // anel por cima das construções, o parceiro por cima do anel
        if (alturaNoMapa <= 0f) return;
        AlturaMundoReferencia = alturaNoMapa; // (h abaixo é medido no mundo: a altura final também é no mundo)
        DigimonVisual.AjustarRipple(go, digimon);
        var h = DigimonVisual.Altura(go);
        if (h <= 0.0001f) return;
        // O tamanho vem só da régua de tamanhos (altura do modelo x Ajuste), sem diferença por estágio.
        go.transform.localScale *= AlturaMundoReferencia * DigimonVisual.TamanhoRegua(digimon) / h;
    }

    /// <summary>Deixa um Digimon do mapa (selvagem) do tamanho da régua, na mesma medida do parceiro.</summary>
    public static void AjustarAlturaSelvagem(GameObject go, DigimonBase ficha)
    {
        if (go == null || AlturaMundoReferencia <= 0f) return;
        DigimonVisual.AjustarRipple(go, ficha);
        var h = DigimonVisual.Altura(go);
        if (h <= 0.0001f) return;
        go.transform.localScale *= AlturaMundoReferencia * DigimonVisual.TamanhoRegua(ficha) / h;
    }
}
