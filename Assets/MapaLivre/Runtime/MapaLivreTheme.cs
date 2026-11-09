using UnityEngine;

namespace Niantic.Lightship.Maps
{
    /// <summary>Aparência do mapa vetorial: material e largura de cada tipo de coisa.</summary>
    [CreateAssetMenu(menuName = "MapaLivre/Tema do mapa", fileName = "TemaMapa")]
    public class MapaLivreTheme : ScriptableObject
    {
        [Header("Áreas")]
        public Material Ground;
        public Material Park;
        public Material Forest;
        public Material Sand;
        public Material Water;
        public Material Special;

        [Header("Ruas")]
        public Material MajorRoad;
        public Material MinorRoad;
        public Material Path;
        public float MajorRoadWidth = 14f;
        public float MinorRoadWidth = 9f;
        public float PathWidth = 3.5f;
        public float WaterwayWidth = 5f;
        [Tooltip("Borda escura das ruas (vazio = sem borda).")]
        public Material RoadOutline;
        [Tooltip("Espessura da borda em metros, de cada lado.")]
        public float RoadOutlineWidth = 1.5f;

        [Header("Prédios")]
        public bool ShowBuildings = true;
        public Material BuildingTop;
        public Material BuildingWall;
        [Tooltip("Multiplica a altura real dos prédios (0 = prédios planos).")]
        public float BuildingHeightScale = 0.3f;
        public float BuildingMinHeight = 1.5f;
        public float BuildingMaxHeight = 12f;

        [Header("Texturas")]
        [Tooltip("De quantos em quantos metros a textura se repete.")]
        public float TextureRepeatMeters = 8f;

        [Header("Fundo")]
        public Color SkyColor = new Color(0.62f, 0.85f, 0.95f);
        [Tooltip("Névoa na cor do céu para esconder a borda do mapa.")]
        public bool UseFog = true;
        public float FogStart = 350f;
        public float FogEnd = 650f;

        // ------------------------------------------------------------ Cores (editáveis no Inspector)
        // Mexer numa cor aqui muda a cor do material correspondente (o mesmo material que o mapa usa).

        [Header("Cores do mapa (mudam os materiais acima)")]
        public Color CorChao = Color.white;
        public Color CorParque = Color.white;
        public Color CorMata = Color.white;
        public Color CorAreia = Color.white;
        public Color CorAgua = Color.white;
        public Color CorEspecial = Color.white;
        public Color CorRuaPrincipal = Color.white;
        public Color CorRua = Color.white;
        public Color CorTrilha = Color.white;
        public Color CorBordaRua = Color.white;
        public Color CorPredioTopo = Color.white;
        public Color CorPredioParede = Color.white;

        [Header("Céu (cúpula da cena do mapa)")]
        public Color CeuAlto = new Color(0.16f, 0.42f, 0.72f);
        public Color CeuMeio = new Color(0.45f, 0.72f, 0.92f);
        [Tooltip("Cor do horizonte; a névoa do mapa usa esta cor para o chão sumir no céu.")]
        public Color CeuHorizonte = new Color(0.78f, 0.9f, 0.95f);

        [Header("Padrão de circuito (chão) — ajuste em Tools/Digimon Nexus/Editor de Tema do Mapa")]
        [Tooltip("Chão desenhado como placa de circuito (a imagem é gerada pelo Editor de Tema).")]
        public bool Circuito;
        public Color CircuitoFundo = new Color(0.47f, 0.97f, 0.6f);
        [Tooltip("Cor das trilhas; a transparência (alfa) é a força das linhas.")]
        public Color CircuitoLinha = new Color(0.46f, 0.95f, 0.58f);
        [Tooltip("Espessura das trilhas (meia largura, em pixels da imagem de 1024; 0,5 a 4).")]
        public float CircuitoEspessura = 2f;
        [SerializeField, HideInInspector] private bool _circuitoLido;
        public bool CircuitoLido { get => _circuitoLido; set => _circuitoLido = value; }

        [SerializeField, HideInInspector] private bool _coresLidas;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private void OnValidate()
        {
            // Primeira vez: as cores começam iguais às dos materiais que o tema já tem.
            if (!_coresLidas)
            {
                CorChao = Ler(Ground, CorChao); CorParque = Ler(Park, CorParque); CorMata = Ler(Forest, CorMata);
                CorAreia = Ler(Sand, CorAreia); CorAgua = Ler(Water, CorAgua); CorEspecial = Ler(Special, CorEspecial);
                CorRuaPrincipal = Ler(MajorRoad, CorRuaPrincipal); CorRua = Ler(MinorRoad, CorRua); CorTrilha = Ler(Path, CorTrilha);
                CorBordaRua = Ler(RoadOutline, CorBordaRua);
                CorPredioTopo = Ler(BuildingTop, CorPredioTopo); CorPredioParede = Ler(BuildingWall, CorPredioParede);
                _coresLidas = true;
                return;
            }
            AplicarCores();
        }

        /// <summary>Passa as cores do tema para os materiais (o mapa usa esses materiais direto).</summary>
        public void AplicarCores()
        {
            Pintar(Ground, CorChao); Pintar(Park, CorParque); Pintar(Forest, CorMata); Pintar(Sand, CorAreia);
            Pintar(Water, CorAgua);
            if (Special != Ground) Pintar(Special, CorEspecial);
            Pintar(MajorRoad, CorRuaPrincipal); Pintar(MinorRoad, CorRua); Pintar(Path, CorTrilha);
            Pintar(RoadOutline, CorBordaRua); Pintar(BuildingTop, CorPredioTopo); Pintar(BuildingWall, CorPredioParede);
        }

        private static Color Ler(Material m, Color padrao)
        {
            if (m == null) return padrao;
            return m.HasProperty(BaseColor) ? m.GetColor(BaseColor) : m.color;
        }

        private static void Pintar(Material m, Color cor)
        {
            if (m == null || Ler(m, cor) == cor) return;
            if (m.HasProperty(BaseColor)) m.SetColor(BaseColor, cor);
            m.color = cor;
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(m);
#endif
        }
    }
}
