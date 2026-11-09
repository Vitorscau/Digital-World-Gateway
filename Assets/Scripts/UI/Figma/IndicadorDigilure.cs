using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Enquanto o Digilure está ativo: um selo roxo no topo do mapa com o tempo que falta e um anel roxo pulsando
/// em volta do jogador (os Digimon atraídos aparecem dentro dele). Criado pela HUD do mapa.
/// </summary>
public class IndicadorDigilure : MonoBehaviour
{
    public static readonly Color Roxo = new Color(0.62f, 0.25f, 0.95f);

    private RectTransform _selo;
    private TMP_Text _tempo;
    private LineRenderer _anel;
    private Transform _jogador;
    private float _proximaBusca;

    public static IndicadorDigilure Criar(Transform pai)
    {
        var go = new GameObject("IndicadorDigilure");
        go.transform.SetParent(pai, false);
        return go.AddComponent<IndicadorDigilure>();
    }

    private void Start()
    {
        var area = FigmaUI.Tela(transform, "Canvas", 90);
        _selo = FigmaUI.Ret(area, "SeloDigilure", 340f, 40f, 350f, 104f);
        FigmaUI.PainelAzul(_selo, false);
        _selo.GetComponent<Image>().color = Roxo;
        var icone = FigmaUI.Local(_selo, "Icone", 18f, 14f, 76f, 76f);
        FigmaUI.Imagem(icone, Itens.Icone(Itens.Digilure)).preserveAspect = true;
        FigmaUI.TextoLocal(_selo, 104f, 6f, 230f, 46f, "DIGILURE", 30f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left);
        _tempo = FigmaUI.TextoLocal(_selo, 104f, 48f, 230f, 50f, "", 40f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left);
        // Tocar no selo mostra quantos Digimon ele já atraiu.
        FigmaUI.BotaoEm(_selo, () =>
        {
            var n = _DigimonGOP.Instance != null ? _DigimonGOP.Instance.DigimonsDoLure : 0;
            AvisoNaTela.Mostrar(n > 0 ? $"Digilure: {n} Digimon nearby!" : "Digilure: Digimon are on their way...");
        });
        _selo.gameObject.SetActive(false);
    }

    private void Update()
    {
        var resta = Itens.DigilureRestante();
        var ativo = resta > 0;
        if (_selo != null && _selo.gameObject.activeSelf != ativo) _selo.gameObject.SetActive(ativo);
        if (ativo && _tempo != null) _tempo.text = $"{resta / 60}:{resta % 60:00}";
        AtualizarAnel(ativo);
    }

    private void AtualizarAnel(bool ativo)
    {
        if (!ativo)
        {
            if (_anel != null) _anel.enabled = false;
            return;
        }
        if (_jogador == null && Time.unscaledTime > _proximaBusca)
        {
            _proximaBusca = Time.unscaledTime + 1f;
            var c = FindFirstObjectByType<DigimonController>();
            if (c != null) _jogador = c.transform;
        }
        if (_jogador == null) return;
        if (_anel == null) _anel = CriarAnel();
        _anel.enabled = true;

        var raio = DigimonController.AlturaMundoReferencia > 0f ? DigimonController.AlturaMundoReferencia * 2.6f : 30f;
        var pulso = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2.5f);
        raio *= 1f + 0.06f * pulso;
        var centro = _jogador.position + Vector3.up * 0.3f;
        var n = _anel.positionCount;
        var giro = Time.unscaledTime * 0.4f;
        for (var i = 0; i < n; i++)
        {
            var a = giro + i * Mathf.PI * 2f / n;
            _anel.SetPosition(i, centro + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * raio);
        }
        _anel.widthMultiplier = raio * 0.05f;
        var cor = Roxo;
        cor.a = 0.45f + 0.4f * pulso;
        _anel.startColor = _anel.endColor = cor;
    }

    private LineRenderer CriarAnel()
    {
        var go = new GameObject("AnelDigilure");
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.loop = true;
        lr.positionCount = 72;
        lr.useWorldSpace = true;
        lr.alignment = LineAlignment.TransformZ;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // deitado no chão
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.material = new Material(Shader.Find("Sprites/Default"));
        return lr;
    }

    private void OnDestroy()
    {
        if (_anel != null && _anel.material != null) Destroy(_anel.material);
    }
}
