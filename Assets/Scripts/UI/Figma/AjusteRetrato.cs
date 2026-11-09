using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// <summary>
/// Ajuste do retrato de cada espécie (zoom, deslocamento e giro), feito na ferramenta
/// "Tools/Digimon Nexus/Ajuste de Retrato" e salvo em Resources/Digimons/ajuste_retrato.txt.
/// Há dois enquadramentos: "Corpo" (Storage, Profile, Scan, telas de batalha) e "Rosto" (foto ao vivo da HUD).
/// </summary>
public static class AjusteRetrato
{
    [System.Serializable]
    public struct Valores
    {
        /// <summary>1 = normal; 2 = o Digimon aparece com o dobro do tamanho.</summary>
        public float Zoom;
        /// <summary>Deslocamento do Digimon na foto, em fração da largura/altura (0,1 = 10% para a direita/para cima).</summary>
        public float X, Y;
        /// <summary>Giro extra em graus (somado ao giro padrão).</summary>
        public float Giro;

        public static readonly Valores Padrao = new Valores { Zoom = 1f };
        public bool EhPadrao => Mathf.Approximately(Zoom, 1f) && Mathf.Approximately(X, 0f) && Mathf.Approximately(Y, 0f) && Mathf.Approximately(Giro, 0f);
    }

    public const string Arquivo = "Digimons/ajuste_retrato";

    private static Dictionary<string, Valores> _corpo, _rosto;

    /// <summary>Muda a cada ajuste (os retratos ao vivo se reenquadram quando vê que mudou).</summary>
    public static int Versao { get; private set; }

    public static Valores Corpo(DigimonBase ficha) => Pegar(false, ficha);
    public static Valores Rosto(DigimonBase ficha) => Pegar(true, ficha);

    private static Valores Pegar(bool rosto, DigimonBase ficha)
    {
        if (ficha == null) return Valores.Padrao;
        if (_corpo == null) Carregar();
        return (rosto ? _rosto : _corpo).TryGetValue(Chave(ficha), out var v) ? v : Valores.Padrao;
    }

    /// <summary>Muda os valores em memória (a ferramenta chama; <see cref="Texto"/> gera o arquivo).</summary>
    public static void Definir(DigimonBase ficha, bool rosto, Valores v)
    {
        if (ficha == null) return;
        if (_corpo == null) Carregar();
        var d = rosto ? _rosto : _corpo;
        if (v.EhPadrao) d.Remove(Chave(ficha)); else d[Chave(ficha)] = v;
        Versao++;
    }

    public static string Chave(DigimonBase ficha) => CatalogoDigimon.Normalizar(ficha.name);

    /// <summary>Relê o arquivo (descarta o que não foi salvo).</summary>
    public static void Carregar()
    {
        _corpo = new Dictionary<string, Valores>();
        _rosto = new Dictionary<string, Valores>();
        Versao++;
        var texto = Resources.Load<TextAsset>(Arquivo);
        if (texto == null) return;
        foreach (var bruta in texto.text.Split('\n'))
        {
            // Especie|zoom|x|y|giro|zoomRosto|xRosto|yRosto|giroRosto
            var l = bruta.Trim();
            if (l.Length == 0 || l.StartsWith("#")) continue;
            var c = l.Split('|');
            if (c.Length < 9) continue;
            var chave = CatalogoDigimon.Normalizar(c[0]);
            var corpo = new Valores { Zoom = Num(c[1], 1f), X = Num(c[2], 0f), Y = Num(c[3], 0f), Giro = Num(c[4], 0f) };
            var rosto = new Valores { Zoom = Num(c[5], 1f), X = Num(c[6], 0f), Y = Num(c[7], 0f), Giro = Num(c[8], 0f) };
            if (!corpo.EhPadrao) _corpo[chave] = corpo;
            if (!rosto.EhPadrao) _rosto[chave] = rosto;
        }
    }

    private static float Num(string s, float padrao) =>
        float.TryParse(s.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && !float.IsNaN(v) ? v : padrao;

    /// <summary>Conteúdo do arquivo com os valores atuais.</summary>
    public static string Texto()
    {
        if (_corpo == null) Carregar();
        var chaves = new SortedSet<string>(_corpo.Keys);
        chaves.UnionWith(_rosto.Keys);
        var sb = new StringBuilder();
        sb.AppendLine("# Ajuste do retrato por espécie (gerado por Tools/Digimon Nexus/Ajuste de Retrato).");
        sb.AppendLine("# Especie|zoom|x|y|giro|zoomRosto|xRosto|yRosto|giroRosto");
        foreach (var k in chaves)
        {
            var a = _corpo.TryGetValue(k, out var v1) ? v1 : Valores.Padrao;
            var b = _rosto.TryGetValue(k, out var v2) ? v2 : Valores.Padrao;
            sb.AppendLine(string.Join("|", k, F(a.Zoom), F(a.X), F(a.Y), F(a.Giro), F(b.Zoom), F(b.X), F(b.Y), F(b.Giro)));
        }
        return sb.ToString();
    }

    private static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);
}
