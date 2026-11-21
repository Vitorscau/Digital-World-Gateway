using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Dados da batalha que vai começar: quem é o parceiro do jogador e quem é o Digimon selvagem.
/// Preenchido no mapa ao tocar num Digimon e lido pela cena de batalha.
/// </summary>
public class Encontro
{
    public DigimonSalvo Parceiro;
    public DigimonBase FichaParceiro;
    public DigimonBase FichaInimigo;
    public string EspecieInimigo;
    public int NivelInimigo;
    public HabitatDigimon Habitat;
    /// <summary>Modelo usado no mapa (tem os materiais certos, ex.: Tsukaimon roxo).</summary>
    public GameObject ModeloInimigo;

    /// <summary>A batalha atual (null se a cena de batalha foi aberta direto, para testes).</summary>
    public static Encontro Atual { get; private set; }

    /// <summary>
    /// false (padrão): a batalha acontece na arena 3D comum (Battle_Scene).
    /// true: em AR (AR_Battle_Scene). O jogador escolhe em Settings ("AR Battles") e pode trocar
    /// na hora: a arena comum tem um botão "AR" e a do AR tem "No AR" antes da luta começar.
    /// </summary>
    public static bool UsarAR => PerfilJogador.Atual.batalhaAR;

    public static void Limpar() => Atual = null;

    /// <summary>Raid: o chefe (null numa batalha comum).</summary>
    public InfoRaid Raid;
    /// <summary>Raid: vida do chefe nesta luta (o que restava da vida compartilhada).</summary>
    public int RaidHp;
    /// <summary>Raid em grupo: os outros Tamers da sala (os parceiros deles lutam ao lado do seu).</summary>
    public System.Collections.Generic.List<Raids.MembroSala> Aliados = new System.Collections.Generic.List<Raids.MembroSala>();
    /// <summary>
    /// Raid ao vivo: id da luta em raidLutas/{id} (null = cada um luta no próprio celular, como sozinho ou offline).
    /// </summary>
    public string RaidLuta;
    /// <summary>Raid ao vivo: este celular simula a luta (chefe e grupo); false = só repete o que o anfitrião manda.</summary>
    public bool RaidAnfitriao;

    /// <summary>PvP: o parceiro do outro Tamer (null numa batalha comum).</summary>
    public OponentePvp Pvp;

    /// <summary>Batalha PvP contra o parceiro de outro Tamer (arena 3D, com tempo limite).</summary>
    public static void IniciarPvp(OponentePvp oponente)
    {
        var perfil = PerfilJogador.Atual;
        Atual = new Encontro
        {
            Parceiro = perfil.Parceiro,
            FichaParceiro = perfil.Parceiro.Ficha,
            FichaInimigo = oponente.Digimon.Ficha,
            EspecieInimigo = oponente.Digimon.especie,
            NivelInimigo = oponente.Digimon.nivel,
            Habitat = HabitatDigimon.Urbano,
            Pvp = oponente,
        };
        TelaCarregamento.Ir(Cenas.Batalha);
    }

    /// <summary>Duelo com um amigo em tempo real: id em duelos/{id} (null fora de um duelo). Usa o PvP como base.</summary>
    public string Duelo;
    /// <summary>Duelo: este celular simula a luta (quem desafiou); false = só repete o que o anfitrião manda.</summary>
    public bool DueloAnfitriao;

    /// <summary>Duelo ao vivo contra o parceiro de um amigo (arena 3D, a mesma luta nos dois celulares).</summary>
    public static void IniciarDuelo(string id, OponentePvp oponente, bool anfitriao)
    {
        IniciarPvp(oponente);
        Atual.Duelo = id;
        Atual.DueloAnfitriao = anfitriao;
    }

    /// <summary>Batalha de raid contra o chefe (sempre na arena 3D, com tempo limite).</summary>
    public static void IniciarRaid(InfoRaid raid, int hpRestante, System.Collections.Generic.List<Raids.MembroSala> aliados = null,
        string luta = null, bool anfitriao = false)
    {
        var perfil = PerfilJogador.Atual;
        perfil.batalhas++;
        Digidex.Registrar(perfil, raid.Especie, false);
        Atual = new Encontro
        {
            Parceiro = perfil.Parceiro,
            FichaParceiro = perfil.Parceiro.Ficha,
            FichaInimigo = raid.Ficha,
            EspecieInimigo = raid.Especie,
            NivelInimigo = Raids.NivelChefe(raid.Estrelas),
            Habitat = HabitatDigimon.Urbano,
            Raid = raid,
            RaidHp = hpRestante,
            RaidLuta = luta,
            RaidAnfitriao = anfitriao,
        };
        if (aliados != null) Atual.Aliados.AddRange(aliados);
        TelaCarregamento.Ir(Cenas.Batalha);
    }

    /// <summary>Começa uma batalha contra um Digimon selvagem do mapa.</summary>
    public static bool Iniciar(WildDigimon selvagem, DigimonBase fichaInimigo, GameObject modelo)
    {
        var perfil = PerfilJogador.Atual;
        var parceiro = perfil.Parceiro;
        var fichaParceiro = parceiro?.Ficha;
        if (fichaParceiro == null)
        {
            AvisoNaTela.Mostrar("Your partner was not found in the Digimon catalog.");
            return false;
        }
        if (fichaInimigo == null)
        {
            AvisoNaTela.Mostrar($"{selvagem.Especie} has no battle data yet.");
            return false;
        }
        // Sem HP (perdeu a última luta): só volta a lutar depois de curar (itens da Bag ou o tempo).
        CuidadoDigimon.Atualizar(parceiro);
        if (parceiro.vida <= 0.001f)
        {
            AvisoNaTela.Mostrar($"{fichaParceiro.Name.Trim()} has no HP left! Heal it with a Recovery item from the Bag.");
            return false;
        }

        var perfilAtual = PerfilJogador.Atual;
        perfilAtual.batalhas++;
        // Espécie nova: a janela de descoberta aparece quando voltar ao mapa.
        if (!Digidex.Conhecido(fichaInimigo)) TelaDescoberta.Pendente = fichaInimigo;
        Digidex.Registrar(perfilAtual, fichaInimigo.name, false); // Digidex: encontrou esta espécie

        Atual = new Encontro
        {
            Parceiro = parceiro,
            FichaParceiro = fichaParceiro,
            FichaInimigo = fichaInimigo,
            EspecieInimigo = selvagem.Especie,
            NivelInimigo = selvagem.Nivel,
            Habitat = selvagem.Habitat,
            ModeloInimigo = modelo
        };

        // Bipe, círculo magenta embaixo do Digimon, zoom da câmera até ele, tela preta e a cena de combate.
        TransicaoEncontro.Iniciar(selvagem.transform, UsarAR ? Cenas.BatalhaAR : Cenas.Batalha);
        return true;
    }

    /// <summary>Encontro de teste (abrir a cena de batalha direto no Editor).</summary>
    public static Encontro Teste()
    {
        var perfil = PerfilJogador.Atual;
        return new Encontro
        {
            Parceiro = perfil.Parceiro,
            FichaParceiro = perfil.Parceiro?.Ficha,
            FichaInimigo = CatalogoDigimon.Buscar("Agumon_Black"),
            EspecieInimigo = "Agumon_Black",
            NivelInimigo = 5,
            Habitat = HabitatDigimon.Urbano
        };
    }
}
