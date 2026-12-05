using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Aplica o resultado de uma batalha no perfil do jogador.
/// Vitória: XP do Tamer, bits, itens, dados de Scan da espécie enfrentada e status do parceiro (estilo Next Order:
/// cresce no que usou na luta; CrescimentoDigimon.DepoisDaVitoria).
/// Derrota: um pouco de XP do Tamer e de dados de Scan.
/// O Digimon NÃO entra direto na coleção: com 100% dos dados, ele é baixado na tela Scan.
/// Usado pela arena do AR e pela Battle_Scene.
/// </summary>
public static class ResultadoBatalha
{
    public class Resumo
    {
        public bool Venceu;
        public int XpJogador, Bits;
        public string NomeParceiro, NomeInimigo;
        public int NivelInimigo;
        public int ScanAntes, ScanDepois;
        public readonly List<string> Itens = new List<string>();
        public int NivelJogadorNovo; // > 0 se o Tamer subiu de nível
        public DigimonBase FichaInimigo, FichaParceiro;
        /// <summary>Status que o parceiro ganhou ("ATK +2  SPD +1"; vazio se nada subiu).</summary>
        public string Ganhos = "";
        /// <summary>Os mesmos ganhos, um por linha (status, antes, depois).</summary>
        public readonly List<(string sigla, int antes, int depois)> ListaGanhos = new List<(string, int, int)>();

        /// <summary>Técnicas que o parceiro aprendeu nesta vitória.</summary>
        public readonly List<string> TecnicasNovas = new List<string>();

        /// <summary>Texto curto dos ganhos para o painel de recompensa.</summary>
        public string GanhosCurtos => Ganhos.Length > 0 ? Ganhos : "-";

        public bool ScanCompleto => ScanDepois >= 100;
        /// <summary>O parceiro ficou ferido nesta derrota (perdeu muitas vezes).</summary>
        public bool FicouFerido;

        public string LinhaScan =>
            ScanCompleto
                ? $"{NomeInimigo} data complete! Open the Scan to download it."
                : $"{NomeInimigo} data: {ScanAntes}% → {ScanDepois}%";

        /// <summary>Texto completo (usado pela Battle_Scene, que não tem o painel desenhado).</summary>
        public string Texto =>
            (Venceu ? "<size=90><b>VICTORY!</b></size>\n\n" : $"<size=90><b>DEFEAT</b></size>\n\n{NomeInimigo} fled.\n\n") +
            LinhaScan + "\n\n" +
            (Ganhos.Length > 0 ? $"{NomeParceiro}: <color=#FFE066>{Ganhos}</color>\n" : "") +
            (TecnicasNovas.Count > 0 ? $"{NomeParceiro} learned <color=#FFE066>{string.Join(", ", TecnicasNovas)}</color>!\n" : "") +
            $"Tamer: +{XpJogador} EXP" + (NivelJogadorNovo > 0 ? $"  <color=#FFE066>level {NivelJogadorNovo}!</color>" : "") +
            (Bits > 0 ? $"\n+{Bits} BIT" : "") +
            (Itens.Count > 0 ? "\n" + string.Join("  ", Itens.ConvertAll(i => "+1 " + NomeDoItem(i))) : "");

        private static string NomeDoItem(string id) => global::Itens.Buscar(id)?.Nome ?? id;
    }

    /// <summary>Última batalha em que os status do parceiro subiram (o aviso aparece ao voltar ao mapa: TelaNivelParceiro).</summary>
    public static Resumo NivelPendente;

    /// <param name="vidaFinal">Fração do HP com que o parceiro saiu da luta (fica salva; cura só com itens). Null = não muda.</param>
    public static Resumo Aplicar(Encontro encontro, bool venceu, float? vidaFinal = null)
    {
        var perfil = PerfilJogador.Atual;
        var nivelInimigo = Mathf.Max(1, encontro.NivelInimigo);
        var parceiro = encontro.Parceiro;
        var r = new Resumo
        {
            Venceu = venceu,
            NivelInimigo = nivelInimigo,
            NomeParceiro = encontro.FichaParceiro != null ? encontro.FichaParceiro.Name.Trim() : "Partner",
            NomeInimigo = encontro.FichaInimigo != null ? encontro.FichaInimigo.Name.Trim() : encontro.EspecieInimigo,
            FichaInimigo = encontro.FichaInimigo,
            FichaParceiro = encontro.FichaParceiro,
            ScanAntes = perfil.Scan(encontro.EspecieInimigo)
        };

        if (venceu)
        {
            // O parceiro cresce no que usou na luta (mais contra inimigos fortes).
            if (parceiro != null && parceiro.Ficha != null && encontro.FichaInimigo != null)
            {
                var antes = CrescimentoDigimon.DepoisDaVitoria(parceiro, new Digimon(parceiro), Digimon.Selvagem(encontro.FichaInimigo, nivelInimigo));
                r.Ganhos = CrescimentoDigimon.TextoGanhos(parceiro, antes);
                if (antes != null)
                    foreach (var s in CrescimentoDigimon.OrdemTela)
                    {
                        var de = CrescimentoDigimon.NaLuta(parceiro.Ficha, antes[s], s);
                        var para = CrescimentoDigimon.NaLuta(parceiro, s);
                        if (para > de) r.ListaGanhos.Add((CrescimentoDigimon.Sigla(s), de, para));
                    }
            }
            // Técnicas: o treino libera as da espécie e às vezes ele aprende uma geral (status, cura...).
            if (parceiro != null)
                foreach (var nome in TecnicasDigimon.DepoisDaVitoria(parceiro))
                {
                    r.TecnicasNovas.Add(nome);
                    AvisoNaTela.Mostrar($"{r.NomeParceiro ?? "Your partner"} learned {nome}!");
                }
            r.XpJogador = PerfilJogador.XpTamer(50 + nivelInimigo * 10);
            r.Bits = Mathf.RoundToInt((10 + nivelInimigo * 2) * EventosJogo.MultBits); // (x bônus de evento)
            perfil.bits += r.Bits;
            perfil.vitorias++;
            if (parceiro != null) parceiro.vitorias++; // conta para a digivolução
            // Drop: chance baixa, e o item depende do Digimon derrotado (elemento + itens da espécie; Itens.DropDe).
            var drop = Itens.DropDe(encontro.FichaInimigo, new System.Random(), perfil.nivel);
            if (drop != null)
            {
                perfil.AdicionarItem(drop);
                r.Itens.Add(drop);
            }
            r.ScanDepois = perfil.AdicionarScan(encontro.EspecieInimigo, 20 + nivelInimigo * 2);
            Missoes.RegistrarVitoria(encontro.FichaInimigo);
        }
        else
        {
            r.XpJogador = PerfilJogador.XpTamer(10);
            CrescimentoDigimon.IniciarBatalha(); // derrota não faz crescer
            perfil.derrotas++;
            r.ScanDepois = perfil.AdicionarScan(encontro.EspecieInimigo, 5);
        }

        if (perfil.GanharXp(r.XpJogador) > 0) r.NivelJogadorNovo = perfil.nivel;
        // O HP não volta sozinho: o parceiro sai da luta com o que sobrou (derrota = nocauteado).
        if (parceiro != null && vidaFinal.HasValue) parceiro.vida = venceu ? Mathf.Clamp01(vidaFinal.Value) : 0f;
        r.FicouFerido = CuidadoDigimon.DepoisDaBatalha(parceiro, venceu); // cansa, dá fome, mexe no humor; muitas derrotas = ferido
        perfil.bandagemAtiva = false;
        perfil.itensProximaBatalha?.Clear(); // Bandage, disquetes e discos valem para uma batalha
        perfil.Salvar();
        if (r.ListaGanhos.Count > 0) NivelPendente = r;
        return r;
    }
}
