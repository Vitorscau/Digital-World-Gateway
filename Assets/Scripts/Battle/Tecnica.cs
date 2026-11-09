using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Como o ataque aparece na arena (efeito, partículas e como ele acerta). Vem da coluna "Estilo" do
/// tecnicas.txt, escolhida pela descrição real de cada ataque (ex.: Terra Force = EsferaGigante).
/// </summary>
public enum EstiloTecnica
{
    Padrao,        // sem estilo próprio: disparo simples (mágica), golpe (física) ou aura (suporte)
    Projetil,      // uma bola de energia
    Rajada,        // vários disparos pequenos em sequência
    EsferaGigante, // esfera enorme carregada acima da cabeça e arremessada
    Raio,          // feixe contínuo em linha reta
    Sopro,         // jato em cone (fogo, gelo, gás, água)
    Relampago,     // descarga elétrica em zigue-zague
    Bolhas,        // bolhas lentas
    Chuva,         // coisas caindo do céu no alvo
    Tornado,       // redemoinho que vai até o alvo
    Pilar,         // coluna que explode do chão embaixo do alvo
    Onda,          // onda de choque que se espalha
    Golpe,         // soco, chute, cabeçada, mordida
    Corte,         // garra, espada, lâmina
    Investida,     // o corpo todo avança atravessando o alvo
    Tremor,        // bate no chão e o chão treme
    Aura,          // fortalece o próprio Digimon
    Espinhos,      // espinhos/agulhas disparados em volta de todo o corpo (de perto)
    Torpedo,       // chifre/míssil sólido voando em parábola, soltando fumaça (Harpoon Torpedo)
    Garras,        // várias garras paralelas rasgando, cruzando em X (Wolf Claw)
    Congelante,    // raio de frio que congela o alvo em cristais de gelo (Metal Wolf Claw)
    Missil,        // míssil em parábola baixa, com fumaça, explodindo em fogo (Garuru Tomahawk; usa o míssil do modelo se tiver)
    Lasers,        // linhas neon saindo das escotilhas, fazendo curva e explodindo no alvo (Metal Wolf Claw)
    Portal,        // círculo dourado riscado no ar, portas abrindo num vórtice que puxa o inimigo (Gate of Destiny)
    SeteEsferas,   // esferas de luz numa formação que giram e saem uma atrás da outra até o inimigo (Seven Heavens)
    Detonacao,     // o Digimon explode numa esfera de luz e uma onda de choque atinge a arena toda (Testament)
    Penas,         // penas de fogo saindo das asas e voando em curva até o inimigo (Meteor Wing)
    Chicote,       // golpe físico de longe: unhas/cipós esticados acertam sem chegar perto (Poison Ivy)
    Espiral        // bola de fogo que voa girando em hélice, deixando um rastro em forma de mola (Spiral Twister)
}

public enum TipoTecnica
{
    /// <summary>Golpe corpo a corpo: Offense contra Defense.</summary>
    Fisica,
    /// <summary>Disparo à distância: média de ATK e INT contra o SPI do alvo. Pode ser desviado.</summary>
    Magica,
    /// <summary>Melhora o próprio Digimon por um tempo (ex.: Attack Charge).</summary>
    Suporte
}

/// <summary>
/// Uma técnica usada na arena. Vem dos golpes da ficha (MoveBase) ou das técnicas do elemento do Digimon,
/// para todo Digimon ter um repertório de luta mesmo com poucos golpes cadastrados.
/// </summary>
public class Tecnica
{
    public string Nome;
    public int Poder;
    public int CustoMP;
    public TipoTecnica Tipo;
    public DigimonAttribute Atributo;
    /// <summary>Golpe básico (sem custo, sem nome na tela).</summary>
    public bool Basica;
    /// <summary>Efeito visual do ataque na arena.</summary>
    public EstiloTecnica Estilo;
    /// <summary>Cor principal do efeito (null = cor do elemento).</summary>
    public Color? Cor;
    /// <summary>Segunda cor (o que ela pinta depende do estilo: vapor, rastro, fumaça, miolo...). null = padrão.</summary>
    public Color? Cor2;
    /// <summary>Terceira cor (ex.: estouro do torpedo). null = padrão.</summary>
    public Color? Cor3;
    /// <summary>Largura do efeito (1 = normal; 0,4 = sopro bem mais fino). Coluna "Escala" do tecnicas.txt.</summary>
    public float Escala = 1f;
    /// <summary>Estado do Animator que a técnica toca (ex.: "special01"); vazio = o padrão (attack01/attack02).
    /// Coluna "Animacao" do tecnicas.txt.</summary>
    public string Animacao;
    /// <summary>Veio do tecnicas.txt (dá para mudar a animação dela na Vitrine de técnicas).</summary>
    public bool DaTabela;

    // Ajustes finos (Vitrine de técnicas). Coluna "Ajustes" do tecnicas.txt / 4ª coluna do animacoes.txt,
    // no formato "area=1.5;vel=1.2;qtd=3;carga=0.8".
    /// <summary>Área/alcance do acerto (1 = normal).</summary>
    /// <summary>Como a técnica era antes dos ajustes da espécie (para gravar só o que mudou).</summary>
    public Tecnica Original;
    public float Area = 1f;
    /// <summary>Velocidade do projétil/efeito (1 = normal).</summary>
    public float Velocidade = 1f;
    /// <summary>Tempo de preparação antes de soltar (1 = normal; 0 = na hora).</summary>
    public float Carga = 1f;
    /// <summary>Quantidade de tiros/ondas/cortes/meteoros (0 = o padrão do estilo).</summary>
    public int Quantidade;
    /// <summary>Curva do disparo: altura da parábola em relação à distância (0 = reto; 0,15 = parábola baixa).</summary>
    public float Arco;
    /// <summary>Largura do rastro dos disparos de fogo (1 = normal; 0 = sem rastro).</summary>
    public float Rastro = 1f;
    /// <summary>Comprimento do rastro (quanto tempo ele fica atrás da bola; 1 = normal).</summary>
    public float RastroComprimento = 1f;
    /// <summary>Sopro: comprimento do jato (1 = até o alvo e um pouco além).</summary>
    public float Alcance = 1f;
    /// <summary>Sopro: quanto tempo o jato fica saindo (1 = normal).</summary>
    public float Duracao = 1f;
    /// <summary>Sopro: ponto de saída mais para cima (+) ou para baixo (-), em alturas do Digimon.</summary>
    public float SaidaAltura;
    /// <summary>Sopro: ponto de saída mais para frente (+) ou para trás (-), em alturas do Digimon.</summary>
    public float SaidaFrente;
    /// <summary>Sopro: espessura do jato na boca (1 = normal).</summary>
    public float SoproInicio = 1f;
    /// <summary>Sopro: espessura do jato na ponta (1 = normal).</summary>
    public float SoproFim = 1f;
    /// <summary>Tira a fumaça do efeito (sopro, torpedo).</summary>
    public bool SemFumaca;
    /// <summary>Efeito de impacto quando acerta: chave do VfxBatalha (ex.: "impacto_Water", "explosao"); null = o do elemento; "nenhum" = sem impacto.</summary>
    public string Impacto;
    /// <summary>Cor do impacto (efeito, clarão e faíscas). null = a cor da técnica / do elemento.</summary>
    public Color? CorImpacto;
    /// <summary>Tamanho do impacto (1 = normal).</summary>
    public float ImpactoTamanho = 1f;
    /// <summary>Efeito pronto que voa como projétil (chave do VfxBatalha, ex.: "meteoro"); null = o do elemento; "nenhum" = sem.</summary>
    public string Projetil;
    /// <summary>Opacidade do efeito (1 = normal; menos = mais transparente). Usada pela explosão do Testament.</summary>
    public float Opacidade = 1f;
    /// <summary>Espiral: diâmetro da mola (1 = normal).</summary>
    public float Diametro = 1f;
    /// <summary>Espiral: diâmetro da mola na saída e na chegada (multiplicam o Diametro; 1 = normal).</summary>
    public float DiametroInicio = 1f, DiametroFim = 1f;

    private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;

    private static float LerNumero(string s, float padrao) =>
        float.TryParse(s.Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float, Inv, out var v) ? v : padrao;

    /// <summary>Aplica "chave=valor;..." (area, vel, carga, qtd; e também estilo, cor, escala, poder, custo, tipo, elemento).</summary>
    public void AplicarAjustes(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return;
        foreach (var parte in texto.Split(';'))
        {
            var kv = parte.Split('=');
            if (kv.Length != 2) continue;
            var v = kv[1].Trim();
            switch (kv[0].Trim().ToLowerInvariant())
            {
                case "area": Area = LerNumero(v, 1f); break;
                case "vel": Velocidade = LerNumero(v, 1f); break;
                case "carga": Carga = LerNumero(v, 1f); break;
                case "qtd": Quantidade = Mathf.Max(0, Mathf.RoundToInt(LerNumero(v, 0f))); break;
                case "arco": Arco = Mathf.Max(0f, LerNumero(v, 0f)); break;
                case "rastro": Rastro = Mathf.Max(0f, LerNumero(v, 1f)); break;
                case "rastrocomp": RastroComprimento = Mathf.Max(0.05f, LerNumero(v, 1f)); break;
                case "alcance": Alcance = Mathf.Max(0.1f, LerNumero(v, 1f)); break;
                case "duracao": Duracao = Mathf.Max(0.1f, LerNumero(v, 1f)); break;
                case "saiday": SaidaAltura = LerNumero(v, 0f); break;
                case "saidaz": SaidaFrente = LerNumero(v, 0f); break;
                case "sopini": SoproInicio = Mathf.Max(0.05f, LerNumero(v, 1f)); break;
                case "sopfim": SoproFim = Mathf.Max(0.05f, LerNumero(v, 1f)); break;
                case "semfumaca": SemFumaca = v == "1" || v.Equals("true", System.StringComparison.OrdinalIgnoreCase); break;
                case "impacto": Impacto = string.IsNullOrEmpty(v) ? null : v; break;
                case "corimpacto": if (ColorUtility.TryParseHtmlString(v, out var ci)) CorImpacto = ci; break;
                case "impactotam": ImpactoTamanho = Mathf.Max(0.05f, LerNumero(v, 1f)); break;
                case "projetil": Projetil = string.IsNullOrEmpty(v) ? null : v; break;
                case "opacidade": Opacidade = Mathf.Clamp(LerNumero(v, 1f), 0.05f, 5f); break;
                case "diametro": Diametro = Mathf.Clamp(LerNumero(v, 1f), 0.05f, 5f); break;
                case "diamini": DiametroInicio = Mathf.Clamp(LerNumero(v, 1f), 0f, 5f); break;
                case "diamfim": DiametroFim = Mathf.Clamp(LerNumero(v, 1f), 0f, 5f); break;
                case "escala": Escala = LerNumero(v, 1f); break;
                case "poder": Poder = Mathf.RoundToInt(LerNumero(v, Poder)); break;
                case "custo": CustoMP = Mathf.Max(0, Mathf.RoundToInt(LerNumero(v, CustoMP))); break;
                case "estilo": if (System.Enum.TryParse(v, true, out EstiloTecnica e)) Estilo = e; break;
                case "cor": if (ColorUtility.TryParseHtmlString(v, out var c)) Cor = c; break;
                case "cor2": if (ColorUtility.TryParseHtmlString(v, out var c2)) Cor2 = c2; break;
                case "cor3": if (ColorUtility.TryParseHtmlString(v, out var c3)) Cor3 = c3; break;
                case "tipo": Tipo = LerTipo(v); break;
                case "elemento": if (System.Enum.TryParse(v, true, out DigimonAttribute a)) Atributo = a; break;
            }
        }
    }

    /// <summary>Os ajustes diferentes do padrão em texto. <paramref name="tudo"/>: inclui estilo, cor, escala, poder etc.
    /// (para técnicas fora do tecnicas.txt, que não têm colunas para isso).</summary>
    public string TextoAjustes(bool tudo, Tecnica original = null)
    {
        var p = new List<string>();
        if (!Mathf.Approximately(Area, 1f)) p.Add("area=" + Area.ToString("0.##", Inv));
        if (!Mathf.Approximately(Velocidade, 1f)) p.Add("vel=" + Velocidade.ToString("0.##", Inv));
        if (!Mathf.Approximately(Carga, 1f)) p.Add("carga=" + Carga.ToString("0.##", Inv));
        if (Quantidade > 0) p.Add("qtd=" + Quantidade);
        if (Cor2.HasValue) p.Add("cor2=#" + ColorUtility.ToHtmlStringRGB(Cor2.Value));
        if (Cor3.HasValue) p.Add("cor3=#" + ColorUtility.ToHtmlStringRGB(Cor3.Value));
        if (Arco > 0.001f) p.Add("arco=" + Arco.ToString("0.##", Inv));
        if (!Mathf.Approximately(Rastro, 1f)) p.Add("rastro=" + Rastro.ToString("0.##", Inv));
        if (!Mathf.Approximately(RastroComprimento, 1f)) p.Add("rastrocomp=" + RastroComprimento.ToString("0.##", Inv));
        if (!Mathf.Approximately(Alcance, 1f)) p.Add("alcance=" + Alcance.ToString("0.##", Inv));
        if (!Mathf.Approximately(Duracao, 1f)) p.Add("duracao=" + Duracao.ToString("0.##", Inv));
        if (Mathf.Abs(SaidaAltura) > 0.001f) p.Add("saiday=" + SaidaAltura.ToString("0.##", Inv));
        if (Mathf.Abs(SaidaFrente) > 0.001f) p.Add("saidaz=" + SaidaFrente.ToString("0.##", Inv));
        if (!Mathf.Approximately(SoproInicio, 1f)) p.Add("sopini=" + SoproInicio.ToString("0.##", Inv));
        if (!Mathf.Approximately(SoproFim, 1f)) p.Add("sopfim=" + SoproFim.ToString("0.##", Inv));
        if (SemFumaca) p.Add("semfumaca=1");
        if (!string.IsNullOrEmpty(Impacto)) p.Add("impacto=" + Impacto);
        if (CorImpacto.HasValue) p.Add("corimpacto=#" + ColorUtility.ToHtmlStringRGB(CorImpacto.Value));
        if (!Mathf.Approximately(ImpactoTamanho, 1f)) p.Add("impactotam=" + ImpactoTamanho.ToString("0.##", Inv));
        if (!string.IsNullOrEmpty(Projetil)) p.Add("projetil=" + Projetil);
        if (!Mathf.Approximately(Opacidade, 1f)) p.Add("opacidade=" + Opacidade.ToString("0.##", Inv));
        if (!Mathf.Approximately(Diametro, 1f)) p.Add("diametro=" + Diametro.ToString("0.##", Inv));
        if (!Mathf.Approximately(DiametroInicio, 1f)) p.Add("diamini=" + DiametroInicio.ToString("0.##", Inv));
        if (!Mathf.Approximately(DiametroFim, 1f)) p.Add("diamfim=" + DiametroFim.ToString("0.##", Inv));
        if (tudo)
        {
            if (!Mathf.Approximately(Escala, 1f)) p.Add("escala=" + Escala.ToString("0.##", Inv));
            if (Estilo != EstiloTecnica.Padrao) p.Add("estilo=" + Estilo);
            if (Cor.HasValue) p.Add("cor=#" + ColorUtility.ToHtmlStringRGB(Cor.Value));
            if (original == null || original.Poder != Poder) p.Add("poder=" + Poder);
            if (original == null || original.CustoMP != CustoMP) p.Add("custo=" + CustoMP);
            if (original == null || original.Tipo != Tipo) p.Add("tipo=" + NomeTipo(Tipo));
            if (original == null || original.Atributo != Atributo) p.Add("elemento=" + Atributo);
        }
        return string.Join(";", p);
    }

    public static TipoTecnica LerTipo(string s)
    {
        switch (s.Trim().ToLowerInvariant())
        {
            case "magic": return TipoTecnica.Magica;
            case "support": return TipoTecnica.Suporte;
            default: return TipoTecnica.Fisica;
        }
    }

    public static string NomeTipo(TipoTecnica t) => t == TipoTecnica.Magica ? "Magic" : t == TipoTecnica.Suporte ? "Support" : "Physical";

    /// <summary>Cópia (para comparar com o que mudou na Vitrine).</summary>
    public Tecnica Copia() => (Tecnica)MemberwiseClone();

    /// <summary>Lê o tecnicas.txt e o animacoes.txt de novo na próxima consulta (depois de editar os arquivos).</summary>
    public static void RecarregarTabela() { _daEspecie = null; _animacoes = null; }

    public bool ADistancia => Tipo == TipoTecnica.Magica;

    public static Tecnica Basico(DigimonAttribute atributo) =>
        new Tecnica { Nome = "Attack", Poder = 30, CustoMP = 0, Tipo = TipoTecnica.Fisica, Atributo = DigimonAttribute.Neutral, Basica = true };

    public static Tecnica DeGolpe(MoveBase m)
    {
        if (m == null) return null;
        var nome = string.IsNullOrWhiteSpace(m.Name) ? m.name : m.Name.Trim();
        TipoTecnica tipo;
        switch (m.Type)
        {
            case MoveType.Support: tipo = TipoTecnica.Suporte; break;
            case MoveType.Magic: tipo = TipoTecnica.Magica; break;
            default: tipo = TipoTecnica.Fisica; break;
        }
        return new Tecnica { Nome = nome, Poder = m.Power, CustoMP = Mathf.Max(0, m.Cost), Tipo = tipo, Atributo = m.Atribute };
    }

    /// <summary>Técnicas do elemento: uma básica para todos e uma forte a partir do estágio Champion.</summary>
    public static IEnumerable<Tecnica> DoElemento(DigimonAttribute a, DigimonStage estagio)
    {
        var forte = estagio >= DigimonStage.Champion && estagio != DigimonStage.Fresh && estagio != DigimonStage.InTraining;
        switch (a)
        {
            case DigimonAttribute.Fire:
                yield return M("Fire Ball", 60, 4, a);
                if (forte) yield return M("Mega Flame", 95, 8, a);
                break;
            case DigimonAttribute.Water:
                yield return M("Bubble Shot", 55, 3, a);
                if (forte) yield return M("Ice Storm", 90, 8, a);
                break;
            case DigimonAttribute.Plant:
                yield return F("Poison Ivy", 65, 4, a);
                if (forte) yield return M("Thorn Whip", 90, 8, a);
                break;
            case DigimonAttribute.Electric:
                yield return M("Spark Wave", 60, 4, a);
                if (forte) yield return M("Thunder Justice", 95, 9, a);
                break;
            case DigimonAttribute.Earth:
                yield return F("Rock Crusher", 70, 4, a);
                if (forte) yield return F("Earth Quake", 95, 8, a);
                break;
            case DigimonAttribute.Wind:
                yield return M("Air Blade", 55, 3, a);
                if (forte) yield return M("Tornado", 90, 8, a);
                break;
            case DigimonAttribute.Light:
                yield return M("Holy Light", 65, 5, a);
                if (forte) yield return M("Heaven's Knuckle", 100, 9, a);
                break;
            case DigimonAttribute.Dark:
                yield return M("Dark Shot", 65, 5, a);
                if (forte) yield return M("Death Claw", 100, 9, a);
                break;
            default:
                yield return F("Heavy Strike", 60, 3, a);
                if (forte) yield return F("Power Crane", 90, 8, a);
                break;
        }
    }

    private static Tecnica M(string n, int p, int c, DigimonAttribute a) =>
        new Tecnica { Nome = n, Poder = p, CustoMP = c, Tipo = TipoTecnica.Magica, Atributo = a };

    private static Tecnica F(string n, int p, int c, DigimonAttribute a) =>
        new Tecnica { Nome = n, Poder = p, CustoMP = c, Tipo = TipoTecnica.Fisica, Atributo = a };

    /// <summary>
    /// Tudo o que o Digimon sabe usar na arena: golpe básico + golpes da ficha + os ataques característicos da
    /// espécie (Resources/Digimons/tecnicas.txt, ex.: Agumon → Pepper Breath). Sem ataques na tabela, usa as
    /// técnicas genéricas do elemento.
    /// </summary>
    public static List<Tecnica> Repertorio(Digimon d)
    {
        var lista = new List<Tecnica> { Basico(d.Base.Atribute) };
        var nomes = new HashSet<string>();
        // Ataque que também está na tabela (ex.: Pepper Breath): vale a versão da tabela, com estilo e cor.
        foreach (var t in DaEspecie(d.Base)) nomes.Add(t.Nome);
        if (d.Moves != null)
            foreach (var m in d.Moves)
            {
                var t = DeGolpe(m?.Base);
                if (t == null || string.IsNullOrEmpty(t.Nome) || !nomes.Add(t.Nome)) continue;
                if (t.Tipo != TipoTecnica.Suporte && t.Poder <= 0) continue;
                lista.Add(t);
            }
        var proprias = DaEspecie(d.Base);
        if (proprias.Count > 0) lista.AddRange(proprias);
        else
            foreach (var t in DoElemento(d.Base.Atribute, d.Base.Stage))
                if (nomes.Add(t.Nome)) lista.Add(t);
        // Técnicas fora do tecnicas.txt (golpe básico, golpes da ficha, as do elemento): animação e ajustes da espécie.
        foreach (var t in lista)
            if (!t.DaTabela) { t.Original = t.Copia(); AplicarDaEspecie(d.Base, t); }
        return lista;
    }

    // ------------------------------------------------------------ Animação e ajustes por espécie (animacoes.txt)

    /// <summary>Arquivo "Especie|Tecnica|Animacao|Ajustes" para as técnicas que não estão no tecnicas.txt (o golpe básico é "Attack").</summary>
    public const string CaminhoAnimacoes = "Assets/Resources/Digimons/animacoes.txt";

    private static Dictionary<string, (string anim, string ajustes)> _animacoes;

    public static string ChaveAnimacao(string especie, string tecnica) => CatalogoDigimon.Normalizar(especie) + "|" + tecnica.Trim();

    private static void CarregarAnimacoes()
    {
        _animacoes = new Dictionary<string, (string, string)>();
        var texto = Resources.Load<TextAsset>("Digimons/animacoes");
        if (texto == null) return;
        foreach (var linha in texto.text.Split('\n'))
        {
            var l = linha.Trim();
            if (l.Length == 0 || l.StartsWith("#")) continue;
            var c = l.Split('|');
            if (c.Length < 3) continue;
            var anim = c[2].Trim();
            var ajustes = c.Length > 3 ? c[3].Trim() : "";
            if (anim.Length == 0 && ajustes.Length == 0) continue;
            _animacoes[ChaveAnimacao(c[0], c[1])] = (anim.Length > 0 ? anim : null, ajustes);
        }
    }

    /// <summary>Estado do Animator escolhido para essa técnica nessa espécie (null = o padrão).</summary>
    public static string AnimacaoDaEspecie(DigimonBase ficha, string tecnica)
    {
        if (ficha == null || string.IsNullOrEmpty(tecnica)) return null;
        if (_animacoes == null) CarregarAnimacoes();
        return _animacoes.TryGetValue(ChaveAnimacao(ficha.name, tecnica), out var a) ? a.anim : null;
    }

    /// <summary>Põe na técnica (fora do tecnicas.txt) a animação e os ajustes salvos para a espécie.</summary>
    public static void AplicarDaEspecie(DigimonBase ficha, Tecnica t)
    {
        if (ficha == null || t == null) return;
        if (_animacoes == null) CarregarAnimacoes();
        if (!_animacoes.TryGetValue(ChaveAnimacao(ficha.name, t.Nome), out var a)) { t.Animacao = null; return; }
        t.Animacao = a.anim;
        t.AplicarAjustes(a.ajustes);
    }

    // ------------------------------------------------------------ Ataques característicos (tecnicas.txt)

    private static Dictionary<string, List<Tecnica>> _daEspecie;

    /// <summary>Ataques característicos da espécie (vazio se ela não estiver na tabela).</summary>
    public static List<Tecnica> DaEspecie(DigimonBase ficha)
    {
        if (ficha == null) return new List<Tecnica>();
        if (_daEspecie == null) CarregarTabela();
        return _daEspecie.TryGetValue(CatalogoDigimon.Normalizar(ficha.name), out var l) ? l : new List<Tecnica>();
    }

    /// <summary>Lê "Especie|Nome|Tipo|Elemento|Poder|Custo|Estilo|Cor" (Tipo: Physical, Magic ou Support; Estilo e Cor opcionais).</summary>
    private static void CarregarTabela()
    {
        _daEspecie = new Dictionary<string, List<Tecnica>>();
        var texto = Resources.Load<TextAsset>("Digimons/tecnicas");
        if (texto == null) return;
        foreach (var linha in texto.text.Split('\n'))
        {
            var l = linha.Trim();
            if (l.Length == 0 || l.StartsWith("#")) continue;
            var c = l.Split('|');
            if (c.Length < 6) continue;
            TipoTecnica tipo;
            switch (c[2].Trim().ToLowerInvariant())
            {
                case "magic": tipo = TipoTecnica.Magica; break;
                case "support": tipo = TipoTecnica.Suporte; break;
                default: tipo = TipoTecnica.Fisica; break;
            }
            if (!System.Enum.TryParse(c[3].Trim(), true, out DigimonAttribute elemento)) elemento = DigimonAttribute.Neutral;
            int.TryParse(c[4].Trim(), out var poder);
            int.TryParse(c[5].Trim(), out var custo);
            if (tipo != TipoTecnica.Suporte && poder <= 0) continue;
            var chave = CatalogoDigimon.Normalizar(c[0]);
            if (!_daEspecie.TryGetValue(chave, out var lista)) _daEspecie[chave] = lista = new List<Tecnica>();
            var estilo = EstiloTecnica.Padrao;
            if (c.Length > 6 && !System.Enum.TryParse(c[6].Trim(), true, out estilo)) estilo = EstiloTecnica.Padrao;
            Color? cor = null;
            if (c.Length > 7 && ColorUtility.TryParseHtmlString(c[7].Trim(), out var lida)) cor = lida;
            var escala = 1f;
            if (c.Length > 8 && float.TryParse(c[8].Trim().Replace(',', '.'), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var lidaEscala) && lidaEscala > 0f) escala = lidaEscala;
            var animacao = c.Length > 9 ? c[9].Trim() : null;
            var tecnica = new Tecnica { Nome = c[1].Trim(), Poder = poder, CustoMP = Mathf.Max(0, custo), Tipo = tipo, Atributo = elemento, Estilo = estilo, Cor = cor, Escala = escala,
                Animacao = string.IsNullOrEmpty(animacao) ? null : animacao, DaTabela = true };
            if (c.Length > 10) tecnica.AplicarAjustes(c[10]); // coluna Ajustes: area=..;vel=..;qtd=..;carga=..
            lista.Add(tecnica);
        }
    }
}
