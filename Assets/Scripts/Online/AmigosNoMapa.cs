using System.Collections;
using System.Collections.Generic;
using Firebase.Firestore;
using Niantic.Lightship.Maps;
using Niantic.Lightship.Maps.Core.Coordinates;
using TMPro;
using UnityEngine;

/// <summary>
/// Amigos no mapa: com o mapa aberto, o jogo publica a posição do Tamer e o parceiro dele em posicoes/{uid}
/// (pelas regras do Firestore, só amigos leem). Os amigos que estão perto (até <see cref="RaioMetros"/> m) aparecem
/// no mapa com o parceiro deles e o nome em cima.
/// - Anel azul: o amigo está com o jogo aberto agora.
/// - Anel cinza: fechou o jogo há pouco (fica na última posição por até <see cref="VisivelSegundos"/> s).
/// Criado pela HUD do mapa (HUDParceiro).
/// </summary>
public class AmigosNoMapa : MonoBehaviour
{
    private const float RaioMetros = 500f;
    private const float IntervaloPublicar = 15f, IntervaloBuscar = 15f;
    /// <summary>Atualizou há menos disto (s) e está com o jogo aberto: online (anel azul).</summary>
    private const long OnlineSegundos = 60;
    /// <summary>Some do mapa depois disto (s) sem atualizar.</summary>
    private const long VisivelSegundos = 2 * 3600;

    private static readonly Color Azul = new Color(0.25f, 0.6f, 1f);
    private static readonly Color Cinza = new Color(0.62f, 0.64f, 0.7f);

    private class Amigo
    {
        public string Uid, Nome, Especie;
        public LatLng Local;
        public long Em;
        public bool Aberto;
        public GameObject Modelo;
        public string EspecieDoModelo;
        public bool OnlineDoModelo;
        public TextMeshPro Rotulo;
        public float AlturaModelo;
        public Animator Animador;
        public bool TemIsMoving;

        public bool Online => Aberto && Rede.Agora - Em < OnlineSegundos;
    }

    private readonly Dictionary<string, Amigo> _amigos = new Dictionary<string, Amigo>();
    private LightshipMapView _mapa;
    private float _proximaPublicacao = 2f, _proximaBusca = 4f;
    private bool _buscando;

    private static CollectionReference Posicoes => Rede.Banco.Collection("posicoes");

    private void Update()
    {
        if (!Rede.Online) { LimparTodos(); return; }
        if (_mapa == null) _mapa = FindFirstObjectByType<LightshipMapView>();
        if (_mapa == null) return;
        var agora = Time.unscaledTime;
        if (agora > _proximaPublicacao)
        {
            _proximaPublicacao = agora + IntervaloPublicar;
            Publicar(true);
        }
        if (agora > _proximaBusca && !_buscando)
        {
            _proximaBusca = agora + IntervaloBuscar;
            Rede.Rodar(Buscar());
        }
        foreach (var a in _amigos.Values) Posicionar(a);
    }

    // ------------------------------------------------------------ Minha posição

    /// <summary>Publica onde estou (e se estou com o jogo aberto).</summary>
    private void Publicar(bool aberto)
    {
        if (!Rede.Online || _mapa == null) return;
        var c = _mapa.MapCenter;
        var p = PerfilJogador.Atual;
        Posicoes.Document(Rede.Uid).SetAsync(new Dictionary<string, object>
        {
            { "lat", System.Math.Round(c.Latitude, 5) }, { "lng", System.Math.Round(c.Longitude, 5) },
            { "especie", p.Parceiro?.especie ?? "" }, { "nome", p.nome }, { "em", Rede.Agora }, { "aberto", aberto },
        });
    }

    private void OnApplicationPause(bool pausado)
    {
        // Saiu do jogo: os amigos veem o anel cinza; voltou: azul de novo na hora.
        if (pausado) Publicar(false);
        else _proximaPublicacao = 0f;
    }

    private void OnDestroy()
    {
        Publicar(false); // saiu do mapa
        LimparTodos();
    }

    // ------------------------------------------------------------ Amigos

    private IEnumerator Buscar()
    {
        _buscando = true;
        var lista = Rede.Banco.Collection("publico").Document(Rede.Uid).Collection("amigos").GetSnapshotAsync();
        yield return Rede.Esperar(lista, null, 8f);
        if (!lista.IsCompleted || lista.IsFaulted) { _buscando = false; yield break; }

        var vistos = new HashSet<string>();
        foreach (var d in lista.Result.Documents)
        {
            var uid = d.Id;
            var pos = Posicoes.Document(uid).GetSnapshotAsync();
            yield return Rede.Esperar(pos, null, 6f);
            if (!pos.IsCompleted || pos.IsFaulted || !pos.Result.Exists) continue;
            var s = pos.Result;
            var em = Rede.Ler(s, "em", 0L);
            if (Rede.Agora - em > VisivelSegundos) continue;
            if (!_amigos.TryGetValue(uid, out var a)) _amigos[uid] = a = new Amigo { Uid = uid };
            a.Nome = Rede.Ler(s, "nome", Rede.Ler(d, "nome", "Tamer"));
            a.Especie = Rede.Ler(s, "especie", "");
            a.Local = new LatLng(Rede.Ler(s, "lat", 0.0), Rede.Ler(s, "lng", 0.0));
            a.Em = em;
            a.Aberto = Rede.Ler(s, "aberto", false);
            vistos.Add(uid);
        }
        // Quem não é mais amigo ou sumiu há muito tempo sai do mapa.
        foreach (var uid in new List<string>(_amigos.Keys))
            if (!vistos.Contains(uid)) { Esconder(_amigos[uid]); _amigos.Remove(uid); }
        _buscando = false;
    }

    // ------------------------------------------------------------ No mapa

    private void Posicionar(Amigo a)
    {
        var perto = LightshipMapView.DistanceMeters(_mapa.MapCenter, a.Local) <= RaioMetros && Rede.Agora - a.Em <= VisivelSegundos;
        var ficha = perto ? CatalogoDigimon.Buscar(a.Especie) : null;
        if (ficha == null || ficha.Prefab == null) { Esconder(a); return; }

        if (a.Modelo == null || a.EspecieDoModelo != a.Especie) Criar(a, ficha);
        if (a.Modelo == null) return;
        if (a.OnlineDoModelo != a.Online)
        {
            a.OnlineDoModelo = a.Online;
            CorDificuldade.PrepararMapa(a.Modelo, a.Online ? Azul : Cinza);
        }

        // Anda até a posição nova (as posições chegam a cada 15 s): vira para onde vai e usa a animação de andar.
        var alvo = _mapa.LatLngToScene(a.Local);
        var t = a.Modelo.transform;
        var falta = alvo - t.position;
        falta.y = 0f;
        var andando = falta.magnitude > 0.5f;
        if (andando)
        {
            t.position = Vector3.MoveTowards(t.position, new Vector3(alvo.x, t.position.y, alvo.z), Mathf.Max(3f, falta.magnitude * 0.6f) * Time.deltaTime);
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(falta.normalized), 8f * Time.deltaTime);
        }
        if (a.Animador != null && a.TemIsMoving) a.Animador.SetBool("isMoving", andando);

        // Nome em cima, virado para a câmera.
        if (a.Rotulo != null && Camera.main != null)
        {
            a.Rotulo.transform.position = t.position + Vector3.up * a.AlturaModelo * 1.25f;
            a.Rotulo.transform.rotation = Camera.main.transform.rotation;
            var nome = a.Online ? a.Nome : a.Nome + " (away)";
            if (a.Rotulo.text != nome) a.Rotulo.text = nome;
            a.Rotulo.color = a.Online ? Azul : Cinza;
        }
    }

    private void Criar(Amigo a, DigimonBase ficha)
    {
        Esconder(a);
        var go = Instantiate(ficha.Prefab);
        go.name = $"Amigo_{a.Nome}_{ficha.name}";
        // Só visual: sem encontro, sem física, sem IA.
        foreach (var c in go.GetComponents<WildDigimon>()) Destroy(c);
        foreach (var c in go.GetComponents<DigimonMapa>()) Destroy(c);
        foreach (var c in go.GetComponents<MapDigimon>()) Destroy(c);
        foreach (var c in go.GetComponents<CriaturaArena>()) Destroy(c);
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        foreach (var col in go.GetComponentsInChildren<Collider>()) col.enabled = false;
        var anim = go.GetComponentInChildren<Animator>();
        if (anim != null && anim.runtimeAnimatorController == null && ficha.Animator != null)
            anim.runtimeAnimatorController = ficha.Animator.runtimeAnimatorController;
        a.Animador = anim;
        a.TemIsMoving = false;
        if (anim != null && anim.runtimeAnimatorController != null)
            foreach (var p in anim.parameters) if (p.name == "isMoving") a.TemIsMoving = true;

        // Mesmo tamanho dos Digimon do mapa (régua de tamanhos).
        if (DigimonController.AlturaMundoReferencia > 0f) DigimonController.AjustarAlturaSelvagem(go, ficha);
        else { go.transform.localScale *= DigimonVisual.Ajuste(ficha); DigimonVisual.AjustarRipple(go, ficha); }
        var alvo = _mapa.LatLngToScene(a.Local);
        go.transform.position = alvo;
        a.AlturaModelo = Mathf.Max(1f, DigimonVisual.Altura(go));

        CorDificuldade.PrepararMapa(go, a.Online ? Azul : Cinza);
        a.OnlineDoModelo = a.Online;

        var rotulo = new GameObject("NomeAmigo").AddComponent<TextMeshPro>();
        rotulo.alignment = TextAlignmentOptions.Center;
        rotulo.fontStyle = FontStyles.Bold;
        rotulo.fontSize = Mathf.Clamp(a.AlturaModelo * 0.9f, 6f, 40f);
        rotulo.outlineWidth = 0.25f;
        rotulo.outlineColor = new Color32(0, 0, 0, 220);
        rotulo.rectTransform.sizeDelta = new Vector2(a.AlturaModelo * 8f, a.AlturaModelo * 1.5f);
        rotulo.textWrappingMode = TextWrappingModes.NoWrap;
        a.Rotulo = rotulo;

        a.Modelo = go;
        a.EspecieDoModelo = a.Especie;
    }

    private static void Esconder(Amigo a)
    {
        if (a.Modelo != null) Destroy(a.Modelo);
        if (a.Rotulo != null) Destroy(a.Rotulo.gameObject);
        a.Modelo = null;
        a.Rotulo = null;
        a.EspecieDoModelo = null;
    }

    private void LimparTodos()
    {
        foreach (var a in _amigos.Values) Esconder(a);
        _amigos.Clear();
    }
}
