using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Teste rápido da lógica dos diálogos, missões de personagens, recompensa diária e Digilure.
/// Mexe no perfil em memória (faça backup do save antes de rodar).
/// </summary>
public static class TesteNovidades
{
    [MenuItem("Tools/Digimon Nexus/Testes/Novidades (diálogos, Digilure, diária)")]
    public static void Rodar()
    {
        var log = new StringBuilder();
        var falhas = 0;
        void Checar(bool ok, string o) { if (!ok) falhas++; log.AppendLine((ok ? "OK   " : "FALHA ") + o); }

        // 1) Todos os diálogos carregam; comandos apontam para missões e itens que existem.
        foreach (var arq in Resources.LoadAll<TextAsset>("Dialogos"))
        {
            var falas = Dialogo.Carregar(arq.name);
            Checar(falas.Count > 0, $"diálogo {arq.name}: {falas.Count} falas");
            foreach (var f in falas)
            {
                if (f.Comando == "missao") Checar(System.Array.Exists(Missoes.BancoNpc, d => d.Id == f.Argumento), $"  @missao {f.Argumento}");
                if (f.Comando == "item") Checar(Itens.Buscar(f.Argumento.Split(' ')[0]) != null, $"  @item {f.Argumento}");
            }
        }

        // 2) Missão de personagem: atribuir e concluir.
        var p = PerfilJogador.Atual;
        p.missoesNpc.Clear();
        Missoes.Atribuir("npc_dados1");
        Checar(p.missoesNpc.Count == 1, "Atribuir npc_dados1");
        Missoes.Atribuir("npc_dados1");
        Checar(p.missoesNpc.Count == 1, "Atribuir de novo não duplica");
        var antes = p.Quantidade(Itens.Digilure);
        Missoes.RegistrarDecifrar();
        Checar(p.missoesNpc[0].resgatada, "Decifrar conclui npc_dados1");
        Checar(p.Quantidade(Itens.Digilure) == antes + 1, "Recompensa deu 1 Digilure");

        // 3) Digilure: usar liga por 30 min; usar de novo falha.
        var lure = Itens.Buscar(Itens.Digilure);
        Checar(lure != null && Itens.Icone(Itens.Digilure) != null, "Digilure existe e tem ícone");
        p.digilureAte = 0;
        Checar(lure.Usar(p) != null, "Usar Digilure");
        Checar(Itens.DigilureRestante() > 29 * 60, $"Restante {Itens.DigilureRestante()} s");
        Checar(lure.Usar(p) == null, "Segundo Digilure recusado: " + Itens.Motivo);
        p.digilureAte = 0;

        // 4) Recompensa diária.
        p.diaRecompensa = null; p.diasSeguidos = 0;
        Checar(TelaRecompensaDiaria.Pendente, "Diária pendente num perfil novo");
        p.diaRecompensa = System.DateTime.Now.ToString("yyyy-MM-dd");
        Checar(!TelaRecompensaDiaria.Pendente, "Diária coletada hoje não fica pendente");

        // 5) Tutoriais vistos.
        p.instrucoesVistas.Remove("dlg_teste");
        Checar(!Tutoriais.JaViu("teste"), "JaViu falso antes");
        Tutoriais.MarcarVisto("teste");
        Checar(Tutoriais.JaViu("teste"), "JaViu verdadeiro depois");

        Debug.Log($"[TESTE-NOVIDADES] {(falhas == 0 ? "tudo certo" : falhas + " falha(s)")}\n{log}");
    }
}
