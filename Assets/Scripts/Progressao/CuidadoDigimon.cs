using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Treinos (nomes do Digimon Story): Offense = ATK, Defense = DEF, Speed = Agility (SPD), Brains = Mental (INT),
/// Physical = HP, Wisdom = SP, Spirit = Resolve (SPI: defesa contra técnicas de longe). Os nomes internos antigos ficam para não mudar o save.
/// </summary>
public enum StatusTreino { Offense, Defense, Speed, Brains, Physical, Wisdom, Spirit }

/// <summary>
/// Necessidades do Digimon no estilo V-Pet: fome, energia, humor, cocô e amizade.
/// Tudo muda com o tempo real, mesmo com o jogo fechado (a conta é feita ao abrir).
/// A amizade ajuda na batalha; o treino faz os status crescerem (CrescimentoDigimon).
/// </summary>
public static class CuidadoDigimon
{
    // Por hora de tempo real.
    private const float FomePorHora = 9f;
    // Energia: só volta dormindo, e o Digimon dorme quando o Tamer dorme (23h às 8h no relógio do celular).
    // Durante o dia só itens (Rest Pillow, cogumelos, frutas...) devolvem energia.
    private const float EnergiaPorHoraDormindo = 17f; // uma noite inteira (9 h) enche a barra
    public const int HoraDormir = 23, HoraAcordar = 8;
    private const float HumorPorHora = 4f;
    private const float HumorPorCocoPorHora = 4f;
    private const int SegundosEntreCocos = 3 * 3600;
    public const int MaxCocos = 4;
    public const float HpPorHora = 1f; // HP que volta sozinho fora de combate: cheio em 1 h
    // Ferimento ("Wound"): fica ferido depois de 3 derrotas (cada vitória desconta 1).
    public const int DerrotasParaFerir = 3;
    public const float HorasPorErroFerido = 12f;  // ferido por 12 h = 1 erro de cuidado
    // Prazos dos outros erros de cuidado (horas "valendo"; a noite anda mais devagar).
    private const float HorasPorErroFome = 12f;   // com fome zerada
    private const float HorasPorErroTriste = 12f; // com humor abaixo de 10
    private const float HorasPorErroSujeira = 12f; // com a sujeira no máximo
    private const float HumorPorHoraFerido = 3f;   // dói: o humor cai mais rápido
    // À noite (23h às 8h) o Digimon dorme: fome, tristeza e os erros de cuidado andam bem mais devagar,
    // para o Tamer não ser punido por dormir.
    public const float RitmoNoite = 0.3f;

    private static long Agora => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    /// <summary>Aplica o tempo que passou desde a última vez. Chame antes de mostrar ou usar as necessidades.</summary>
    public static void Atualizar(DigimonSalvo d)
    {
        if (d == null) return;
        var agora = Agora;
        if (d.ultimoCuidado <= 0 || d.ultimoCuidado > agora)
        {
            d.ultimoCuidado = agora;
            if (d.proximoCoco <= 0) d.proximoCoco = agora + SegundosEntreCocos;
            return;
        }
        var horasReais = (agora - d.ultimoCuidado) / 3600f;
        if (horasReais < 1f / 120f) return; // menos de 30 s: nada muda
        var desde = d.ultimoCuidado;
        d.ultimoCuidado = agora;
        // Horas "valendo": as da noite contam só RitmoNoite (ele está dormindo).
        var horas = HorasEfetivas(desde, agora);

        // No Storage (não é o parceiro) o Digimon fica "guardado": a fome, o humor e a sujeira param, não faz cocô e
        // não ganha erros de cuidado (nem pelo ferimento). Só o HP volta com o tempo e a energia descansa.
        var p = PerfilJogador.Atual;
        if (p != null && !string.IsNullOrEmpty(p.parceiroId) && d.id != p.parceiroId && p.colecao.Contains(d))
        {
            var parado = agora - desde;
            if (d.proximoCoco > 0) d.proximoCoco += parado;               // o relógio do cocô também para
            if (d.ferido && d.feridoDesde > 0) d.feridoDesde += parado;   // e o do ferimento
            d.vida = Mathf.Clamp01(d.vida + HpPorHora * horasReais);
            d.energia = Mathf.Clamp(d.energia + EnergiaPorHoraDormindo * HorasDeSono(desde, agora), 0f, 100f);
            return;
        }

        // Cocô: um a cada algumas horas (no máximo 4 acumulados).
        while (d.proximoCoco > 0 && d.proximoCoco <= agora && d.cocos < MaxCocos)
        {
            d.cocos++;
            d.proximoCoco += SegundosEntreCocos;
        }
        if (d.proximoCoco <= agora) d.proximoCoco = agora + SegundosEntreCocos;

        // Erros de cuidado (como no Digimon World): cada 12 h passadas com fome zerada, triste demais
        // ou com a sujeira acumulada no máximo contam um erro. Mudam o caminho da digivolução.
        var horasComFome = Mathf.Max(0f, horas - d.fome / FomePorHora);
        var horasTriste = d.humor < 10f ? horas : 0f;
        d.errosCuidado += Mathf.FloorToInt(horasComFome / HorasPorErroFome) + Mathf.FloorToInt(horasTriste / HorasPorErroTriste) +
                          (d.cocos >= MaxCocos ? Mathf.FloorToInt(horas / HorasPorErroSujeira) : 0);

        // Ferido: a cada 12 h sem cuidar do ferimento, mais um erro de cuidado.
        if (d.ferido)
        {
            var devidos = Mathf.FloorToInt(HorasEfetivas(d.feridoDesde, agora) / HorasPorErroFerido);
            if (devidos > d.errosPorFerida)
            {
                d.errosCuidado += devidos - d.errosPorFerida;
                d.errosPorFerida = devidos;
            }
        }

        // Fora de combate o HP volta devagar (os itens de cura aceleram).
        d.vida = Mathf.Clamp01(d.vida + HpPorHora * horasReais);

        d.fome = Mathf.Clamp(d.fome - FomePorHora * horas, 0f, 100f);
        d.energia = Mathf.Clamp(d.energia + EnergiaPorHoraDormindo * HorasDeSono(desde, agora), 0f, 100f);
        d.humor = Mathf.Clamp(d.humor - (HumorPorHora + d.cocos * HumorPorCocoPorHora + (d.fome < 20f ? 6f : 0f) + (d.ferido ? HumorPorHoraFerido : 0f)) * horas, 0f, 100f);
        // Abandonado triste e com fome por muito tempo: a amizade cai.
        if (d.humor < 15f && d.fome < 15f) d.amizade = Mathf.Max(0, d.amizade - Mathf.FloorToInt(horas));
    }

    /// <summary>Horas entre dois momentos (Unix) com as da noite valendo só <see cref="RitmoNoite"/>.</summary>
    public static float HorasEfetivas(long desdeUnix, long ateUnix)
    {
        if (ateUnix <= desdeUnix) return 0f;
        var reais = (ateUnix - desdeUnix) / 3600f;
        return reais - HorasDeSono(desdeUnix, ateUnix) * (1f - RitmoNoite);
    }

    /// <summary>Quantas horas reais, a partir de agora, até passarem <paramref name="efetivas"/> horas "valendo" (a noite anda mais devagar).</summary>
    public static double HorasReaisAte(double efetivas)
    {
        if (efetivas <= 0) return efetivas;
        var t = DateTime.Now;
        var reais = 0.0;
        for (var i = 0; i < 400 && efetivas > 1e-6; i++)
        {
            var noite = HoraDeDormir(t);
            // Até a próxima troca (23h ou 8h).
            var troca = t.Date.AddHours(noite ? HoraAcordar : HoraDormir);
            if (troca <= t) troca = troca.AddDays(1);
            var trecho = (troca - t).TotalHours;
            var ritmo = noite ? RitmoNoite : 1f;
            if (trecho * ritmo >= efetivas) return reais + efetivas / ritmo;
            reais += trecho;
            efetivas -= trecho * ritmo;
            t = troca;
        }
        return reais;
    }

    /// <summary>É hora de dormir (23h às 8h no relógio do celular)?</summary>
    public static bool HoraDeDormir(DateTime local) => local.Hour >= HoraDormir || local.Hour < HoraAcordar;

    public static bool HoraDeDormir() => HoraDeDormir(DateTime.Now);

    /// <summary>Quantas horas, entre dois momentos (Unix), caíram no horário de sono (23h às 8h, hora local).</summary>
    public static float HorasDeSono(long desdeUnix, long ateUnix)
    {
        if (ateUnix <= desdeUnix) return 0f;
        var ini = DateTimeOffset.FromUnixTimeSeconds(desdeUnix).LocalDateTime;
        var fim = DateTimeOffset.FromUnixTimeSeconds(ateUnix).LocalDateTime;
        var total = 0.0;
        // Cada noite vai das 23h de um dia às 8h do seguinte.
        for (var dia = ini.Date.AddDays(-1); dia <= fim.Date; dia = dia.AddDays(1))
        {
            var noiteIni = dia.AddHours(HoraDormir);
            var noiteFim = dia.AddDays(1).AddHours(HoraAcordar);
            var a = ini > noiteIni ? ini : noiteIni;
            var b = fim < noiteFim ? fim : noiteFim;
            if (b > a) total += (b - a).TotalHours;
        }
        return (float)total;
    }

    /// <summary>Horas (a partir de agora) até o Digimon acordar (8h). 0 se já está acordado.</summary>
    public static double HorasAteAcordar()
    {
        var agora = DateTime.Now;
        if (!HoraDeDormir(agora)) return 0;
        var acordar = agora.Date.AddHours(HoraAcordar);
        if (acordar <= agora) acordar = acordar.AddDays(1);
        return (acordar - agora).TotalHours;
    }

    /// <summary>Um aviso de cuidado previsto para daqui a algumas horas (notificação do celular).</summary>
    public struct AvisoCuidado
    {
        public string Id;
        public double Horas;
        public string Titulo, Texto;
    }

    /// <summary>
    /// Quando o parceiro vai precisar de algo, com as mesmas taxas do <see cref="Atualizar"/> (o jogo fechado continua
    /// contando): fome, tristeza, sujeira, ferimento e as boas notícias (HP cheio, energia cheia).
    /// </summary>
    public static System.Collections.Generic.List<AvisoCuidado> Previsao(DigimonSalvo d, string nome)
    {
        var lista = new System.Collections.Generic.List<AvisoCuidado>();
        if (d == null) return lista;
        Atualizar(d);
        void Avisar(string id, double horas, string titulo, string texto) =>
            lista.Add(new AvisoCuidado { Id = id, Horas = Math.Max(horas, 0.25), Titulo = titulo, Texto = texto });

        // Fome: pede comida abaixo de 25; em 0 começa a contar erro de cuidado.
        var horasFome = HorasReaisAte((d.fome - 25f) / FomePorHora);
        Avisar("fome", horasFome, $"{nome} is hungry!", "Your partner is asking for food. Open the game and feed it.");
        var horasFaminto = HorasReaisAte(d.fome / FomePorHora);
        if (horasFaminto > horasFome + 1f)
            Avisar("faminto", horasFaminto, $"{nome} is starving!", "Feed it soon or it will count as a care mistake.");

        // Humor: abaixo de 20 ele fica emburrado.
        var quedaHumor = HumorPorHora + d.cocos * HumorPorCocoPorHora + (d.ferido ? HumorPorHoraFerido : 0f);
        if (d.humor > 20f)
            Avisar("humor", HorasReaisAte((d.humor - 20f) / quedaHumor), $"{nome} is feeling lonely", "Come play with your partner to cheer it up.");

        // Sujeira: o primeiro cocô e quando a sujeira chega no máximo (aí também vira erro de cuidado).
        var agora = Agora;
        if (d.cocos == 0 && d.proximoCoco > agora)
            Avisar("coco", (d.proximoCoco - agora) / 3600.0, $"{nome} made a mess!", "Time to clean up after your partner.");
        var faltam = MaxCocos - d.cocos;
        if (faltam > 0 && d.proximoCoco > agora)
            Avisar("sujo", (d.proximoCoco - agora) / 3600.0 + (faltam - 1) * SegundosEntreCocos / 3600.0,
                $"{nome}'s place is a mess!", "The mess is piling up. Clean it before it becomes a care mistake.");

        // Ferido: lembra um pouco antes de contar o próximo erro de cuidado.
        if (d.ferido)
        {
            var faltaErro = (d.errosPorFerida + 1) * HorasPorErroFerido - HorasEfetivas(d.feridoDesde, agora);
            Avisar("ferido", HorasReaisAte(faltaErro) - 0.5, $"{nome} is still wounded",
                "Use a Bandage or Medicine before it becomes a care mistake.");
        }

        // Boas notícias.
        if (d.vida < 0.99f)
            Avisar("hp", (1f - d.vida) / HpPorHora, $"{nome} is fully healed!", "HP is full again. Ready for battle!");
        // Energia só volta dormindo: avisa quando ele acorda (8h) depois de recarregar.
        if (d.energia < 60f)
        {
            var agoraLocal = DateTime.Now;
            var acordar = agoraLocal.Date.AddHours(HoraAcordar);
            if (acordar <= agoraLocal) acordar = acordar.AddDays(1);
            Avisar("energia", (acordar - agoraLocal).TotalHours, $"{nome} woke up full of energy!", "Your partner slept well and is ready to train.");
        }

        // Digivolução: quando acabar o tempo do estágio.
        if (d.Ficha != null && Digivolucao.HorasNoEstagio(d.Ficha) > 0f && !Digivolucao.ChegouAHora(d))
            Avisar("digivolucao", Digivolucao.HorasNoEstagio(d.Ficha) - Digivolucao.HorasNoEstagioAtual(d),
                $"{nome} is about to digivolve!", "Open the game to see what your partner becomes.");

        // Saudade: um dia sem abrir o jogo.
        Avisar("saudade", 24.0, $"{nome} misses you", "Your partner is waiting for you in the Digital World.");
        return lista;
    }

    /// <summary>O parceiro precisa de atenção? (mostra um aviso na foto da HUD)</summary>
    public static bool PrecisaDeAtencao(DigimonSalvo d)
    {
        if (d == null) return false;
        Atualizar(d);
        // (energia baixa não conta: de dia ela só volta com itens, e à noite ele dorme sozinho)
        return d.fome < 30f || d.humor < 30f || d.cocos > 0 || d.ferido;
    }

    /// <summary>HP máximo do Digimon (o mesmo da batalha).</summary>
    public static int HpMaximo(DigimonSalvo d)
    {
        var f = d?.Ficha;
        return f != null ? Mathf.Max(1, new Digimon(d).MaxHp) : 100;
    }

    /// <summary>HP atual (o que sobrou da última luta).</summary>
    public static int HpAtual(DigimonSalvo d) => d == null ? 0 : Mathf.RoundToInt(Mathf.Clamp01(d.vida) * HpMaximo(d));

    /// <summary>Recupera um valor fixo de HP (itens de cura). Retorna quanto subiu.</summary>
    public static int RecuperarHp(DigimonSalvo d, int hp)
    {
        if (d == null || hp <= 0) return 0;
        var max = HpMaximo(d);
        var antes = HpAtual(d);
        var depois = Mathf.Min(max, antes + hp);
        d.vida = depois / (float)max;
        return depois - antes;
    }

    /// <summary>Cura o ferimento (Bandage ou Medicine). false se ele não estava ferido.</summary>
    public static bool Curar(DigimonSalvo d)
    {
        if (d == null || !d.ferido) return false;
        Atualizar(d); // conta os erros até agora antes de curar
        d.ferido = false;
        d.derrotasSeguidas = 0;
        d.errosPorFerida = 0;
        Mudar(ref d.humor, 10f);
        return true;
    }

    public static void Amizade(DigimonSalvo d, int quanto) => d.amizade = Mathf.Clamp(d.amizade + quanto, 0, 100);

    public static void Mudar(ref float valor, float quanto) => valor = Mathf.Clamp(valor + quanto, 0f, 100f);

    // ------------------------------------------------------------ Ações

    public enum ResultadoComida { Comeu, Cheio, SemComida }

    /// <summary>Última comida que o parceiro comeu (o balão "Yum!" da Care mostra o ícone dela).</summary>
    public static string UltimaComida = Itens.Meat;

    /// <summary>Quantas comidas há na Bag (todas as do tipo Comida).</summary>
    public static int ComidasNaBag(PerfilJogador p) =>
        p.itens.Where(i => Itens.Buscar(i.id)?.Categoria == CategoriaItem.Comida).Sum(i => i.quantidade);

    /// <summary>
    /// Botão Feed da Care: dá um Meat da Bag (ou, sem Meat, a comida mais simples que houver). O cocô vem logo depois.
    /// </summary>
    public static ResultadoComida Alimentar(PerfilJogador p, DigimonSalvo d)
    {
        if (Cheio(d)) return ResultadoComida.Cheio; // cheio: recusa antes de escolher a comida (nada é gasto)
        var comida = p.Quantidade(Itens.Meat) > 0 ? Itens.Buscar(Itens.Meat)
            : p.itens.Select(i => Itens.Buscar(i.id)).Where(x => x != null && x.Categoria == CategoriaItem.Comida && x.Humor >= 0f)
                .OrderBy(x => x.Peso > 0 ? 1f / x.Peso : 99f).FirstOrDefault()
              ?? p.itens.Select(i => Itens.Buscar(i.id)).FirstOrDefault(x => x != null && x.Categoria == CategoriaItem.Comida);
        if (comida == null) return ResultadoComida.SemComida;
        var r = Comer(p, d, comida);
        if (r == ResultadoComida.Comeu) p.Salvar();
        return r;
    }

    /// <summary>A partir desta fome (0 a 100) ele está cheio: recusa a comida e ela NÃO é gasta.</summary>
    public const float LimiteCheio = 80f;

    public static bool Cheio(DigimonSalvo d)
    {
        Atualizar(d);
        return d.fome >= LimiteCheio;
    }

    /// <summary>Come uma comida da Bag (gasta 1): fome, humor, energia, amizade e às vezes status. Cheio: não come nem gasta.</summary>
    /// <summary>O que a última comida mudou de verdade ("Hunger +35 · Energy +10 · SPD +2"), já com os limites das barras.</summary>
    public static string UltimoEfeito = "";

    /// <summary>"+12" / "-5" para as mensagens de efeito.</summary>
    private static string Sinal(int v) => v > 0 ? "+" + v : v.ToString();

    public static ResultadoComida Comer(PerfilJogador p, DigimonSalvo d, DefinicaoItem comida)
    {
        if (Cheio(d)) return ResultadoComida.Cheio;
        if (!p.GastarItem(comida.Id)) return ResultadoComida.SemComida;
        var estavaComFome = d.fome < 60f;
        float fome0 = d.fome, humor0 = d.humor, energia0 = d.energia;
        var amizade0 = d.amizade;
        Mudar(ref d.fome, comida.Fome);
        Mudar(ref d.humor, comida.Humor);
        Mudar(ref d.energia, comida.Energia);
        if (estavaComFome && comida.Humor >= 0f) Amizade(d, 1);
        if (comida.Amizade != 0) Amizade(d, comida.Amizade);
        var efeitos = new List<string>();
        void Barra(string nome, float antes, float depois)
        {
            var dif = Mathf.RoundToInt(depois) - Mathf.RoundToInt(antes);
            if (dif != 0) efeitos.Add($"{nome} {Sinal(dif)}");
        }
        Barra("Hunger", fome0, d.fome);
        Barra("Mood", humor0, d.humor);
        Barra("Energy", energia0, d.energia);
        if (d.amizade != amizade0) efeitos.Add($"Friendship {Sinal(d.amizade - amizade0)}");
        if (comida.Treino.HasValue && comida.PontosTreino > 0)
        {
            var subiu = SomarTreino(d, comida.Treino.Value, comida.PontosTreino);
            efeitos.Add(subiu > 0 ? $"{Sigla(comida.Treino.Value)} +{subiu}" : $"{Sigla(comida.Treino.Value)} trained");
        }
        if (comida.PontosTodos > 0)
        {
            for (var s = 0; s < CrescimentoDigimon.N; s++) CrescimentoDigimon.Crescer(d, s, comida.PontosTodos);
            efeitos.Add("all stats trained");
        }
        UltimoEfeito = string.Join("  ·  ", efeitos);
        var agora = Agora;
        if (d.proximoCoco > agora + 1800) d.proximoCoco = agora + 1800; // comeu: cocô em até 30 min
        UltimaComida = comida.Id;
        Missoes.RegistrarAlimentar();
        return ResultadoComida.Comeu;
    }

    /// <summary>
    /// Soma pontos de treino num status (comida, chips, manual), com a mesma regra do treino (talento, rendimento e
    /// teto do estágio). Retorna quanto o status subiu na luta.
    /// </summary>
    public static int SomarTreino(DigimonSalvo d, StatusTreino s, int pontos)
    {
        var i = CrescimentoDigimon.DoTreino(s);
        var antes = CrescimentoDigimon.Status(d)[i];
        CrescimentoDigimon.Crescer(d, i, pontos);
        return CrescimentoDigimon.DiferencaNaLuta(d, i, antes);
    }

    /// <summary>Carinho. Rende menos se repetido em seguida (<paramref name="repeticao"/> = carinhos recentes).</summary>
    public static int Carinho(DigimonSalvo d, int repeticao)
    {
        Atualizar(d);
        var fator = Mathf.Max(0f, 1f - repeticao * 0.25f);
        Mudar(ref d.humor, 8f * fator);
        var ganho = repeticao < 2 && d.humor > 30f ? 1 : 0;
        Amizade(d, ganho);
        return ganho;
    }

    public static int Limpar(DigimonSalvo d)
    {
        Atualizar(d);
        var havia = d.cocos;
        if (havia == 0) return 0;
        d.cocos = 0;
        Mudar(ref d.humor, 5f * havia);
        Amizade(d, 1);
        return havia;
    }

    /// <summary>Pode treinar? Retorna o motivo se não puder.</summary>
    public static string PodeTreinar(DigimonSalvo d)
    {
        Atualizar(d);
        if (d.energia < 20f) return "is too tired to train";
        if (d.fome < 15f) return "is too hungry to train";
        if (d.humor < 15f) return "doesn't want to train right now (feeling sad)";
        return null;
    }

    /// <summary>
    /// Fim de um treino (estilo academia do Next Order): o status do treino sobe e o vizinho sobe a metade
    /// (CrescimentoDigimon). Gasta energia e fome. Retorna os status de antes (para mostrar o que subiu).
    /// </summary>
    public static float[] Treinar(DigimonSalvo d, StatusTreino s, int pontos)
    {
        Atualizar(d);
        Mudar(ref d.energia, -20f);
        Mudar(ref d.fome, -10f);
        var antes = CrescimentoDigimon.Copia(d);
        CrescimentoDigimon.Crescer(d, CrescimentoDigimon.DoTreino(s), pontos);
        CrescimentoDigimon.Crescer(d, CrescimentoDigimon.VizinhoDoTreino(s), pontos * 0.5f);
        if (pontos >= 6) { Mudar(ref d.humor, 5f); Amizade(d, 1); }
        else if (pontos <= 1) Mudar(ref d.humor, -4f);
        Missoes.RegistrarTreino();
        return antes;
    }

    /// <summary>Quanto do caminho do estágio o status do treino já andou (0 a 100; 100 = no teto).</summary>
    public static int Treino(DigimonSalvo d, StatusTreino s) =>
        Mathf.RoundToInt(CrescimentoDigimon.Progresso(d, CrescimentoDigimon.DoTreino(s)) * 100f);

    /// <summary>O status do treino já chegou ao teto do estágio?</summary>
    public static bool NoTeto(DigimonSalvo d, StatusTreino s) => CrescimentoDigimon.NoTeto(d, CrescimentoDigimon.DoTreino(s));

    /// <summary>
    /// Batalha dá fome (energia só é gasta nos treinos); vencer alegra, perder entristece. Muitas derrotas deixam o
    /// Digimon ferido. Retorna true se ele acabou de ficar ferido.
    /// </summary>
    public static bool DepoisDaBatalha(DigimonSalvo d, bool venceu)
    {
        if (d == null) return false;
        Atualizar(d);
        Mudar(ref d.fome, -8f);
        Mudar(ref d.humor, venceu ? 8f : -6f);
        if (venceu)
        {
            Amizade(d, 1);
            d.derrotasSeguidas = Mathf.Max(0, d.derrotasSeguidas - 1);
            return false;
        }
        d.derrotasSeguidas++;
        if (d.ferido || d.derrotasSeguidas < DerrotasParaFerir) return false;
        d.ferido = true;
        d.feridoDesde = Agora;
        d.errosPorFerida = 0;
        return true;
    }

    // ------------------------------------------------------------ Textos

    /// <summary>Nome do treino (estilo Digimon Story).</summary>
    public static string Nome(StatusTreino s)
    {
        switch (s)
        {
            case StatusTreino.Offense: return "Offense";
            case StatusTreino.Defense: return "Defense";
            case StatusTreino.Speed: return "Agility";
            case StatusTreino.Physical: return "Physical";
            case StatusTreino.Wisdom: return "Wisdom";
            case StatusTreino.Spirit: return "Resolve";
            default: return "Mental";
        }
    }

    /// <summary>Sigla do status que o treino melhora (HP, ATK, DEF, INT, SPI, SPD).</summary>
    public static string Sigla(StatusTreino s)
    {
        switch (s)
        {
            case StatusTreino.Offense: return "ATK";
            case StatusTreino.Defense: return "DEF";
            case StatusTreino.Speed: return "SPD";
            case StatusTreino.Physical: return "HP";
            case StatusTreino.Wisdom: return "SP";
            case StatusTreino.Spirit: return "SPI";
            default: return "INT";
        }
    }

    /// <summary>
    /// Cor de cada treino (botões de treino): HP amarelo, SP roxo, ATK vermelho, DEF preto, INT azul, SPI cinza e
    /// SPD verde.
    /// </summary>
    public static Color Cor(StatusTreino s)
    {
        switch (s)
        {
            case StatusTreino.Physical: return new Color32(0xF2, 0xC1, 0x1D, 0xFF); // amarelo
            case StatusTreino.Wisdom: return new Color32(0x8E, 0x44, 0xD9, 0xFF);   // roxo
            case StatusTreino.Offense: return new Color32(0xE0, 0x3A, 0x3A, 0xFF);  // vermelho
            case StatusTreino.Defense: return new Color32(0x26, 0x28, 0x2E, 0xFF);  // preto
            case StatusTreino.Brains: return new Color32(0x1F, 0x6F, 0xE0, 0xFF);   // azul
            case StatusTreino.Spirit: return new Color32(0x8A, 0x8F, 0x98, 0xFF);   // cinza
            default: return new Color32(0x2E, 0xAD, 0x4B, 0xFF);                    // verde (SPD)
        }
    }

    public static string NivelAmizade(int a) =>
        a >= 90 ? "Best friends" : a >= 60 ? "Very close" : a >= 30 ? "Friends" : a >= 10 ? "Getting to know each other" : "Wary";
}
