using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Digivolução no estilo Digimon World, seguindo as árvores oficiais da franquia.
///
/// - As linhas vêm de Resources/Digivolucao/arvore.txt ("Origem -> Destino1, Destino2..."), montado a partir
///   das listas "Evolves To" do Wikimon, só com os Digimon que existem no jogo. O primeiro destino é a linha
///   principal (anime / V-Pet). O arquivo pode ser editado à mão.
/// - Fresh -> In-Training -> Rookie -> Champion -> Ultimate -> Mega pelo TEMPO no estágio (estilo Next Order; não
///   há nível): <see cref="HorasNoEstagio"/>.
/// - Bebês seguem a linha principal, a menos que o Tamer treine o status de outra opção.
/// - Do Rookie em diante, cada caminho pede status mínimos (quanto do caminho do estágio o status que combina com o
///   Digimon de destino já andou; obrigatório), amizade e poucos erros de cuidado (basta um dos dois).
/// - Formas de "mau cuidado" (Numemon, Sukamon, SkullGreymon...) só saem com muitos erros de cuidado.
///   Se nenhum caminho de Champion for cumprido até 1,5x o tempo do estágio, vira Numemon (ou Sukamon).
/// - Quem não tiver linha no arquivo digivolve para um Digimon do próximo estágio com o mesmo elemento.
/// </summary>
public static class Digivolucao
{
    private enum Tipo { Livre, Bom, Ruim }

    private class Caminho
    {
        public string Para;
        public Tipo Tipo;
        public StatusTreino? Foco;
        public int Ordem; // 0 = linha principal
    }

    /// <summary>Formas que aparecem por descuido (os Digimon "errados" dos V-Pets e do Digimon World).</summary>
    private static readonly HashSet<string> Ruins = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "Numemon", "Sukamon", "Nanimon", "Geremon", "PlatinumSukamon", "GoldNumemon", "SkullGreymon",
        "BlackKingNumemon", "ShellNumemon"
    };

    // ------------------------------------------------------------ Árvore (arquivo)

    private static Dictionary<string, List<string>> _arvore;

    private static Dictionary<string, List<string>> Arvore
    {
        get
        {
            if (_arvore != null) return _arvore;
            _arvore = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var texto = Resources.Load<TextAsset>("Digivolucao/arvore");
            if (texto == null) return _arvore;
            foreach (var bruta in texto.text.Split('\n'))
            {
                var linha = bruta.Trim();
                if (linha.Length == 0 || linha.StartsWith("#")) continue;
                var partes = linha.Split(new[] { "->" }, 2, StringSplitOptions.None);
                if (partes.Length < 2) continue;
                var destinos = partes[1].Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
                _arvore[CatalogoDigimon.Normalizar(partes[0])] = destinos;
            }
            return _arvore;
        }
    }

    /// <summary>Os destinos oficiais de uma espécie (para mostrar numa tela de evolução, por exemplo).</summary>
    public static IReadOnlyList<string> DestinosOficiais(DigimonBase ficha) =>
        ficha != null && Arvore.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var l) ? l : (IReadOnlyList<string>)Array.Empty<string>();

    // ------------------------------------------------------------ Regras

    /// <summary>Horas que o Digimon precisa passar no estágio atual para digivolver (0 = não digivolve mais).</summary>
    public static float HorasNoEstagio(DigimonStage atual)
    {
        switch (atual)
        {
            case DigimonStage.Fresh: return 0.25f;   // 15 min
            case DigimonStage.InTraining: return 2f;
            case DigimonStage.Rookie: return 24f;    // 1 dia
            case DigimonStage.Champion:
            case DigimonStage.Armor: return 72f;     // 3 dias
            case DigimonStage.Ultimate: return 144f; // 6 dias
            default: return 0f;
        }
    }

    /// <summary>Sem cumprir nenhum caminho de Champion, vira Numemon/Sukamon depois de 1,5x o tempo do estágio.</summary>
    private const float TempoParaFalhar = 1.5f;

    /// <summary>Horas desde que chocou ou digivolveu.</summary>
    public static float HorasNoEstagioAtual(DigimonSalvo d) =>
        (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (d.nasceuEm > 0 ? d.nasceuEm : d.capturadoEm)) / 3600f;

    /// <summary>Quanto do tempo do estágio já passou (0 a 1; 1 também no estágio final).</summary>
    public static float FracaoTempo(DigimonSalvo d)
    {
        var ficha = d?.Ficha;
        if (ficha == null) return 0f;
        var h = HorasNoEstagio(ficha.Stage);
        return h <= 0f ? 1f : Mathf.Clamp01(HorasNoEstagioAtual(d) / h);
    }

    /// <summary>"Digivolves in 5h 20m" / "Time to digivolve" / "Final stage".</summary>
    public static string TextoTempo(DigimonSalvo d)
    {
        var ficha = d?.Ficha;
        if (ficha == null) return "";
        var h = HorasNoEstagio(ficha.Stage);
        if (h <= 0f) return "Final stage";
        var falta = h - HorasNoEstagioAtual(d);
        if (falta <= 0f) return "Time to digivolve";
        if (falta >= 24f) return $"Digivolves in {Mathf.FloorToInt(falta / 24f)}d {Mathf.FloorToInt(falta % 24f)}h";
        if (falta >= 1f) return $"Digivolves in {Mathf.FloorToInt(falta)}h {Mathf.FloorToInt(falta * 60f % 60f)}m";
        return $"Digivolves in {Mathf.CeilToInt(falta * 60f)}m";
    }

    private static DigimonStage? Proximo(DigimonStage e)
    {
        switch (e)
        {
            case DigimonStage.Fresh: return DigimonStage.InTraining;
            case DigimonStage.InTraining: return DigimonStage.Rookie;
            case DigimonStage.Rookie: return DigimonStage.Champion;
            case DigimonStage.Champion:
            case DigimonStage.Armor: return DigimonStage.Ultimate;
            case DigimonStage.Ultimate: return DigimonStage.Mega;
            default: return null;
        }
    }

    private static bool MesmoNivel(DigimonStage a, DigimonStage b) =>
        a == b || (a == DigimonStage.Armor && b == DigimonStage.Champion) || (a == DigimonStage.Champion && b == DigimonStage.Armor);

    // Exigências dos caminhos "bons", pelo estágio de destino. Status: % do caminho do estágio atual (começo → teto).
    private static int TreinoMin(DigimonStage e) => e <= DigimonStage.Champion || e == DigimonStage.Armor ? 40 : e == DigimonStage.Ultimate ? 50 : 60;
    private static int AmizadeMin(DigimonStage e) => e <= DigimonStage.Champion || e == DigimonStage.Armor ? 20 : e == DigimonStage.Ultimate ? 45 : 75;
    private static int ErrosMax(DigimonStage e) => e <= DigimonStage.Champion || e == DigimonStage.Armor ? 3 : e == DigimonStage.Ultimate ? 5 : 8;
    private const int ErrosParaRuim = 5;

    /// <summary>Hora de digivolver? Tempo no estágio.</summary>
    public static bool ChegouAHora(DigimonSalvo d)
    {
        var ficha = d?.Ficha;
        if (ficha == null) return false;
        var h = HorasNoEstagio(ficha.Stage);
        return h > 0f && HorasNoEstagioAtual(d) >= h;
    }

    /// <summary>Para quem o Digimon digivolve agora, ou null se ainda não é hora / nenhum caminho foi cumprido.</summary>
    public static DigimonBase Verificar(DigimonSalvo d)
    {
        if (!ChegouAHora(d)) return null;
        return Escolher(d, out _);
    }

    private static DigimonBase Escolher(DigimonSalvo d, out string motivo)
    {
        motivo = null;
        var ficha = d.Ficha;
        var alvo = Proximo(ficha.Stage);
        if (alvo == null) return null;

        DigimonBase melhor = null;
        var melhorNota = -1f;
        foreach (var c in Caminhos(ficha, alvo.Value))
        {
            var destino = CatalogoDigimon.Buscar(c.Para);
            if (destino == null || destino.Prefab == null || !MesmoNivel(destino.Stage, alvo.Value)) continue;
            var nota = Nota(d, c, destino.Stage);
            if (nota > melhorNota) { melhorNota = nota; melhor = destino; }
        }

        if (melhor != null && melhorNota >= 0.66f) return melhor;

        // Sem caminho cumprido: espera mais um pouco; depois disso, Champion vira Numemon (ou Sukamon).
        if (alvo == DigimonStage.Champion && HorasNoEstagioAtual(d) >= HorasNoEstagio(ficha.Stage) * TempoParaFalhar)
        {
            var falha = d.errosCuidado >= 8 ? CatalogoDigimon.Buscar("Sukamon") : CatalogoDigimon.Buscar("Numemon");
            if (falha != null) return falha;
        }
        motivo = Falta(d, alvo.Value);
        return null;
    }

    private static float Nota(DigimonSalvo d, Caminho c, DigimonStage destino)
    {
        var desempate = -c.Ordem * 0.001f; // na dúvida, a linha principal
        var principal = MaisTreinado(d, out var maiorTreino);
        // Caminho alternativo "especializado": o status dele é o mais treinado do parceiro.
        var especializado = c.Ordem > 0 && c.Foco.HasValue && c.Foco.Value == principal;
        var treinoFoco = c.Foco.HasValue ? CuidadoDigimon.Treino(d, c.Foco.Value) : 0;
        switch (c.Tipo)
        {
            case Tipo.Livre:
                // Bebês: seguem a linha principal; treinar bastante o status de outra opção muda o caminho.
                if (c.Ordem == 0) return 0.7f + 0.01f;
                return especializado && treinoFoco >= 10 ? 0.7f + 0.01f + treinoFoco / 1000f + desempate : 0.7f + desempate;
            case Tipo.Ruim:
                return d.errosCuidado >= ErrosParaRuim ? 0.8f + desempate : 0f;
            default:
                // Maltratado demais: nenhum caminho "bom" (vira a forma de descuido ou Numemon/Sukamon).
                if (d.errosCuidado > ErrosMax(destino) + 2) return 0f;
                // Status mínimos (obrigatório) + amizade e poucos erros (basta um dos dois).
                // Linha principal: qualquer status serve. Alternativas: o status delas tem que ser o mais treinado.
                var status = c.Ordem == 0 ? maiorTreino >= TreinoMin(destino) : especializado && treinoFoco >= TreinoMin(destino);
                var ok = 0;
                if (d.amizade >= AmizadeMin(destino)) ok++;
                if (d.errosCuidado <= ErrosMax(destino)) ok++;
                if (!status) return ok * 0.2f + desempate; // não chega a 0,66
                var nota = (1 + ok) / 3f + desempate;
                // Quem se especializou muito num status desvia da linha principal para a alternativa dele.
                if (especializado && treinoFoco >= (TreinoMin(destino) + 100) / 2) nota += 0.01f;
                return nota;
        }
    }

    /// <summary>Caminhos: os da árvore oficial; sem linha, os do próximo estágio com o mesmo elemento.</summary>
    private static IEnumerable<Caminho> Caminhos(DigimonBase ficha, DigimonStage alvo)
    {
        var bebe = alvo <= DigimonStage.Rookie;
        if (Arvore.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var lista) && lista.Count > 0)
        {
            // Cada alternativa fica com um status diferente (o que mais combina com ela que ainda estiver livre),
            // para que treinar qualquer status leve a algum desvio da linha principal.
            var usados = new HashSet<StatusTreino>();
            var caminhos = new List<Caminho>();
            for (var i = 0; i < lista.Count; i++)
            {
                var nome = lista[i];
                var ruim = Ruins.Contains(nome.Replace(" ", "")) && !bebe;
                StatusTreino? foco = null;
                if (i > 0 && !ruim)
                {
                    var preferido = FocoDe(CatalogoDigimon.Buscar(nome)) ?? StatusTreino.Offense;
                    foco = preferido;
                    if (usados.Contains(preferido))
                        foreach (StatusTreino s in Enum.GetValues(typeof(StatusTreino)))
                            if (!usados.Contains(s)) { foco = s; break; }
                    usados.Add(foco.Value);
                }
                caminhos.Add(new Caminho { Para = nome, Ordem = i, Tipo = ruim ? Tipo.Ruim : bebe ? Tipo.Livre : Tipo.Bom, Foco = foco });
            }
            return caminhos;
        }

        var mesmos = CatalogoDigimon.Todos.Distinct()
            .Where(f => f != null && f.Prefab != null && MesmoNivel(f.Stage, alvo) && f.Atribute == ficha.Atribute && !Ruins.Contains(f.name))
            .OrderBy(f => f.name, StringComparer.Ordinal).ToList();
        if (mesmos.Count == 0)
            mesmos = CatalogoDigimon.Todos.Distinct().Where(f => f != null && f.Prefab != null && MesmoNivel(f.Stage, alvo) && !Ruins.Contains(f.name))
                .OrderBy(f => f.name, StringComparer.Ordinal).ToList();
        if (mesmos.Count == 0) return Array.Empty<Caminho>();
        var inicio = (int)((uint)ficha.name.GetHashCode() % (uint)mesmos.Count);
        return Enumerable.Range(0, Mathf.Min(3, mesmos.Count)).Select(i =>
        {
            var f = mesmos[(inicio + i) % mesmos.Count];
            return new Caminho { Para = f.name, Ordem = i, Tipo = bebe ? Tipo.Livre : Tipo.Bom, Foco = FocoDe(f) };
        });
    }

    // ------------------------------------------------------------ Digidex (consulta das regras)

    /// <summary>Um caminho de digivolução com o requisito escrito para o jogador.</summary>
    public struct InfoCaminho
    {
        public DigimonBase Destino;
        public string Requisito;
        public bool Principal;
        public bool Ruim;
    }

    /// <summary>Para quem esta espécie pode digivolver e o que cada caminho pede (as mesmas regras de <see cref="Verificar"/>).</summary>
    public static List<InfoCaminho> CaminhosDe(DigimonBase ficha)
    {
        var lista = new List<InfoCaminho>();
        if (ficha == null) return lista;
        var alvo = Proximo(ficha.Stage);
        if (alvo == null) return lista;
        foreach (var c in Caminhos(ficha, alvo.Value))
        {
            var destino = CatalogoDigimon.Buscar(c.Para);
            if (destino == null || destino.Prefab == null || !MesmoNivel(destino.Stage, alvo.Value)) continue;
            if (lista.Exists(i => i.Destino == destino)) continue;
            string req;
            var e = destino.Stage;
            var cuidado = $"friendship {AmizadeMin(e)}+ or at most {ErrosMax(e)} care mistakes";
            switch (c.Tipo)
            {
                case Tipo.Livre:
                    req = c.Ordem == 0 || !c.Foco.HasValue ? "Main line: just raise it well."
                        : $"Train {CuidadoDigimon.Sigla(c.Foco.Value)} the most (10+ points).";
                    break;
                case Tipo.Ruim:
                    req = $"Bad care: {ErrosParaRuim}+ care mistakes.";
                    break;
                default:
                    req = c.Ordem == 0 || !c.Foco.HasValue
                        ? $"Any stat at {TreinoMin(e)}% of its limit, and {cuidado}."
                        : $"{CuidadoDigimon.Sigla(c.Foco.Value)} as the most trained stat, at {TreinoMin(e)}%, and {cuidado}.";
                    break;
            }
            lista.Add(new InfoCaminho { Destino = destino, Requisito = req, Principal = c.Ordem == 0, Ruim = c.Tipo == Tipo.Ruim });
        }
        // Rookie sem nenhum caminho cumprido a tempo vira Numemon (ou Sukamon com muitos erros).
        if (alvo == DigimonStage.Champion)
        {
            foreach (var (nome, req) in new[] { ("Numemon", "If no path is met by 1.5x the stage time."), ("Sukamon", "Same as Numemon, with 8+ care mistakes.") })
            {
                var f = CatalogoDigimon.Buscar(nome);
                if (f != null && f.Prefab != null && !lista.Exists(i => i.Destino == f))
                    lista.Add(new InfoCaminho { Destino = f, Requisito = req, Ruim = true });
            }
        }
        return lista;
    }

    private static Dictionary<string, List<DigimonBase>> _origens;

    /// <summary>De quem esta espécie pode digivolver (procura em todos os caminhos; calculado uma vez).</summary>
    public static List<DigimonBase> OrigensDe(DigimonBase ficha)
    {
        if (ficha == null) return new List<DigimonBase>();
        if (_origens == null)
        {
            _origens = new Dictionary<string, List<DigimonBase>>(StringComparer.OrdinalIgnoreCase);
            foreach (var origem in CatalogoDigimon.Todos.Distinct())
            {
                if (origem == null || origem.Prefab == null) continue;
                foreach (var c in CaminhosDe(origem))
                {
                    var chave = CatalogoDigimon.Normalizar(c.Destino.name);
                    if (!_origens.TryGetValue(chave, out var l)) _origens[chave] = l = new List<DigimonBase>();
                    if (!l.Contains(origem)) l.Add(origem);
                }
            }
        }
        return _origens.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var r) ? r : new List<DigimonBase>();
    }

    /// <summary>"Digivolves after 1 day in this stage" (ou "Final stage").</summary>
    public static string TextoTempoDoEstagio(DigimonStage e)
    {
        var h = HorasNoEstagio(e);
        if (h <= 0f) return "Final stage";
        var t = h >= 24f ? $"{h / 24f:0.#} day{(h >= 48f ? "s" : "")}" : h >= 1f ? $"{h:0.#} h" : $"{h * 60f:0} min";
        return $"Digivolves after {t} in this stage";
    }

    /// <summary>O status que o Tamer mais treinou neste Digimon.</summary>
    private static StatusTreino MaisTreinado(DigimonSalvo d, out int valor)
    {
        var melhor = StatusTreino.Offense;
        valor = -1;
        foreach (StatusTreino s in Enum.GetValues(typeof(StatusTreino)))
        {
            var v = CuidadoDigimon.Treino(d, s);
            if (v > valor) { valor = v; melhor = s; }
        }
        return melhor;
    }

    /// <summary>O status que combina com um Digimon: o mais forte dele, comparado com valores típicos.</summary>
    private static StatusTreino? FocoDe(DigimonBase f)
    {
        if (f == null) return null;
        var atk = f.Attack / 46f;
        var def = f.Defense / 36f;
        var inte = f.Inteligence / 32f;
        var spd = f.SpecialDefense / 42f;
        var hp = f.MaxHp / 450f * 0.95f; // HP alto de verdade (empate fica com os outros)
        var maior = Mathf.Max(atk, def, inte, spd, hp);
        if (maior == hp) return StatusTreino.Physical;
        if (maior == atk) return StatusTreino.Offense;
        if (maior == spd) return StatusTreino.Speed;
        if (maior == inte) return StatusTreino.Brains;
        return StatusTreino.Defense;
    }

    /// <summary>O que falta para a linha principal (texto curto).</summary>
    private static string Falta(DigimonSalvo d, DigimonStage destino)
    {
        var faltas = new List<string>();
        MaisTreinado(d, out var maior);
        if (maior < TreinoMin(destino)) faltas.Add($"a stat at {TreinoMin(destino)}% of its limit");
        if (d.amizade < AmizadeMin(destino) && d.errosCuidado > ErrosMax(destino)) faltas.Add("more friendship or better care");
        return faltas.Count > 0 ? "it needs " + string.Join(" and ", faltas) : "it needs more training";
    }

    /// <summary>Dica para a tela de cuidado: quando e como vai digivolver.</summary>
    public static string Dica(DigimonSalvo d)
    {
        var ficha = d?.Ficha;
        if (ficha == null) return "";
        if (HorasNoEstagio(ficha.Stage) <= 0f) return "Final stage";
        if (!ChegouAHora(d)) return TextoTempo(d);
        return Escolher(d, out var motivo) != null ? "Ready to digivolve!" : $"Time to digivolve, but {motivo}";
    }

    /// <summary>Aplica a digivolução: a espécie muda, os status ganham +10% e o resto (amizade, erros) continua.</summary>
    public static void Aplicar(DigimonSalvo d, DigimonBase nova)
    {
        if (d == null || nova == null) return;
        CrescimentoDigimon.AoDigivolver(d);
        d.especie = nova.name;
        Digidex.Registrar(PerfilJogador.Atual, nova.name, true);
        d.nasceuEm = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        d.vida = 1f; // digivolver renova o corpo: HP cheio
        CuidadoDigimon.Mudar(ref d.humor, 20f);
        CuidadoDigimon.Mudar(ref d.energia, 30f);
        Missoes.RegistrarDigivolucao();
        PerfilJogador.Atual.Salvar();
    }
}
