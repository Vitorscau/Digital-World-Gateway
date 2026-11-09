using System.Collections;
using Niantic.Lightship.Maps.Core.Coordinates;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace Niantic.Lightship.Maps.SampleAssets.Player
{
    /// <summary>
    /// Move o jogador pelo mapa usando o GPS do celular.
    /// No Editor (ou sem GPS), anda com WASD / setas, relativo à câmera.
    /// O jogador fica parado na origem; quem anda é o mapa (o centro do mapa segue o jogador).
    /// </summary>
    public class PlayerLocationController : MonoBehaviour
    {
        [SerializeField] private LightshipMapView _lightshipMapView;
        [Tooltip("Velocidade no Editor, em metros por segundo.")]
        [SerializeField] private float _editorMovementSpeed = 60f;
        [SerializeField] private Camera _camera;
        [SerializeField] private PlayerModel _model;

        [Header("GPS")]
        [SerializeField] private float _gpsAccuracyMeters = 5f;
        [SerializeField] private float _gpsUpdateDistanceMeters = 1f;
        [Tooltip("Acima dessa distância o jogador 'teleporta' em vez de andar até o ponto.")]
        [SerializeField] private float _teleportDistanceMeters = 300f;
        [SerializeField] private float _turnSpeed = 10f;

        private LatLng? _gpsTarget;
        private bool _gpsRunning;

        // Direção do Digimon: andando = para onde anda; parado = para onde o celular aponta.
        private const float VelocidadeAndando = 0.4f; // m/s
        private const float TempoAposParar = 0.6f;    // s
        private const float TremidoGps = 1.5f;        // m
        private Vector3 _direcaoAndando;
        private float _ultimoPasso = -999f;

        public bool IsGpsActive => _gpsRunning;

        private void Start()
        {
            DirecaoCelular.Ligar();
            if (_lightshipMapView == null) _lightshipMapView = FindFirstObjectByType<LightshipMapView>();
            if (_camera == null) _camera = Camera.main;
            if (_model == null) _model = GetComponentInChildren<PlayerModel>();
            if (!Application.isEditor) StartCoroutine(StartGps());
        }

        private IEnumerator StartGps()
        {
#if UNITY_ANDROID
            if (!Permission.HasUserAuthorizedPermission(Permission.FineLocation))
            {
                Permission.RequestUserPermission(Permission.FineLocation);
                var wait = 0f;
                while (!Permission.HasUserAuthorizedPermission(Permission.FineLocation) && wait < 20f)
                {
                    wait += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
#endif
            if (!Input.location.isEnabledByUser)
            {
                Debug.LogWarning("[MapaLivre] Localização desligada pelo usuário; usando o local padrão.");
                yield break;
            }

            Input.location.Start(_gpsAccuracyMeters, _gpsUpdateDistanceMeters);
            var timeout = 20f;
            while (Input.location.status == LocationServiceStatus.Initializing && timeout > 0)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            if (Input.location.status != LocationServiceStatus.Running)
            {
                Debug.LogWarning($"[MapaLivre] GPS indisponível ({Input.location.status}).");
                yield break;
            }

            _gpsRunning = true;
            var first = Input.location.lastData;
            _lightshipMapView.SetMapCenter(new LatLng(first.latitude, first.longitude));
        }

        private void OnDestroy()
        {
            if (_gpsRunning) Input.location.Stop();
        }

        private void Update()
        {
            if (_lightshipMapView == null) return;

            var move = Vector3.zero;
            var distanciaGps = 0f; // metros até o último ponto do GPS

            if (_gpsRunning)
            {
                var d = Input.location.lastData;
                _gpsTarget = new LatLng(d.latitude, d.longitude);
            }

            if (_gpsTarget.HasValue)
            {
                // Anda suavemente até a última posição do GPS.
                var target = _lightshipMapView.LatLngToScene(_gpsTarget.Value) - _lightshipMapView.SceneOrigin;
                target.y = 0f;
                var meters = target.magnitude / Mathf.Max(0.0001f, _lightshipMapView.UnitsPerMeter);
                distanciaGps = meters;
                if (meters > _teleportDistanceMeters)
                {
                    _lightshipMapView.SetMapCenter(_gpsTarget.Value);
                }
                else if (meters > 0.05f)
                {
                    var speed = Mathf.Max(1.5f, meters * 1.5f) * _lightshipMapView.UnitsPerMeter;
                    move = Vector3.ClampMagnitude(target, speed * Time.deltaTime);
                }
            }

            if (!_gpsRunning)
            {
                var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
                if (input.sqrMagnitude > 0.01f)
                {
                    _gpsTarget = null;
                    var basis = _camera != null ? _camera.transform : transform;
                    var fwd = Vector3.ProjectOnPlane(basis.forward, Vector3.up).normalized;
                    if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(basis.up, Vector3.up).normalized;
                    var right = Vector3.Cross(Vector3.up, fwd);
                    move = (fwd * input.z + right * input.x).normalized *
                           (_editorMovementSpeed * _lightshipMapView.UnitsPerMeter * Time.deltaTime);
                }
            }

            var moving = move.sqrMagnitude > 1e-8f;
            if (moving) _lightshipMapView.OffsetMapCenter(move);
            // Andando: o Digimon olha para onde anda. Parado: olha para onde o celular aponta (bússola).
            // Só conta como andando acima de uma velocidade mínima (o GPS treme alguns centímetros parado),
            // e a direção da caminhada vale mais um pouquinho depois de parar (não vira a cada passo).
            var metrosPorSeg = moving ? move.magnitude / Mathf.Max(Time.deltaTime, 1e-4f) / Mathf.Max(0.0001f, _lightshipMapView.UnitsPerMeter) : 0f;
            // Com GPS, pulinhos de poucos metros são o sinal tremendo (parado), não caminhada.
            if (metrosPorSeg > VelocidadeAndando && (!_gpsRunning || distanciaGps > TremidoGps))
            {
                _direcaoAndando = new Vector3(move.x, 0f, move.z);
                _ultimoPasso = Time.time;
            }
            Quaternion? paraOnde = null;
            if (Time.time - _ultimoPasso < TempoAposParar && _direcaoAndando.sqrMagnitude > 1e-10f)
                paraOnde = Quaternion.LookRotation(_direcaoAndando);
            else if (DirecaoCelular.Disponivel)
                paraOnde = Quaternion.Euler(0f, DirecaoCelular.Graus, 0f);
            if (paraOnde.HasValue)
                transform.rotation = Quaternion.Slerp(transform.rotation, paraOnde.Value, 1f - Mathf.Exp(-_turnSpeed * Time.deltaTime));

            if (_model != null)
                _model.UpdatePlayerState(moving, moving ? move.magnitude / Mathf.Max(Time.deltaTime, 1e-4f) : 0f);
        }
    }
}
