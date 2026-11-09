using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Status de cada espécie no estilo Digimon Story (Cyber Sleuth / Time Stranger): valores próprios nos níveis 1, 50 e
/// 99, e o nível escolhe o ponto entre eles. Assim duas espécies já são diferentes desde o nível 1.
/// Tabela em Resources/Digimons/status.txt (HP, SP, ATK, DEF, INT, SPD do Cyber Sleuth Complete Edition).
/// </summary>
public static class StatusEspecie
{
    /// <summary>SPI não existe no Cyber Sleuth: vem da média de DEF e INT (como no Time Stranger, é a defesa contra magia).</summary>
    public enum Status { HP = 0, SP = 1, ATK = 2, DEF = 3, INT = 4, SPD = 5, SPI = 6 }

    private static readonly int[] Niveis = { 1, 50, 99 };
    private static Dictionary<string, int[][]> _tabela;

    /// <summary>Tem a espécie na tabela?</summary>
    public static bool Tem(DigimonBase ficha) => ficha != null && Tabela.ContainsKey(ficha.name);

    /// <summary>Valor do status no nível (entre os pontos 1, 50 e 99). -1 se a espécie não estiver na tabela.</summary>
    public static float Valor(DigimonBase ficha, Status s, int nivel)
    {
        if (ficha == null || !Tabela.TryGetValue(ficha.name, out var pontos)) return -1f;
        nivel = Mathf.Clamp(nivel, 1, 99);
        var i = nivel <= Niveis[1] ? 0 : 1;
        var t = (nivel - Niveis[i]) / (float)(Niveis[i + 1] - Niveis[i]);
        float No(int[] p) => s == Status.SPI ? (p[(int)Status.DEF] + p[(int)Status.INT]) * 0.5f : p[(int)s];
        return Mathf.Lerp(No(pontos[i]), No(pontos[i + 1]), t);
    }

    /// <summary>Lê a tabela de novo (depois de editar o arquivo).</summary>
    public static void Recarregar() => _tabela = null;

    private static Dictionary<string, int[][]> Tabela
    {
        get
        {
            if (_tabela != null) return _tabela;
            _tabela = new Dictionary<string, int[][]>(System.StringComparer.OrdinalIgnoreCase);
            var texto = Resources.Load<TextAsset>("Digimons/status");
            if (texto == null) return _tabela;
            foreach (var bruta in texto.text.Split('\n'))
            {
                var linha = bruta.Trim();
                if (linha.Length == 0 || linha.StartsWith("#")) continue;
                var c = linha.Split('|');
                if (c.Length < 4) continue;
                var pontos = new int[3][];
                var ok = true;
                for (var n = 0; n < 3 && ok; n++)
                {
                    var v = c[n + 1].Split(',');
                    if (v.Length < 6) { ok = false; break; }
                    pontos[n] = new int[6];
                    for (var k = 0; k < 6; k++) ok &= int.TryParse(v[k], out pontos[n][k]);
                }
                if (ok) _tabela[c[0].Trim()] = pontos;
            }
            return _tabela;
        }
    }
}
