using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>Um Digimon da coleção do jogador.</summary>
[Serializable]
public class DigimonSalvo
{
    public string id;          // identificador único na coleção
    public string especie;     // nome da ficha (DigimonBase), ex.: "Gabumon"
    // (antigos) nível e EXP do Digimon: não existem mais (estilo Next Order). O nível só serve para criar os status
    // de um save antigo ou de um Digimon novo (ex.: o 5 do Gabumon inicial).
    public int nivel = 1;
    public int xp;
    /// <summary>Status acumulados (brutos, sem o talento da espécie): HP, SP, ATK, DEF, INT, SPD, SPI. Veja CrescimentoDigimon.</summary>
    public float[] status;
    public long capturadoEm;   // data (Unix, segundos)

    // Cuidado (estilo V-Pet). Valores de 0 a 100. Veja CuidadoDigimon.
    public float fome = 70f;     // 100 = satisfeito, 0 = faminto
    public float energia = 100f; // 0 = exausto
    public float humor = 70f;    // 0 = triste
    public int amizade;          // laço com o Tamer
    public float vida = 1f;      // HP que sobrou da última luta (1 = cheio, 0 = nocauteado). Cura com itens (Bag).
    public int cocos;            // sujeira para limpar (máx. 4)
    public long ultimoCuidado;   // quando as necessidades foram atualizadas (Unix)
    public long proximoCoco;     // quando sai o próximo cocô (Unix)
    // (antigo) treino de 0 a 100 em cada status; agora o treino soma direto em "status". Fica só para converter saves.
    public int treinoOffense, treinoDefense, treinoSpeed, treinoBrains, treinoPhysical, treinoWisdom, treinoSpirit;
    // Digivolução (estilo Next Order): tempo no estágio, status, amizade e erros de cuidado.
    public int errosCuidado;     // fome, tristeza ou sujeira deixadas de lado por muito tempo
    public int vitorias;         // batalhas vencidas por este Digimon
    public long nasceuEm;        // quando chocou ou digivolveu pela última vez (Unix): conta o tempo no estágio
    // Ferimento ("Wound", como no Digimon World): perdeu muitas lutas. Curado com Bandage ou Medicine.
    public int derrotasSeguidas; // derrotas acumuladas (cada vitória desconta 1); 3 = fica ferido
    public bool ferido;
    public long feridoDesde;     // quando ficou ferido (Unix)
    public int errosPorFerida;   // erros de cuidado já contados por este ferimento
    // Técnicas (veja TecnicasDigimon): todas as que já aprendeu, inclusive das formas antigas, e as que leva para a luta (até 4).
    public List<string> tecnicas = new List<string>();
    public List<string> equipadas = new List<string>();

    public DigimonBase Ficha => CatalogoDigimon.Buscar(especie);
}

/// <summary>Progresso de uma missão.</summary>
[Serializable]
public class ProgressoMissao
{
    public string id;
    public int progresso;
    public bool resgatada;
}

/// <summary>Um item da Bag e quantos o jogador tem.</summary>
[Serializable]
public class ItemSalvo
{
    public string id;
    public int quantidade;
}

/// <summary>Quanto dos dados de uma espécie o jogador já coletou batalhando (0 a 100%).</summary>
[Serializable]
public class ScanSalvo
{
    public string especie;
    public int porcentagem;
}

/// <summary>Um Encrypted Data usado recentemente: só dá para decifrar de novo depois de "ate" (Unix, segundos).</summary>
[Serializable]
public class PontoUsado
{
    public string chave;
    public long ate;
}

/// <summary>
/// Tudo o que o jogo precisa lembrar do jogador. Salvo como JSON no aparelho
/// (Application.persistentDataPath/perfil.json).
/// </summary>
[Serializable]
public class PerfilJogador
{
    public const int NivelMaximo = 50;
    public const int NivelMaximoDigimon = 99;
    /// <summary>Máximo de dados de Scan guardados de uma espécie (100% = dá para baixar uma vez).</summary>
    public const int ScanMaximo = 200;

    public string nome = "Tamer";
    public int nivel = 1;
    public int xp;
    public int bits = 200;           // moeda (perfil novo começa com 200 para os primeiros treinos)
    public string parceiroId;        // Digimon que anda com o jogador
    public List<DigimonSalvo> colecao = new List<DigimonSalvo>();
    public int vitorias;
    public int derrotas;
    public double metrosAndados;
    public int metrosParaXp;         // metros andados que ainda não viraram EXP
    public string diaMissoes;        // data (yyyy-MM-dd) das missões diárias atuais
    public List<ProgressoMissao> missoes = new List<ProgressoMissao>();
    public int historiaPasso;        // passo atual da história (contando todos os capítulos)
    public ProgressoMissao historia; // progresso do passo atual da história
    public int historiaVersao;       // 2 = história do Diaboromon (prólogo da infestação de Kuramon)
    public List<ProgressoMissao> missoesEspeciais = new List<ProgressoMissao>(); // id = "evento/missão"
    public List<ItemSalvo> itens = new List<ItemSalvo>();
    public string passeGratisDia = ""; // dia (yyyy-MM-dd) em que o passe de raid grátis já foi usado
    public string raidPaga = "";       // raid em que já entrou com o passe (as novas tentativas nela não gastam outro)
    public List<ScanSalvo> scans = new List<ScanSalvo>();
    public int nivelMostrado = 1;    // último nível já anunciado na tela "Level Up"
    public bool bandagemAtiva;       // (antigo) a próxima batalha começa com vida extra; virou itensProximaBatalha
    public List<string> itensProximaBatalha = new List<string>(); // itens de batalha ativados na Bag (Bandage, disquetes, discos)
    public bool somLigado = true;
    public bool batalhaAR;           // batalhas em AR (false = arena 3D comum; muda em Settings)
    public bool notificacoes = true; // avisos no celular quando o parceiro precisa de cuidado (muda em Settings)
    public bool comecou;             // já recebeu os itens iniciais
    public bool inicioFeito;         // já escolheu o Digitama (início do jogo)
    public bool introducaoFeita;     // já viu a introdução do Jijimon e escolheu o nome (jogo novo)
    public List<PontoUsado> pontosUsados = new List<PontoUsado>();
    public List<string> pontosVisitados = new List<string>(); // Encrypted Data já decifrados alguma vez
    public int dadosDecifrados;
    public List<string> instrucoesVistas = new List<string>(); // telas de instrução já mostradas (ex.: AR)
    public long salvoEm;             // quando foi salvo pela última vez (ms desde 1970, UTC); compara com o save da nuvem
    public List<ProgressoMissao> missoesNpc = new List<ProgressoMissao>(); // missões entregues por personagens nos diálogos
    public string diaRecompensa;     // último dia (yyyy-MM-dd) em que coletou a recompensa diária
    public int diasSeguidos;         // dias seguidos coletando (1..7, volta ao 1 depois do 7º ou se pular um dia)
    public long digilureAte;         // Digilure ativo até (Unix, segundos)
    public bool cuidadoAR = true;    // área de cuidado em AR (false = cenário 3D comum; muda em Settings ou na própria cena)
    public bool cuidadoARPadrao;     // já passou a começar em AR (saves antigos ligam o AR uma vez)
    public List<string> digidexVistos = new List<string>();   // espécies já encontradas (Digidex)
    public List<string> digidexObtidos = new List<string>();  // espécies que o Tamer já teve (chocou, converteu ou digivolveu)
    public List<ItemSalvo> conquistas = new List<ItemSalvo>(); // conquistas: id e o nível já alcançado (1 a 4)
    public int capturas, alimentacoes, treinos, digivolucoes, digilures, maiorSequencia, batalhas, raidsVencidas; // contadores das conquistas
    public int fusoesDna, armadurasFeitas; // digivoluções de DNA (fusões) e de armadura feitas (conquistas)
    public List<ItemSalvo> raidsDano = new List<ItemSalvo>(); // (antigo: vida compartilhada das raids; não é mais usado)
    public List<string> raidsResgatadas = new List<string>(); // raids cuja recompensa já foi resgatada
    public List<OvoSalvo> ovos = new List<OvoSalvo>();                 // ovos guardados e nas incubadoras
    public List<IncubadoraSalva> incubadoras = new List<IncubadoraSalva>();
    public int ovosChocados;
    public List<ItemSalvo> pvpRating = new List<ItemSalvo>(); // pontos ranqueados por liga (id da liga → pontos)
    public List<ItemSalvo> pvpMelhor = new List<ItemSalvo>(); // melhor pontuação da temporada por liga
    public string pvpTemporada;      // temporada (yyyy-MM) dos pontos acima
    public int pvpPartidas, pvpVitorias;
    public int duelosVencidos, duelosPerdidos; // duelos ao vivo com amigos (amistosos)

    // ------------------------------------------------------------ Acesso global

    private static PerfilJogador _atual;
    private static string Caminho => Path.Combine(Application.persistentDataPath, "perfil.json");

    /// <summary>Disparado quando o perfil muda (nível, XP, coleção...). Bom para atualizar a HUD.</summary>
    public static event Action Mudou;

    /// <summary>Disparado depois de gravar no aparelho (a ContaJogador manda para a nuvem).</summary>
    public static event Action<PerfilJogador> Salvou;

    /// <summary>JSON do perfil atual (o mesmo que vai para o perfil.json).</summary>
    public static string JsonAtual => JsonUtility.ToJson(Atual, true);

    /// <summary>Troca o perfil do aparelho por outro (ex.: o que veio da nuvem ao entrar com a conta).</summary>
    public static bool SubstituirPorJson(string json)
    {
        try
        {
            var p = JsonUtility.FromJson<PerfilJogador>(json);
            if (p == null) return false;
            p.Corrigir();
            File.WriteAllText(Caminho, JsonUtility.ToJson(p, true));
            _atual = p;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Perfil] Save da nuvem inválido: {e.Message}");
            return false;
        }
        Mudou?.Invoke();
        return true;
    }

    public static PerfilJogador Atual
    {
        get
        {
            if (_atual == null) _atual = Carregar();
            return _atual;
        }
    }

    private static PerfilJogador Carregar()
    {
        try
        {
            if (File.Exists(Caminho))
            {
                var p = JsonUtility.FromJson<PerfilJogador>(File.ReadAllText(Caminho));
                if (p != null)
                {
                    p.Corrigir();
                    return p;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Perfil] Não consegui ler o save, começando um novo: {e.Message}");
        }

        var novo = new PerfilJogador();
        novo.Corrigir();
        novo.Salvar();
        return novo;
    }

    /// <summary>Garante um parceiro inicial e dados válidos (save antigo ou novo).</summary>
    private void Corrigir()
    {
        if (inicioFeito) introducaoFeita = true; // saves de antes da introdução não veem ela
        if (!cuidadoARPadrao) { cuidadoAR = true; cuidadoARPadrao = true; } // a área de cuidado começa em AR (dá para desligar)
        colecao ??= new List<DigimonSalvo>();
        lixeira ??= new List<DigimonSalvo>();
        // História nova (Diaboromon): todo mundo começa pelo prólogo da infestação de Kuramon.
        if (historiaVersao < Missoes.VersaoHistoria)
        {
            historiaPasso = 0;
            historia = null;
            historiaVersao = Missoes.VersaoHistoria;
        }
        missoes ??= new List<ProgressoMissao>();
        missoesEspeciais ??= new List<ProgressoMissao>();
        itens ??= new List<ItemSalvo>();
        scans ??= new List<ScanSalvo>();
        pontosUsados ??= new List<PontoUsado>();
        pontosVisitados ??= new List<string>();
        instrucoesVistas ??= new List<string>();
        missoesNpc ??= new List<ProgressoMissao>();
        digidexVistos ??= new List<string>();
        digidexObtidos ??= new List<string>();
        conquistas ??= new List<ItemSalvo>();
        raidsDano ??= new List<ItemSalvo>();
        raidsResgatadas ??= new List<string>();
        raidPaga ??= "";
        Ovos.Garantir(this);
        pvpRating ??= new List<ItemSalvo>();
        pvpMelhor ??= new List<ItemSalvo>();
        foreach (var d in colecao) Digidex.Registrar(this, d.especie, true);
        foreach (var d in colecao) if (d?.tecnicas != null && d.tecnicas.Count > 0) TecnicasDigimon.Garantir(d); // técnicas renomeadas (Gargo Laser → Gargo Pellets)
        itensProximaBatalha ??= new List<string>();
        // (antigo) Bandage ativada para a próxima luta: agora ela cura na hora, então volta para a Bag.
        if (bandagemAtiva || itensProximaBatalha.Contains(Itens.Bandage)) AdicionarItem(Itens.Bandage);
        bandagemAtiva = false;
        itensProximaBatalha.RemoveAll(id => Itens.Buscar(id)?.Categoria != CategoriaItem.Batalha);
        colecao.RemoveAll(d => d == null || string.IsNullOrEmpty(d.especie));
        // Saves antigos (que já tinham Digimon) pulam a escolha do Digitama.
        if (colecao.Count > 0) inicioFeito = true;
        if (inicioFeito && colecao.Count == 0) AdicionarNaColecao("Gabumon", 5);
        if (Parceiro == null && colecao.Count > 0) parceiroId = colecao[0].id;
        if (nivelMostrado < 1) nivelMostrado = nivel;
        if (!comecou)
        {
            comecou = true;
            AdicionarItem("meat", 3);
            AdicionarItem("bandage", 3);
        }
    }

    // ------------------------------------------------------------ Bag

    public int Quantidade(string itemId) => itens.Find(i => i.id == itemId)?.quantidade ?? 0;

    /// <summary>Põe o item na Bag. Retorna quantos entraram (Raid Pass tem estoque máximo: o que passar some).</summary>
    public int AdicionarItem(string itemId, int quantidade = 1)
    {
        // Expansão do Storage não vai para a Bag: aumenta o limite na hora (até o máximo).
        if (itemId == ItemExpansaoStorage)
        {
            var cabe = Mathf.Clamp(quantidade, 0, MaxExpansoesStorage - expansoesStorage);
            expansoesStorage += cabe;
            return cabe;
        }
        var i = itens.Find(x => x.id == itemId);
        var atual = i != null ? i.quantidade : 0;
        if (itemId == Raids.ItemPasse) quantidade = Mathf.Min(quantidade, Mathf.Max(0, Raids.MaxPassesBag - atual));
        if (quantidade <= 0) return 0;
        if (i == null) itens.Add(i = new ItemSalvo { id = itemId });
        i.quantidade += quantidade;
        return quantidade;
    }

    public bool GastarItem(string itemId)
    {
        var i = itens.Find(x => x.id == itemId);
        if (i == null || i.quantidade <= 0) return false;
        i.quantidade--;
        if (i.quantidade == 0) itens.Remove(i);
        return true;
    }

    // ------------------------------------------------------------ Scan

    public int Scan(string especie) => scans.Find(s => CatalogoDigimon.Normalizar(s.especie) == CatalogoDigimon.Normalizar(especie))?.porcentagem ?? 0;

    /// <summary>Soma dados coletados de uma espécie (máximo 100%). Retorna o novo valor.</summary>
    public int AdicionarScan(string especie, int pontos)
    {
        var s = scans.Find(x => CatalogoDigimon.Normalizar(x.especie) == CatalogoDigimon.Normalizar(especie));
        if (s == null) scans.Add(s = new ScanSalvo { especie = especie });
        s.porcentagem = Mathf.Clamp(s.porcentagem + pontos, 0, ScanMaximo); // dá para guardar até 200% (duas cópias)
        return s.porcentagem;
    }

    /// <summary>"Scan Data": com 100% dos dados, o Digimon é baixado para a coleção e o scan recomeça.</summary>
    public DigimonSalvo ConcluirScan(string especie)
    {
        var s = scans.Find(x => CatalogoDigimon.Normalizar(x.especie) == CatalogoDigimon.Normalizar(especie));
        if (s == null || s.porcentagem < 100 || StorageCheio) return null;
        s.porcentagem -= 100; // baixar gasta 100%; o que passou disso continua guardado
        return AdicionarNaColecao(especie, 1);
    }

    // ------------------------------------------------------------ Encrypted Data

    /// <summary>Até quando (Unix, segundos) o ponto está recarregando. 0 = disponível.</summary>
    public long RecargaAte(string chave)
    {
        var agora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var p = pontosUsados.Find(x => x.chave == chave);
        return p != null && p.ate > agora ? p.ate : 0;
    }

    /// <summary>Marca o ponto como usado. Retorna true se foi a primeira vez neste lugar.</summary>
    public bool MarcarPontoUsado(string chave, int segundosDeRecarga)
    {
        var agora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        pontosUsados.RemoveAll(x => x.ate <= agora || x.chave == chave);
        pontosUsados.Add(new PontoUsado { chave = chave, ate = agora + segundosDeRecarga });
        dadosDecifrados++;
        if (pontosVisitados.Contains(chave)) return false;
        pontosVisitados.Add(chave);
        return true;
    }

    public void Salvar()
    {
        try
        {
            salvoEm = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            File.WriteAllText(Caminho, JsonUtility.ToJson(this, true));
        }
        catch (Exception e)
        {
            Debug.LogError($"[Perfil] Não consegui salvar: {e.Message}");
        }
        Mudou?.Invoke();
        Salvou?.Invoke(this);
    }

    /// <summary>Apaga o progresso (útil para testes).</summary>
    public static void Resetar()
    {
        if (File.Exists(Caminho)) File.Delete(Caminho);
        _atual = null;
        Mudou?.Invoke();
    }

    // ------------------------------------------------------------ Coleção

    public DigimonSalvo Parceiro => colecao.Find(d => d.id == parceiroId);

    // ------------------------------------------------------------ Limite do Storage

    /// <summary>Quantos Digimon cabem no Storage sem expansão.</summary>
    public const int StorageBase = 30;
    /// <summary>Quanto cada "Storage Upgrade" da Loja aumenta.</summary>
    public const int StoragePorExpansao = 10;
    public const int MaxExpansoesStorage = 20;
    public const string ItemExpansaoStorage = "storage_upgrade";

    public int expansoesStorage;     // Storage Upgrade comprados na Loja

    public int LimiteStorage => StorageBase + expansoesStorage * StoragePorExpansao;
    /// <summary>Storage cheio: não entra Digimon novo (scan, ovo) até soltar algum ou comprar mais espaço.</summary>
    public bool StorageCheio => colecao.Count >= LimiteStorage;

    /// <summary>Solta um Digimon do Storage (não o parceiro). Dá um pouco de BIT e ele vai para a Lixeira. false se não pode.</summary>
    public bool Soltar(DigimonSalvo d)
    {
        if (d == null || d.id == parceiroId || !colecao.Remove(d)) return false;
        bits += BitsAoSoltar;
        lixeira.Insert(0, d);
        if (lixeira.Count > MaxLixeira) lixeira.RemoveRange(MaxLixeira, lixeira.Count - MaxLixeira);
        Salvar();
        return true;
    }

    public const int BitsAoSoltar = 10;

    // ------------------------------------------------------------ Lixeira (Recycle Bin)

    /// <summary>Digimon soltos (o mais recente primeiro). Dá para restaurar devolvendo os BIT que ele rendeu.</summary>
    public List<DigimonSalvo> lixeira = new List<DigimonSalvo>();
    public const int MaxLixeira = 50;

    /// <summary>Tira da Lixeira e volta para o Storage (devolve os BIT da soltura). null = deu certo; senão, o motivo.</summary>
    public string Restaurar(DigimonSalvo d)
    {
        if (d == null || !lixeira.Contains(d)) return "It isn't in the Recycle Bin anymore.";
        if (StorageCheio) return $"Storage is full ({colecao.Count}/{LimiteStorage}).";
        if (bits < BitsAoSoltar) return $"You need {BitsAoSoltar} BIT to restore it.";
        bits -= BitsAoSoltar;
        lixeira.Remove(d);
        colecao.Add(d);
        Salvar();
        return null;
    }

    /// <summary>Esvazia a Lixeira (some de vez).</summary>
    public void EsvaziarLixeira()
    {
        lixeira.Clear();
        Salvar();
    }

    public DigimonSalvo AdicionarNaColecao(string especie, int nivelDigimon)
    {
        var d = new DigimonSalvo
        {
            id = Guid.NewGuid().ToString("N").Substring(0, 12),
            especie = especie,
            nivel = Mathf.Clamp(nivelDigimon, 1, NivelMaximoDigimon),
            capturadoEm = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            nasceuEm = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        };
        CrescimentoDigimon.Garantir(d); // status de quem acabou de chegar (começo do estágio + o "nível" pedido)
        colecao.Add(d);
        Digidex.Registrar(this, especie, true);
        return d;
    }

    public void DefinirParceiro(DigimonSalvo d)
    {
        if (d == null || !colecao.Contains(d)) return;
        // O tempo até agora conta para o parceiro que sai; o que entra estava parado no Storage (só o HP voltou).
        CuidadoDigimon.Atualizar(Parceiro);
        CuidadoDigimon.Atualizar(d);
        parceiroId = d.id;
        Salvar();
    }

    // ------------------------------------------------------------ Experiência

    /// <summary>XP necessária para passar do nível <paramref name="n"/> para o próximo (jogador).</summary>
    public static int XpParaProximoNivel(int n) => 350 + (n - 1) * 225; // 1→2 = 350, +225 a cada nível

    /// <summary>Quanto do XP de Tamer de cada fonte o jogador ganha (1 = tudo; o ritmo de subir de nível fica no XpParaProximoNivel).</summary>
    public const float EscalaXpTamer = 1f;

    /// <summary>XP de Tamer de uma recompensa já com a <see cref="EscalaXpTamer"/> (use também no texto mostrado).</summary>
    public static int XpTamer(int valorBase) => valorBase <= 0 ? 0 : Mathf.Max(1, Mathf.RoundToInt(valorBase * EscalaXpTamer * EventosJogo.MultXp)); // (x bônus de evento)

    /// <summary>Dá XP ao jogador. Retorna quantos níveis subiu.</summary>
    public int GanharXp(int quantidade)
    {
        var subiu = 0;
        xp += Mathf.Max(0, quantidade);
        while (nivel < NivelMaximo && xp >= XpParaProximoNivel(nivel))
        {
            xp -= XpParaProximoNivel(nivel);
            nivel++;
            subiu++;
        }
        return subiu;
    }

}
