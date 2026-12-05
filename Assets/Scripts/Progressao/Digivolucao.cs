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
/// - A linha principal é o padrão. Só sai dela quem se especializa forte num status (bem à frente dos outros);
///   do Rookie em diante, o desvio também pede amizade e poucos erros de cuidado.
/// - Do Rookie em diante, cada caminho pede status mínimos (quanto do caminho do estágio o status que combina com o
///   Digimon de destino já andou; obrigatório), amizade e poucos erros de cuidado (basta um dos dois).
/// - Cada espécie tem uma forma de "mau cuidado" que é um dos destinos da PRÓPRIA linha (escolhida na ferramenta da
///   árvore, descuido.txt). Ela só sai com muitos erros de cuidado, ou se nenhum caminho for cumprido até 1,5x o
///   tempo do estágio (sem forma de mau cuidado, segue a linha principal). Ninguém vira Numemon/Sukamon de fora.
/// - Quem não tiver linha no arquivo digivolve para um Digimon do próximo estágio com o mesmo elemento.
/// - Destinos que existem no Digimon Story: Time Stranger usam os requisitos de lá (Resources/Digivolucao/requisitos_ts.txt):
///   Agent Rank (nível do Tamer) e os status pedidos, convertidos para a escala do jogo. Se mais de um caminho for
///   cumprido, vai para o que os status passaram mais (o que combina com o treino). Os outros seguem as regras acima.
/// </summary>
public static class Digivolucao
{
    private enum Tipo { Livre, Bom, Ruim, Armadura }

    private class Caminho
    {
        public string Para;
        public Tipo Tipo;
        public StatusTreino? Foco;
        public int Ordem; // 0 = linha principal
        public string Ovo; // armadura: o brasão do Digi-Egg que ela pede ("Miracles")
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

    // ------------------------------------------------------------ Mau cuidado (descuido.txt)

    private static Dictionary<string, string> _descuido;

    /// <summary>
    /// A forma de mau cuidado DESTA espécie: sempre um dos destinos da linha dela (arvore.txt), nunca um Digimon de
    /// fora (antes todo mundo podia virar Numemon/Sukamon). Escolhida na ferramenta Árvore de Digivolução
    /// (Resources/Digivolucao/descuido.txt, "Origem = Destino"). Sem escolha: a forma "de descuido" que já estiver na
    /// linha (Numemon, SkullGreymon...) ou, com 2+ opções, a última delas. null = não tem (vai pela linha principal).
    /// </summary>
    public static string DescuidoDe(DigimonBase ficha)
    {
        if (ficha == null) return null;
        if (!Arvore.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var linha) || linha == null) return null;
        var validos = linha.Where(n => CatalogoDigimon.Disponivel(n) && !Dna.SoPorDna(n) && OvoDaArmadura(n) == null).ToList();
        if (validos.Count == 0) return null;
        if (_descuido == null)
        {
            _descuido = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var texto = Resources.Load<TextAsset>("Digivolucao/descuido");
            if (texto != null)
                foreach (var bruta in texto.text.Split('\n'))
                {
                    var l = bruta.Trim();
                    if (l.Length == 0 || l.StartsWith("#")) continue;
                    var i = l.IndexOf('=');
                    if (i > 0) _descuido[CatalogoDigimon.Normalizar(l.Substring(0, i))] = l.Substring(i + 1).Trim();
                }
        }
        if (_descuido.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var escolhido))
        {
            if (escolhido == "-") return null; // "nenhuma": mau cuidado segue a linha principal
            var achado = validos.FirstOrDefault(n => CatalogoDigimon.Normalizar(n) == CatalogoDigimon.Normalizar(escolhido));
            if (achado != null) return achado;
        }
        var ruimNaLinha = validos.FirstOrDefault(n => Ruins.Contains(n.Replace(" ", "")));
        if (ruimNaLinha != null) return ruimNaLinha;
        return validos.Count >= 2 ? validos[validos.Count - 1] : null;
    }

    // ------------------------------------------------------------ Armadura (Digi-Eggs)

    private static Dictionary<string, string> _ovoDaArmadura;                // armadura (normalizada) → brasão do ovo
    private static Dictionary<string, List<string>> _armadurasDaBase;        // base (normalizada) → armaduras dela

    private static void CarregarArmaduras()
    {
        if (_ovoDaArmadura != null) return;
        _ovoDaArmadura = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        _armadurasDaBase = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var texto = Resources.Load<TextAsset>("Digivolucao/armadura");
        if (texto == null) return;
        foreach (var bruta in texto.text.Split('\n'))
        {
            var linha = bruta.Trim();
            if (linha.Length == 0 || linha.StartsWith("#")) continue;
            var igual = linha.IndexOf('=');
            if (igual <= 0) continue;
            var armadura = linha.Substring(0, igual).Trim();
            var resto = linha.Substring(igual + 1).Split(new[] { "<-" }, 2, StringSplitOptions.None);
            var ovo = resto[0].Trim();
            if (ovo.Length == 0) continue;
            _ovoDaArmadura[CatalogoDigimon.Normalizar(armadura)] = ovo;
            if (resto.Length < 2) continue;
            foreach (var b in resto[1].Split(','))
            {
                var baseN = CatalogoDigimon.Normalizar(b.Trim());
                if (baseN.Length == 0) continue;
                if (!_armadurasDaBase.TryGetValue(baseN, out var l)) _armadurasDaBase[baseN] = l = new List<string>();
                if (!l.Contains(armadura)) l.Add(armadura);
            }
        }
    }

    /// <summary>O brasão do Digi-Egg que esta armadura pede ("Miracles"), ou null se não é armadura.</summary>
    public static string OvoDaArmadura(string nome)
    {
        CarregarArmaduras();
        if (string.IsNullOrEmpty(nome)) return null;
        if (_ovoDaArmadura.TryGetValue(CatalogoDigimon.Normalizar(nome), out var ovo)) return ovo;
        // Armadura que não está na tabela: sem ovo definido, não dá para chegar nela.
        var f = CatalogoDigimon.Buscar(nome);
        return f != null && f.Stage == DigimonStage.Armor ? "?" : null;
    }

    /// <summary>
    /// O Digi-Egg funciona hoje? (alguma armadura dele existe no jogo, com modelo, e vem de uma base que também existe).
    /// Só os que funcionam caem das raids e contam nas conquistas; os outros ativam sozinhos quando a armadura for
    /// importada (armadura.txt já diz de quem cada uma vem).
    /// </summary>
    public static bool OvoFunciona(string brasao)
    {
        CarregarArmaduras();
        foreach (var kv in _armadurasDaBase)
        {
            var baseF = CatalogoDigimon.Buscar(kv.Key);
            if (baseF == null || !CatalogoDigimon.Disponivel(baseF)) continue;
            foreach (var arm in kv.Value)
            {
                if (!string.Equals(OvoDaArmadura(arm), brasao, StringComparison.OrdinalIgnoreCase)) continue;
                var f = CatalogoDigimon.Buscar(arm);
                if (CatalogoDigimon.Disponivel(f)) return true;
            }
        }
        return false;
    }

    /// <summary>Os brasões dos Digi-Eggs que funcionam hoje (ver <see cref="OvoFunciona"/>).</summary>
    public static List<string> OvosQueFuncionam()
    {
        var l = new List<string>();
        foreach (var b in Itens.Brasoes) if (OvoFunciona(b)) l.Add(b);
        return l;
    }

    /// <summary>Tem o Digi-Egg na Bag?</summary>
    public static bool TemOvo(string brasao) =>
        !string.IsNullOrEmpty(brasao) && brasao != "?" && PerfilJogador.Atual != null && PerfilJogador.Atual.Quantidade(Itens.IdDigiEgg(brasao)) > 0;

    /// <summary>
    /// Armor Digivolution na hora (usar o Digi-Egg na Bag): a armadura deste Digimon que pede este ovo, se ele for bem
    /// cuidado (amizade mínima ou poucos erros). Não espera o tempo do estágio. null + motivo se não dá.
    /// </summary>
    public static DigimonBase ArmaduraCom(DigimonSalvo d, string brasao, out string motivo)
    {
        motivo = null;
        var ficha = d?.Ficha;
        if (ficha == null) { motivo = "You don't have a partner."; return null; }
        var alvo = Proximo(ficha.Stage);
        if (alvo == null || alvo.Value != DigimonStage.Champion)
        {
            motivo = $"{ficha.Name.Trim()} can't Armor Digivolve (only Rookies can).";
            return null;
        }
        DigimonBase achou = null;
        foreach (var c in Caminhos(ficha, alvo.Value))
        {
            if (c.Tipo != Tipo.Armadura || !string.Equals(c.Ovo, brasao, StringComparison.OrdinalIgnoreCase)) continue;
            var destino = CatalogoDigimon.Buscar(c.Para);
            if (CatalogoDigimon.Disponivel(destino) && Serve(ficha, destino.Stage, alvo.Value)) { achou = destino; break; }
        }
        if (achou == null)
        {
            motivo = $"The Digi-Egg of {brasao} doesn't react to {ficha.Name.Trim()}.";
            return null;
        }
        var e = achou.Stage;
        if (d.errosCuidado > ErrosMax(e) + 2 || (d.amizade < AmizadeMin(e) && d.errosCuidado > ErrosMax(e)))
        {
            motivo = $"{ficha.Name.Trim()} isn't ready: needs friendship {AmizadeMin(e)}+ or at most {ErrosMax(e)} care mistakes.";
            return null;
        }
        return achou;
    }

    /// <summary>As armaduras desta base (armadura.txt).</summary>
    private static List<string> ArmadurasDe(DigimonBase ficha)
    {
        CarregarArmaduras();
        return ficha != null && _armadurasDaBase.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var l) ? l : new List<string>();
    }

    /// <summary>Os destinos oficiais de uma espécie (para mostrar numa tela de evolução, por exemplo).</summary>
    public static IReadOnlyList<string> DestinosOficiais(DigimonBase ficha) =>
        ficha != null && Arvore.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var l) ? l : (IReadOnlyList<string>)Array.Empty<string>();

    // ------------------------------------------------------------ Regras

    /// <summary>
    /// Forma final por escolha da árvore: a espécie está na arvore.txt sem nenhum destino ("Magnamon X ->").
    /// Armaduras são finais, a não ser que a árvore dê um destino a elas (Magnamon -> Magnamon X, Rapidmon Armor -> Rapidmon).
    /// </summary>
    public static bool Final(DigimonBase ficha)
    {
        if (ficha == null) return false;
        var tem = Arvore.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var l);
        // Armadura e Mega só digivolvem se a árvore der um destino (Magnamon -> Magnamon X; Beelzemon -> Beelzemon
        // Blast Mode, o "Mega+" do Time Stranger). Com todos os destinos desligados ou só por DNA, também é final.
        var soComArvore = ficha.Stage == DigimonStage.Armor || ficha.Stage >= DigimonStage.Mega;
        if (!tem) return soComArvore;
        return l.Count == 0 || (soComArvore && !l.Any(n => CatalogoDigimon.Disponivel(n) && !Dna.SoPorDna(n)));
    }

    /// <summary>Horas que esta espécie precisa passar no estágio para digivolver (0 = forma final).</summary>
    public static float HorasNoEstagio(DigimonBase ficha) => ficha == null || Final(ficha) ? 0f : HorasNoEstagio(ficha.Stage);

    /// <summary>Horas que o Digimon precisa passar no estágio atual para digivolver (0 = não digivolve mais).</summary>
    public static float HorasNoEstagio(DigimonStage atual) => RegraDe(atual).Horas;

    // ------------------------------------------------------------ Regras por estágio (Resources/Digivolucao/regras.txt)

    /// <summary>
    /// Regra de um estágio: Horas = tempo que fica NESTE estágio antes de digivolver (0 = não digivolve);
    /// Treino/Amizade/Erros = o que pede para digivolver PARA este estágio (Treino = % do caminho do status).
    /// </summary>
    public struct Regra
    {
        public float Horas;
        public int Treino, Amizade, Erros;
    }

    /// <summary>Os estágios que aparecem na tabela de regras.</summary>
    public static readonly DigimonStage[] EstagiosDasRegras =
        { DigimonStage.Fresh, DigimonStage.InTraining, DigimonStage.Rookie, DigimonStage.Champion, DigimonStage.Armor, DigimonStage.Ultimate, DigimonStage.Mega };

    /// <summary>Os valores de fábrica (quando o arquivo não diz nada).</summary>
    public static Regra RegraPadrao(DigimonStage e)
    {
        switch (e)
        {
            case DigimonStage.Fresh: return new Regra { Horas = 0.25f, Treino = 40, Amizade = 20, Erros = 3 };   // 15 min
            case DigimonStage.InTraining: return new Regra { Horas = 2f, Treino = 40, Amizade = 20, Erros = 3 };
            case DigimonStage.Rookie: return new Regra { Horas = 24f, Treino = 40, Amizade = 20, Erros = 3 };    // 1 dia
            case DigimonStage.Champion:
            case DigimonStage.Armor: return new Regra { Horas = 72f, Treino = 40, Amizade = 20, Erros = 3 };     // 3 dias
            case DigimonStage.Ultimate: return new Regra { Horas = 144f, Treino = 50, Amizade = 45, Erros = 5 }; // 6 dias
            case DigimonStage.Mega: return new Regra { Horas = 240f, Treino = 60, Amizade = 75, Erros = 8 }; // 10 dias até o Mega+
            default: return new Regra { Horas = 0f, Treino = 60, Amizade = 75, Erros = 8 };
        }
    }

    private static Dictionary<DigimonStage, Regra> _regras;

    /// <summary>A regra de um estágio (regras.txt, ou a de fábrica).</summary>
    public static Regra RegraDe(DigimonStage e)
    {
        if (_regras == null)
        {
            _regras = new Dictionary<DigimonStage, Regra>();
            var texto = Resources.Load<TextAsset>("Digivolucao/regras");
            if (texto != null)
                foreach (var bruta in texto.text.Split('\n'))
                {
                    var linha = bruta.Trim();
                    if (linha.Length == 0 || linha.StartsWith("#")) continue;
                    var partes = linha.Split('=');
                    if (partes.Length != 2 || !Enum.TryParse(partes[0].Trim(), true, out DigimonStage est)) continue;
                    var r = RegraPadrao(est);
                    foreach (var item in partes[1].Split(';'))
                    {
                        var kv = item.Trim().Split(' ');
                        if (kv.Length != 2 || !float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) continue;
                        switch (kv[0].ToLowerInvariant())
                        {
                            case "horas": r.Horas = Mathf.Max(0f, v); break;
                            case "treino": r.Treino = Mathf.Clamp(Mathf.RoundToInt(v), 0, 100); break;
                            case "amizade": r.Amizade = Mathf.Clamp(Mathf.RoundToInt(v), 0, 100); break;
                            case "erros": r.Erros = Mathf.Max(0, Mathf.RoundToInt(v)); break;
                        }
                    }
                    _regras[est] = r;
                }
        }
        if (_regras.TryGetValue(e, out var achou)) return achou;
        // Armor sem linha própria segue o Champion; estágios fora da tabela seguem o Mega.
        if (e == DigimonStage.Armor && _regras.TryGetValue(DigimonStage.Champion, out var champ)) return champ;
        return RegraPadrao(e);
    }

    /// <summary>
    /// Esquece tudo o que foi lido dos arquivos de digivolução (árvore, armaduras, requisitos, focos, regras) para
    /// reler na próxima consulta. A ferramenta de árvore chama depois de salvar.
    /// </summary>
    public static void Recarregar()
    {
        _arvore = null;
        _descuido = null;
        _ovoDaArmadura = null;
        _armadurasDaBase = null;
        _ts = null;
        _medianas = null;
        _focos = null;
        _medias = null;
        _origens = null;
        _regras = null;
    }

    /// <summary>Rookie sem cumprir nenhum caminho: vira a forma de mau cuidado da linha dele depois de 1,5x o tempo do estágio.</summary>
    private const float TempoParaFalhar = 1.5f;

    /// <summary>Horas desde que chocou ou digivolveu.</summary>
    public static float HorasNoEstagioAtual(DigimonSalvo d) =>
        (DateTimeOffset.UtcNow.ToUnixTimeSeconds() - (d.nasceuEm > 0 ? d.nasceuEm : d.capturadoEm)) / 3600f;

    /// <summary>Quanto do tempo do estágio já passou (0 a 1; 1 também no estágio final).</summary>
    public static float FracaoTempo(DigimonSalvo d)
    {
        var ficha = d?.Ficha;
        if (ficha == null) return 0f;
        var h = HorasNoEstagio(ficha);
        return h <= 0f ? 1f : Mathf.Clamp01(HorasNoEstagioAtual(d) / h);
    }

    /// <summary>"Digivolves in 5h 20m" / "Time to digivolve" / "Final stage".</summary>
    public static string TextoTempo(DigimonSalvo d)
    {
        var ficha = d?.Ficha;
        if (ficha == null) return "";
        var h = HorasNoEstagio(ficha);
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
            case DigimonStage.Mega: return DigimonStage.Mega; // Mega+ (modos do Time Stranger), só com destino na árvore
            default: return null;
        }
    }

    private static bool MesmoNivel(DigimonStage a, DigimonStage b) =>
        a == b || (a == DigimonStage.Armor && b == DigimonStage.Champion) || (a == DigimonStage.Champion && b == DigimonStage.Armor);

    /// <summary>O destino serve para este Digimon? Mesmo nível do próximo estágio, ou armadura -> armadura (Magnamon -> Magnamon X).</summary>
    private static bool Serve(DigimonBase de, DigimonStage destino, DigimonStage alvo) =>
        MesmoNivel(destino, alvo) || (de != null && de.Stage == DigimonStage.Armor && destino == DigimonStage.Armor);

    // Exigências dos caminhos "bons", pelo estágio de destino. Status: % do caminho do estágio atual (começo → teto).
    private static int TreinoMin(DigimonStage e) => RegraDe(e).Treino;
    private static int AmizadeMin(DigimonStage e) => RegraDe(e).Amizade;
    private static int ErrosMax(DigimonStage e) => RegraDe(e).Erros;
    private const int ErrosParaRuim = 5;

    /// <summary>Hora de digivolver? Tempo no estágio.</summary>
    public static bool ChegouAHora(DigimonSalvo d)
    {
        var ficha = d?.Ficha;
        if (ficha == null) return false;
        var h = HorasNoEstagio(ficha);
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
            if (!CatalogoDigimon.Disponivel(destino) || !Serve(ficha, destino.Stage, alvo.Value)) continue;
            var ts = UsaTS(c, destino) ? ReqTS(destino.name) : null;
            float nota;
            if (ts != null)
            {
                // Time Stranger: cumpre o nível do Tamer e todos os status pedidos. Entre os cumpridos, ganha o que
                // o Digimon passou mais (o caminho que combina com o treino dele); a linha principal desempata.
                var passou = NotaTS(d, destino, ts);
                var maltratado = destino.Stage >= DigimonStage.Champion && d.errosCuidado > ErrosMax(destino.Stage) + 2;
                nota = passou < 0f || maltratado ? 0f : 1f + 0.1f * Mathf.Min(passou, 5f) + (c.Ordem == 0 ? 0.02f : 0f) - c.Ordem * 0.001f;
            }
            else nota = Nota(d, c, destino.Stage);
            if (nota > melhorNota) { melhorNota = nota; melhor = destino; }
        }

        if (melhor != null && melhorNota >= 0.66f) return melhor;

        // Bebê sem caminho cumprido: depois de 1,5x o tempo, segue a linha principal mesmo assim.
        if (alvo <= DigimonStage.Rookie && HorasNoEstagioAtual(d) >= HorasNoEstagio(ficha) * TempoParaFalhar)
            foreach (var c in Caminhos(ficha, alvo.Value))
            {
                var f = CatalogoDigimon.Buscar(c.Para);
                if (CatalogoDigimon.Disponivel(f) && Serve(ficha, f.Stage, alvo.Value)) return f;
            }

        // Rookie sem caminho cumprido: espera mais um pouco; depois disso, vira a forma de mau cuidado DA LINHA DELE
        // (escolhida na ferramenta da árvore) ou, se ele não tiver uma, segue a linha principal.
        if (alvo == DigimonStage.Champion && HorasNoEstagioAtual(d) >= HorasNoEstagio(ficha) * TempoParaFalhar)
        {
            var descuido = CatalogoDigimon.Buscar(DescuidoDe(ficha));
            if (descuido != null && CatalogoDigimon.Disponivel(descuido) && Serve(ficha, descuido.Stage, alvo.Value)) return descuido;
            foreach (var c in Caminhos(ficha, alvo.Value))
            {
                if (c.Tipo == Tipo.Armadura) continue;
                var f = CatalogoDigimon.Buscar(c.Para);
                if (CatalogoDigimon.Disponivel(f) && Serve(ficha, f.Stage, alvo.Value)) return f;
            }
        }
        motivo = Falta(d, alvo.Value);
        return null;
    }

    // Desvio da linha principal: só com especialização clara (o status do caminho bem acima dos outros).
    private const int BebeDesvioMin = 40;      // In-Training -> Rookie: % do status do caminho
    private const int BebePrincipalMin = 15;   // In-Training -> Rookie: % do status da linha principal (fácil)
    private const int DesvioVantagem = 15;     // pontos à frente do segundo status mais treinado
    private static int DesvioMin(DigimonStage e) => Mathf.Max(TreinoMin(e) + 35, 80);

    private static float Nota(DigimonSalvo d, Caminho c, DigimonStage destino)
    {
        var desempate = -c.Ordem * 0.001f; // na dúvida, a linha principal
        var principal = MaisTreinado(d, out var maiorTreino);
        // Caminho alternativo "especializado": o status dele é o mais treinado do parceiro, com folga sobre os outros.
        var especializado = c.Ordem > 0 && c.Foco.HasValue && c.Foco.Value == principal && Vantagem(d, c.Foco.Value) >= DesvioVantagem;
        var treinoFoco = c.Foco.HasValue ? CuidadoDigimon.Treino(d, c.Foco.Value) : 0;
        switch (c.Tipo)
        {
            case Tipo.Livre:
                // Bebês: seguem a linha principal; só uma especialização forte num status muda o caminho.
                // Fresh -> In-Training (15 min, sem tempo para treinar): sempre a linha principal.
                if (destino == DigimonStage.InTraining) return c.Ordem == 0 ? 0.71f : 0f;
                // In-Training -> Rookie: a linha principal pede um pouco do status dela; o desvio, uma especialização forte.
                if (c.Ordem == 0) return treinoFoco >= BebePrincipalMin ? 0.71f : 0f;
                return especializado && treinoFoco >= BebeDesvioMin ? 0.72f + desempate : 0f;
            case Tipo.Ruim:
                return d.errosCuidado >= ErrosParaRuim ? 0.8f + desempate : 0f;
            case Tipo.Armadura:
                // Armadura: só com o Digi-Egg dela na Bag e bem cuidado (amizade OU poucos erros). Com isso, ganha dos
                // outros caminhos (o jogador guardou o ovo para isso). Sem o ovo, nunca.
                if (!TemOvo(c.Ovo) || d.errosCuidado > ErrosMax(destino) + 2) return 0f;
                return d.amizade >= AmizadeMin(destino) || d.errosCuidado <= ErrosMax(destino) ? 3f + desempate : 0f;
            default:
                // Maltratado demais: nenhum caminho "bom" (vira a forma de mau cuidado da linha dele).
                if (d.errosCuidado > ErrosMax(destino) + 2) return 0f;
                var ok = 0;
                if (d.amizade >= AmizadeMin(destino)) ok++;
                if (d.errosCuidado <= ErrosMax(destino)) ok++;
                if (c.Ordem == 0)
                {
                    // Linha principal: o status dela no mínimo (não precisa ser o mais treinado) + amizade ou poucos erros.
                    if (treinoFoco < TreinoMin(destino)) return ok * 0.2f;
                    return (1 + ok) / 3f;
                }
                // Alternativa: especialização forte no status dela E bem cuidado (amizade e poucos erros).
                if (especializado && treinoFoco >= DesvioMin(destino) && ok == 2) return 1.01f + desempate;
                return ok * 0.2f + desempate; // nunca ganha da linha principal
        }
    }

    /// <summary>Quantos pontos o status está à frente do segundo mais treinado.</summary>
    private static int Vantagem(DigimonSalvo d, StatusTreino s)
    {
        var v = CuidadoDigimon.Treino(d, s);
        var outro = 0;
        foreach (StatusTreino o in Enum.GetValues(typeof(StatusTreino)))
            if (o != s) outro = Mathf.Max(outro, CuidadoDigimon.Treino(d, o));
        return v - outro;
    }

    /// <summary>Caminhos: os da árvore oficial; sem linha, os do próximo estágio com o mesmo elemento.</summary>
    private static IEnumerable<Caminho> Caminhos(DigimonBase ficha, DigimonStage alvo)
    {
        // Forma final (armadura sem destino, "Magnamon X ->"): nenhum caminho.
        if (Final(ficha)) return Array.Empty<Caminho>();
        // Os caminhos normais e, depois deles, as armaduras desta base (armadura.txt) que ainda não estão na lista.
        var lista = CaminhosBase(ficha, alvo).ToList();
        lista.RemoveAll(c => Dna.SoPorDna(c.Para)); // os resultados de fusão (Paildramon...) só saem por DNA (Dna.cs)
        if (alvo > DigimonStage.Rookie)
            foreach (var nome in ArmadurasDe(ficha))
                if (!lista.Exists(c => CatalogoDigimon.Normalizar(c.Para) == CatalogoDigimon.Normalizar(nome)))
                    lista.Add(new Caminho { Para = nome, Ordem = 100 + lista.Count, Tipo = Tipo.Armadura, Ovo = OvoDaArmadura(nome) });
        return lista;
    }

    private static IEnumerable<Caminho> CaminhosBase(DigimonBase ficha, DigimonStage alvo)
    {
        var bebe = alvo <= DigimonStage.Rookie;
        // Os indisponíveis saem antes de numerar: se a linha principal foi desligada, a próxima vira a principal.
        var temLinha = Arvore.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var arvore) && arvore.Count > 0;
        var lista = temLinha ? arvore.Where(CatalogoDigimon.Disponivel).ToList() : null;
        // Todos desligados: armadura fica parada (forma final); os outros caem no caminho automático (não travam).
        if (temLinha && lista.Count == 0 && ficha.Stage == DigimonStage.Armor) return Array.Empty<Caminho>();
        if (lista != null && lista.Count > 0)
        {
            // Cada alternativa fica com um status diferente (o que mais combina com ela que ainda estiver livre),
            // para que treinar qualquer status leve a algum desvio da linha principal.
            var usados = new HashSet<StatusTreino>();
            var caminhos = new List<Caminho>();
            var descuido = bebe ? null : DescuidoDe(ficha);
            for (var i = 0; i < lista.Count; i++)
            {
                var nome = lista[i];
                // A forma de mau cuidado é a escolhida para esta espécie (sempre da linha dela).
                var ruim = descuido != null && CatalogoDigimon.Normalizar(nome) == CatalogoDigimon.Normalizar(descuido);
                StatusTreino? foco = null;
                if (!ruim)
                {
                    var preferido = FocoDe(CatalogoDigimon.Buscar(nome)) ?? StatusTreino.Offense;
                    foco = preferido;
                    if (usados.Contains(preferido))
                        foreach (StatusTreino s in Enum.GetValues(typeof(StatusTreino)))
                            if (!usados.Contains(s)) { foco = s; break; }
                    usados.Add(foco.Value);
                }
                var ovo = ficha.Stage == DigimonStage.Armor ? null : OvoDaArmadura(nome); // armadura -> armadura (Magnamon -> Magnamon X) é digivolução normal
                caminhos.Add(new Caminho { Para = nome, Ordem = i, Tipo = ovo != null && !bebe ? Tipo.Armadura : ruim ? Tipo.Ruim : bebe ? Tipo.Livre : Tipo.Bom, Foco = foco, Ovo = ovo });
            }
            return caminhos;
        }

        var mesmos = CatalogoDigimon.Todos.Distinct()
            .Where(f => CatalogoDigimon.Disponivel(f) && MesmoNivel(f.Stage, alvo) && f.Stage != DigimonStage.Armor && f.Atribute == ficha.Atribute && !Ruins.Contains(f.name))
            .OrderBy(f => f.name, StringComparer.Ordinal).ToList();
        if (mesmos.Count == 0)
            mesmos = CatalogoDigimon.Todos.Distinct().Where(f => CatalogoDigimon.Disponivel(f) && MesmoNivel(f.Stage, alvo) && f.Stage != DigimonStage.Armor && !Ruins.Contains(f.name))
                .OrderBy(f => f.name, StringComparer.Ordinal).ToList();
        if (mesmos.Count == 0) return Array.Empty<Caminho>();
        var inicio = (int)((uint)ficha.name.GetHashCode() % (uint)mesmos.Count);
        var livres = new HashSet<StatusTreino>();
        var reserva = new List<Caminho>();
        for (var i = 0; i < Mathf.Min(3, mesmos.Count); i++)
        {
            var f = mesmos[(inicio + i) % mesmos.Count];
            var foco = FocoDe(f) ?? StatusTreino.Offense;
            if (livres.Contains(foco))
                foreach (StatusTreino s in Enum.GetValues(typeof(StatusTreino)))
                    if (!livres.Contains(s)) { foco = s; break; }
            livres.Add(foco);
            reserva.Add(new Caminho { Para = f.name, Ordem = i, Tipo = bebe ? Tipo.Livre : Tipo.Bom, Foco = foco });
        }
        return reserva;
    }

    // ------------------------------------------------------------ Requisitos do Digimon Story: Time Stranger

    /// <summary>
    /// Requisito de um Digimon de destino no Time Stranger (Resources/Digivolucao/requisitos_ts.txt):
    /// Agent Rank (vira nível do Tamer) e status mínimos (HP, SP, ATK, DEF, INT, SPI, SPD), na escala do Time Stranger.
    /// Vale para qualquer origem (como no jogo: MetalGreymon pede o mesmo vindo de Greymon ou de Tyrannomon).
    /// </summary>
    private class RequisitoTS
    {
        public int Rank;
        public readonly List<(int s, int valor)> Status = new List<(int, int)>();
    }

    private static Dictionary<string, RequisitoTS> _ts;

    private static Dictionary<string, RequisitoTS> TS
    {
        get
        {
            if (_ts != null) return _ts;
            _ts = new Dictionary<string, RequisitoTS>(StringComparer.OrdinalIgnoreCase);
            var texto = Resources.Load<TextAsset>("Digivolucao/requisitos_ts");
            if (texto == null) return _ts;
            foreach (var bruta in texto.text.Split('\n'))
            {
                var linha = bruta.Trim();
                if (linha.Length == 0 || linha.StartsWith("#")) continue;
                var partes = linha.Split('=');
                if (partes.Length != 2) continue;
                var r = new RequisitoTS();
                foreach (var item in partes[1].Split(';'))
                {
                    var kv = item.Trim().Split(' ');
                    if (kv.Length != 2 || !int.TryParse(kv[1], out var v)) continue;
                    if (kv[0] == "Rank") { r.Rank = v; continue; }
                    for (var s = 0; s < CrescimentoDigimon.N; s++)
                        if (CrescimentoDigimon.Sigla(s) == kv[0]) { r.Status.Add((s, v)); break; }
                }
                _ts[CatalogoDigimon.Normalizar(partes[0].Trim())] = r;
            }
            return _ts;
        }
    }

    private static RequisitoTS ReqTS(string destino) => TS.TryGetValue(CatalogoDigimon.Normalizar(destino), out var r) ? r : null;

    /// <summary>Usa o requisito do Time Stranger? Não para as formas de descuido nem para Fresh -> In-Training (15 min, sem treino).</summary>
    private static bool UsaTS(Caminho c, DigimonBase destino) =>
        c.Tipo != Tipo.Ruim && c.Tipo != Tipo.Armadura && destino.Stage != DigimonStage.InTraining && destino.Stage != DigimonStage.Fresh && ReqTS(destino.name) != null;

    /// <summary>Agent Rank do Time Stranger em nível do Tamer (o jogo vai até o 50).</summary>
    private static readonly int[] NiveisDoRank = { 1, 1, 2, 4, 7, 10, 14, 18, 22, 27, 32 };
    public static int NivelDoRank(int rank) => NiveisDoRank[Mathf.Clamp(rank, 0, NiveisDoRank.Length - 1)];

    private static Dictionary<(int estagio, int s), float> _medianas;

    /// <summary>Valor "típico" pedido no Time Stranger para um status, entre os destinos do mesmo estágio (mediana).</summary>
    private static float MedianaTS(DigimonStage e, int s)
    {
        int Chave(DigimonStage x) => x == DigimonStage.Armor ? (int)DigimonStage.Champion : (int)x;
        if (_medianas == null)
        {
            _medianas = new Dictionary<(int, int), float>();
            var grupos = new Dictionary<(int, int), List<int>>();
            foreach (var kv in TS)
            {
                var f = CatalogoDigimon.Buscar(kv.Key);
                if (f == null) continue;
                foreach (var (st, v) in kv.Value.Status)
                {
                    var k = (Chave(f.Stage), st);
                    if (!grupos.TryGetValue(k, out var l)) grupos[k] = l = new List<int>();
                    l.Add(v);
                }
            }
            foreach (var g in grupos)
            {
                g.Value.Sort();
                _medianas[g.Key] = g.Value[g.Value.Count / 2];
            }
        }
        return _medianas.TryGetValue((Chave(e), s), out var m) && m > 0f ? m : 0f;
    }

    /// <summary>
    /// Os status pedidos, já em valores do jogo: um pedido "típico" do Time Stranger fica em ~40% do caminho do estágio
    /// atual (Champion; 50% Ultimate, 60% Mega, 25% Rookie); mais alto ou mais baixo que o típico, na mesma proporção.
    /// </summary>
    private static List<(int s, int valor)> PedidosTS(DigimonBase origem, DigimonBase destino, RequisitoTS r)
    {
        var lista = new List<(int, int)>();
        var e = destino.Stage;
        var base_ = e <= DigimonStage.Rookie ? 0.25f : TreinoMin(e) / 100f;
        foreach (var (s, v) in r.Status)
        {
            var m = MedianaTS(e, s);
            var fracao = m > 0f ? Mathf.Clamp(base_ * v / m, 0.1f, 0.95f) : base_;
            lista.Add((s, CrescimentoDigimon.ValorNoProgresso(origem, s, fracao)));
        }
        return lista;
    }

    /// <summary>-1 se não cumpre; senão, quanto os status passaram do pedido (média de atual / pedido, 1 = no limite).</summary>
    private static float NotaTS(DigimonSalvo d, DigimonBase destino, RequisitoTS r)
    {
        if (PerfilJogador.Atual.nivel < NivelDoRank(r.Rank)) return -1f;
        var pedidos = PedidosTS(d.Ficha, destino, r);
        if (pedidos.Count == 0) return 1f;
        var soma = 0f;
        foreach (var (s, v) in pedidos)
        {
            var tem = CrescimentoDigimon.NaLuta(d, s);
            if (tem < v) return -1f;
            soma += tem / (float)Mathf.Max(1, v);
        }
        return soma / pedidos.Count;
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
            if (!CatalogoDigimon.Disponivel(destino) || !Serve(ficha, destino.Stage, alvo.Value)) continue;
            if (lista.Exists(i => i.Destino == destino)) continue;
            string req;
            var e = destino.Stage;
            var ts = UsaTS(c, destino) ? ReqTS(destino.name) : null;
            if (ts != null)
            {
                // Time Stranger: "Tamer Lv 10+ · HP 480+ · ATK 130+" (o valor de cada status já na escala do jogo).
                var partes = new List<string> { $"Tamer Lv {NivelDoRank(ts.Rank)}+" };
                foreach (var (s, v) in PedidosTS(ficha, destino, ts)) partes.Add($"{CrescimentoDigimon.Sigla(s)} {v}+");
                req = string.Join("  ·  ", partes);
                if (e >= DigimonStage.Champion) req += $"  (no more than {ErrosMax(e) + 2} care mistakes)";
                lista.Add(new InfoCaminho { Destino = destino, Requisito = req, Principal = c.Ordem == 0, Ruim = false });
                continue;
            }
            // O status pedido em número (o valor na luta desta espécie), em vez da % do caminho do estágio.
            string Pede(int pct) => c.Foco.HasValue
                ? $"{CuidadoDigimon.Sigla(c.Foco.Value)} {CrescimentoDigimon.ValorNoProgresso(ficha, CrescimentoDigimon.DoTreino(c.Foco.Value), pct / 100f)}"
                : $"any stat at {pct}% of its limit";
            var cuidado = $"friendship {AmizadeMin(e)}+ or at most {ErrosMax(e)} care mistakes";
            switch (c.Tipo)
            {
                case Tipo.Livre:
                    req = e == DigimonStage.InTraining ? (c.Ordem == 0 ? "Main line: just raise it well." : "Not available from this stage.")
                        : c.Ordem == 0 || !c.Foco.HasValue ? $"Main line: train {Pede(BebePrincipalMin)}+."
                        : $"Specialize: {Pede(BebeDesvioMin)}+ and your most trained stat by a clear margin.";
                    break;
                case Tipo.Ruim:
                    req = $"Bad care: {ErrosParaRuim}+ care mistakes{(alvo == DigimonStage.Champion ? $", or no other path met by {TempoParaFalhar}x the stage time" : "")}.";
                    break;
                case Tipo.Armadura:
                    req = c.Ovo == "?" ? "Armor Digivolution (no Digi-Egg set for it yet)."
                        : $"Armor Digivolution: Digi-Egg of {c.Ovo} in your Bag{(TemOvo(c.Ovo) ? " (you have it!)" : "")}, and {cuidado}.";
                    break;
                default:
                    req = c.Ordem == 0 || !c.Foco.HasValue
                        ? $"Main line: {Pede(TreinoMin(e))}+, and {cuidado}."
                        : $"Specialize: {Pede(DesvioMin(e))}+ and your most trained stat by a clear margin, friendship {AmizadeMin(e)}+ and at most {ErrosMax(e)} care mistakes.";
                    break;
            }
            lista.Add(new InfoCaminho { Destino = destino, Requisito = req, Principal = c.Ordem == 0, Ruim = c.Tipo == Tipo.Ruim });
        }
        // (Não há mais Numemon/Sukamon para todo mundo: o mau cuidado vai para a forma escolhida da própria linha.)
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
    public static string TextoTempoDoEstagio(DigimonStage e) => TextoHoras(HorasNoEstagio(e));

    /// <summary>Igual, mas pela espécie: forma final (Mega sem Mega+, armadura sem destino) diz "Final stage".</summary>
    public static string TextoTempoDoEstagio(DigimonBase ficha) => TextoHoras(HorasNoEstagio(ficha));

    private static string TextoHoras(float h)
    {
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

    /// <summary>O status que combina com um Digimon: o que ele tem mais acima da média do estágio dele.</summary>
    private static StatusTreino? FocoDe(DigimonBase f)
    {
        if (f == null) return null;
        if (Focos.TryGetValue(CatalogoDigimon.Normalizar(f.name), out var escolhido)) return escolhido;
        return FocoCalculado(f);
    }

    /// <summary>O status que leva a este Digimon (foco.txt ou o calculado pelos status da espécie).</summary>
    public static StatusTreino? FocoDaEspecie(DigimonBase f) => FocoDe(f);

    /// <summary>O foco calculado pelos status da espécie (o que vale quando foco.txt não escolhe).</summary>
    public static StatusTreino? FocoCalculado(DigimonBase f)
    {
        if (f == null) return null;
        var m = MediaDoEstagio(f.Stage);
        var atk = f.Attack / m[1];
        var def = f.Defense / m[2];
        var inte = f.Inteligence / m[3];
        var spd = f.SpecialDefense / m[4];
        var hp = f.MaxHp / m[0] * 0.97f; // HP só ganha se for bem acima (empate fica com os outros)
        var maior = Mathf.Max(atk * 1.03f, def, inte, spd, hp); // ATK leve vantagem: o "padrão" de quem luta
        if (maior == atk * 1.03f) return StatusTreino.Offense;
        if (maior == hp) return StatusTreino.Physical;
        if (maior == spd) return StatusTreino.Speed;
        if (maior == inte) return StatusTreino.Brains;
        return StatusTreino.Defense;
    }

    private static Dictionary<string, StatusTreino> _focos;

    /// <summary>Status escolhido à mão para cada Digimon (Resources/Digivolucao/foco.txt: "Nome = ATK").</summary>
    private static Dictionary<string, StatusTreino> Focos
    {
        get
        {
            if (_focos != null) return _focos;
            _focos = new Dictionary<string, StatusTreino>(StringComparer.OrdinalIgnoreCase);
            var texto = Resources.Load<TextAsset>("Digivolucao/foco");
            if (texto == null) return _focos;
            foreach (var bruta in texto.text.Split('\n'))
            {
                var linha = bruta.Trim();
                if (linha.Length == 0 || linha.StartsWith("#")) continue;
                var partes = linha.Split('=');
                if (partes.Length != 2) continue;
                var sigla = partes[1].Trim().ToUpperInvariant();
                foreach (StatusTreino st in Enum.GetValues(typeof(StatusTreino)))
                    if (CuidadoDigimon.Sigla(st) == sigla) { _focos[CatalogoDigimon.Normalizar(partes[0].Trim())] = st; break; }
            }
            return _focos;
        }
    }

    private static Dictionary<DigimonStage, float[]> _medias;

    /// <summary>Média de HP, ATK, DEF, INT e SPD dos Digimon de um estágio (calculada uma vez).</summary>
    private static float[] MediaDoEstagio(DigimonStage e)
    {
        if (_medias == null) _medias = new Dictionary<DigimonStage, float[]>();
        if (_medias.TryGetValue(e, out var m)) return m;
        m = new float[5];
        var n = 0;
        foreach (var f in CatalogoDigimon.Todos.Distinct())
        {
            if (f == null || !MesmoNivel(f.Stage, e)) continue;
            m[0] += f.MaxHp; m[1] += f.Attack; m[2] += f.Defense; m[3] += f.Inteligence; m[4] += f.SpecialDefense;
            n++;
        }
        for (var i = 0; i < 5; i++) m[i] = n > 0 && m[i] > 0f ? m[i] / n : 1f;
        _medias[e] = m;
        return m;
    }

    /// <summary>O que falta para a linha principal (texto curto).</summary>
    private static string Falta(DigimonSalvo d, DigimonStage destino)
    {
        var faltas = new List<string>();
        var principal = Caminhos(d.Ficha, destino).FirstOrDefault(c => c.Ordem == 0);
        var fp = principal != null ? CatalogoDigimon.Buscar(principal.Para) : null;
        var tsp = principal != null && fp != null && UsaTS(principal, fp) ? ReqTS(fp.name) : null;
        if (tsp != null)
        {
            // O que falta para a linha principal (Time Stranger): nível do Tamer e os status abaixo do pedido.
            if (PerfilJogador.Atual.nivel < NivelDoRank(tsp.Rank)) faltas.Add($"Tamer Lv {NivelDoRank(tsp.Rank)}");
            foreach (var (s, v) in PedidosTS(d.Ficha, fp, tsp))
                if (CrescimentoDigimon.NaLuta(d, s) < v) faltas.Add($"{CrescimentoDigimon.Sigla(s)} {v}+");
            return faltas.Count > 0 ? $"{fp.Name.Trim()} needs " + string.Join(", ", faltas) : "it needs better care";
        }
        var min = destino <= DigimonStage.Rookie ? BebePrincipalMin : TreinoMin(destino);
        if (principal != null && principal.Foco.HasValue)
        {
            if (CuidadoDigimon.Treino(d, principal.Foco.Value) < min)
                faltas.Add($"{CuidadoDigimon.Sigla(principal.Foco.Value)} {CrescimentoDigimon.ValorNoProgresso(d.Ficha, CrescimentoDigimon.DoTreino(principal.Foco.Value), min / 100f)}+");
        }
        else
        {
            MaisTreinado(d, out var maior);
            if (maior < min) faltas.Add($"a stat at {min}% of its limit");
        }
        if (d.amizade < AmizadeMin(destino) && d.errosCuidado > ErrosMax(destino)) faltas.Add("more friendship or better care");
        return faltas.Count > 0 ? "it needs " + string.Join(" and ", faltas) : "it needs more training";
    }

    /// <summary>Dica para a tela de cuidado: quando e como vai digivolver.</summary>
    public static string Dica(DigimonSalvo d)
    {
        var ficha = d?.Ficha;
        if (ficha == null) return "";
        if (HorasNoEstagio(ficha) <= 0f) return "Final stage";
        if (!ChegouAHora(d)) return TextoTempo(d);
        return Escolher(d, out var motivo) != null ? "Ready to digivolve!" : $"Time to digivolve, but {motivo}";
    }

    /// <summary>Aplica a digivolução: a espécie muda, os status ganham +10% e o resto (amizade, erros) continua.</summary>
    public static void Aplicar(DigimonSalvo d, DigimonBase nova)
    {
        if (d == null || nova == null) return;
        CrescimentoDigimon.AoDigivolver(d);
        if (nova.Stage == DigimonStage.Armor && d.Ficha?.Stage != DigimonStage.Armor && PerfilJogador.Atual != null) PerfilJogador.Atual.armadurasFeitas++; // conquista "Armor Energize"
        d.especie = nova.name;
        TecnicasDigimon.EsquecerEspeciaisDeOutras(d); // as especiais da forma antiga não passam (só as normais)
        foreach (var nome in TecnicasDigimon.Verificar(d)) AvisoNaTela.Mostrar($"{nova.Name.Trim()} learned {nome}!"); // aprende a primeira técnica da forma nova
        Digidex.Registrar(PerfilJogador.Atual, nova.name, true);
        d.nasceuEm = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        d.vida = 1f; // digivolver renova o corpo: HP cheio
        CuidadoDigimon.Mudar(ref d.humor, 20f);
        CuidadoDigimon.Mudar(ref d.energia, 30f);
        Missoes.RegistrarDigivolucao();
        PerfilJogador.Atual.Salvar();
    }
}
