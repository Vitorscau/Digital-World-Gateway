using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sprites pixel art dos Digimon, em quadros de 16x16 ou maiores (0 e 1 = parado respirando, 2 = feliz).
/// 1º: Resources/Digimons/SpritesVPet (biblioteca de V-Pet colorida: folha 48x64 com 12 quadros, ou só o parado);
/// 2º: Resources/Digimons/SpritesDW (ícones do Digimon World 1: tira com 4 quadros).
/// Espécie sem sprite: quem chama usa o retrato 3D.
/// </summary>
public static class SpritesDigimon
{
    public const string PastaVPet = "Digimons/SpritesVPet";
    public const string PastaDW = "Digimons/SpritesDW";
    public const int Quadro = 16;

    private static readonly Dictionary<string, Sprite[]> _cache = new Dictionary<string, Sprite[]>();

    /// <summary>Os quadros da espécie (da esquerda para a direita, de cima para baixo), ou null se ela não tiver sprite.</summary>
    public static Sprite[] Quadros(DigimonBase ficha)
    {
        if (ficha == null) return null;
        var chave = CatalogoDigimon.Normalizar(ficha.name);
        if (_cache.TryGetValue(chave, out var q)) return q;
        var tex = Resources.Load<Texture2D>(PastaVPet + "/" + chave);
        if (tex == null) tex = Resources.Load<Texture2D>(PastaDW + "/" + chave);
        q = tex != null ? Fatiar(tex, ficha.name) : null;
        _cache[chave] = q;
        return q;
    }

    /// <summary>
    /// Corta a folha em quadros de 16x16, linha por linha a partir de cima. Uma tira de até 4 quadros quadrados
    /// maiores (largura = N x altura, ex.: 96x32) usa a altura como tamanho do quadro: sprites com mais detalhe.
    /// </summary>
    private static Sprite[] Fatiar(Texture2D tex, string nome)
    {
        tex.filterMode = FilterMode.Point;
        var q = tex.height > Quadro && tex.width % tex.height == 0 && tex.width / tex.height <= 4 ? tex.height : Quadro;
        var colunas = Mathf.Max(1, tex.width / q);
        var linhas = Mathf.Max(1, tex.height / q);
        var lista = new List<Sprite>();
        for (var l = 0; l < linhas; l++)
        for (var c = 0; c < colunas; c++)
        {
            var r = new Rect(c * q, tex.height - (l + 1) * q, q, q);
            var s = Sprite.Create(tex, r, new Vector2(0.5f, 0f), q);
            s.name = nome + "_" + lista.Count;
            lista.Add(s);
        }
        return lista.ToArray();
    }

    public static bool Tem(DigimonBase ficha) => Quadros(ficha) != null;

    /// <summary>Esquece as sprites carregadas (depois de gerar de novo no Editor).</summary>
    public static void LimparCache() => _cache.Clear();

    /// <summary>
    /// Põe a sprite animada da espécie numa Image. Retorna false (e não faz nada) se a espécie não tiver sprite.
    /// </summary>
    public static bool Mostrar(Image img, DigimonBase ficha)
    {
        var q = Quadros(ficha);
        var anim = img.GetComponent<AnimarSpriteUI>();
        if (q == null)
        {
            if (anim != null) anim.enabled = false;
            return false;
        }
        if (anim == null) anim = img.gameObject.AddComponent<AnimarSpriteUI>();
        anim.enabled = true;
        anim.Definir(q);
        img.preserveAspect = true;
        return true;
    }
}

/// <summary>
/// Anima uma Image com os quadros de um ícone do Digimon World: respira (quadros 0 e 1) e de vez em quando
/// fica feliz (quadro 2), como nos menus do jogo.
/// </summary>
[RequireComponent(typeof(Image))]
public class AnimarSpriteUI : MonoBehaviour
{
    private static readonly int[] Sequencia = { 0, 1, 0, 1, 0, 1, 0, 1, 2, 2, 1 };
    private const float Passo = 0.42f;

    private Sprite[] _quadros;
    private Image _img;
    private int _i;
    private float _tempo;

    public void Definir(Sprite[] quadros)
    {
        _quadros = quadros;
        if (_img == null) _img = GetComponent<Image>();
        // Começa em um ponto diferente para várias células não piscarem juntas.
        _i = Random.Range(0, Sequencia.Length);
        _tempo = Random.Range(0f, Passo);
        Aplicar();
    }

    private void Update()
    {
        if (_quadros == null) return;
        _tempo += Time.unscaledDeltaTime;
        if (_tempo < Passo) return;
        _tempo -= Passo;
        _i = (_i + 1) % Sequencia.Length;
        Aplicar();
    }

    private void Aplicar()
    {
        if (_img == null || _quadros == null || _quadros.Length == 0) return;
        var q = Sequencia[_i];
        _img.sprite = _quadros[q < _quadros.Length ? q : 0];
    }
}
