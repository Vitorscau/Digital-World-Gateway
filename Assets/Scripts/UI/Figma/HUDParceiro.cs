using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// HUD do mapa (Figma: barra do parceiro + 5 botões).
/// - Liga os 5 botões que já estão na Map_Scene (imagens "Group 20" a "Group 24"):
///   Scan, Profile, Storage, Bag e Settings.
/// - Troca a barra do parceiro (imagem "Group 19", que tinha "30 Gabumon" desenhado) por uma versão
///   montada com as peças do Figma e os dados reais: retrato, nível, nome e EXP do parceiro.
/// - Mostra a tela "Level Up" quando o Tamer subiu de nível e o popup de recompensa das missões.
/// - Posiciona as peças da HUD nas medidas do Figma (Page 2, tela "2455"): a parte de baixo presa na borda de
///   baixo da tela e a bússola e o clima presos no topo da área segura, na largura da tela.
/// Montada por código ao abrir a Map_Scene.
/// </summary>
public class HUDParceiro : MonoBehaviour
{
    private static readonly (string sprite, Action abrir)[] Botoes =
    {
        ("Group 20", () => TelaFigma.Abrir<TelaScanLista>()),
        ("Group 21", () => TelaFigma.Abrir<TelaPerfil>()),
        ("Group 22", () => TelaFigma.Abrir<TelaStorage>()),
        ("Group 23", () => TelaFigma.Abrir<TelaBag>()),
        ("Group 24", () => TelaFigma.Abrir<TelaSettings>()),
    };

    private RectTransform _barra;
    private Image _retrato2D;
    private RawImage _retrato3D;
    private RetratoVivo _vivo;
    private Image _sprite; // sprite pixel art animada (quando a espécie tem)
    private BalaoNecessidade _balao; // balão do Digimon World com o que ele precisa (fome, cocô, sono, triste)
    private float _proximoAviso;
    private TMP_Text _nivel, _nome;
    private RectTransform _xpFundo, _xp;
    private bool _levelUpVerificado;
    private RectTransform _painelMissao;
    private Image _missaoIcone;
    private TMP_Text _missaoProgresso, _missaoTitulo, _missaoSubtitulo;
    private bool _atualizandoMissao;

    // Medidas do Figma (Page 2, tela "2455", 1029 x 2228): centro e largura de cada imagem, em px do Figma.
    private const float FigmaLargura = 1029f, FigmaAltura = 2228f;
    private static readonly (string sprite, float cx, float cy, float largura, bool topo)[] LayoutFigma =
    {
        ("Group 19", 513f, 1806f, 998f, false),   // barra do parceiro (com o retrato)
        ("Group 17", 514.5f, 2111f, 999f, false), // aba de missões (passa um pouco da borda de baixo)
        ("Group 20", 336f, 1777f, 124f, false),   // Scan
        ("Group 21", 476f, 1777f, 124f, false),   // Profile
        ("Group 22", 616f, 1777f, 124f, false),   // Storage
        ("Group 23", 756f, 1777f, 124f, false),   // Bag
        ("Group 24", 896f, 1777f, 124f, false),   // Settings
        ("safari", 945f, 95f, 82f, true),         // bússola
        ("Group (2)", 78.5f, 91.5f, 101f, true),  // clima
    };
    private readonly List<(Image img, int indice)> _pecas = new List<(Image, int)>();
    private Vector2Int _telaLayout;
    private Rect _seguroLayout;
    private int _versaoJanela = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Registrar()
    {
        SceneManager.sceneLoaded -= AoCarregar;
        SceneManager.sceneLoaded += AoCarregar;
        AoCarregar(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void AoCarregar(Scene cena, LoadSceneMode modo)
    {
        if (cena.name != Cenas.Mapa || FindFirstObjectByType<HUDParceiro>() != null) return;
        if (IrParaDigitamaSePreciso()) return;
        var hud = new GameObject("HUDParceiro");
        hud.AddComponent<HUDParceiro>();
        hud.AddComponent<AmigosNoMapa>(); // amigos por perto aparecem no mapa (e veem você)
    }

    private void Start()
    {
        TelaSettings.AplicarSom();
        var imagens = FindObjectsByType<Image>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var img in imagens)
        {
            if (img.sprite == null) continue;
            foreach (var (sprite, abrir) in Botoes)
            {
                if (img.sprite.name != sprite) continue;
                var b = img.GetComponent<Button>();
                if (b == null) b = img.gameObject.AddComponent<Button>();
                b.onClick.AddListener(() => abrir());
                img.raycastTarget = true;
                if (TemaUI.Win95) Win95UI.VirarBotao(img); // hexágono azul vira botão em relevo com o desenho preto
            }
            if (img.sprite.name == "Group 19") MontarBarra(img);
            if (img.sprite.name == "Group 17") MontarPainelMissao(img);
            var i = Array.FindIndex(LayoutFigma, p => p.sprite == img.sprite.name);
            if (i >= 0 && img.transform.parent != null && img.transform.parent.name == "HUD") _pecas.Add((img, i));
        }
        PerfilJogador.Mudou += Atualizar;
        TelaRecompensa.Fechou += AoFecharRecompensa;
        Atualizar();
        AplicarLayoutFigma();
        IndicadorDigilure.Criar(transform);
        MontarBotoesExtras();
    }

    /// <summary>Botões PvP e Eggs no canto direito do mapa, abaixo da bússola.</summary>
    private GameObject _botoesExtras;

    private void MontarBotoesExtras()
    {
        var area = FigmaUI.Tela(transform, "BotoesExtras", 60);
        _botoesExtras = area.GetComponentInParent<Canvas>().gameObject;
        const float e = 0.5f, w = 395f * e;
        FigmaUI.BotaoBack(area, FigmaUI.Largura - 30f - w, 170f, () => { if (!TelaFigma.AlgumaAberta && !Dialogo.Aberto) TelaFigma.Abrir<TelaPvp>(); }, "Coliseum", e);
        FigmaUI.BotaoBack(area, FigmaUI.Largura - 30f - w, 250f, () => { if (!TelaFigma.AlgumaAberta && !Dialogo.Aberto) TelaFigma.Abrir<TelaOvos>(); }, "Eggs", e);
    }

    private void AoFecharRecompensa() => _levelUpVerificado = false; // subiu de nível com a missão? mostra em seguida

    private void LateUpdate()
    {
        var tela = new Vector2Int(Screen.width, Screen.height);
        if (tela != _telaLayout || Screen.safeArea != _seguroLayout || _versaoJanela != Win95Shell.Versao) AplicarLayoutFigma();
    }

    /// <summary>
    /// Coloca cada peça da HUD no lugar e no tamanho do Figma, na largura da tela. As peças de baixo ficam
    /// presas na borda de baixo da tela; as de cima, no topo da área segura (abaixo do notch).
    /// </summary>
    private void AplicarLayoutFigma()
    {
        if (_pecas.Count == 0) return;
        var hud = (RectTransform)_pecas[0].img.transform.parent;
        var tela = hud.parent as RectTransform;
        if (tela == null || tela.rect.width < 1f || Screen.height <= 0) return;
        _telaLayout = new Vector2Int(Screen.width, Screen.height);
        _seguroLayout = Screen.safeArea;
        _versaoJanela = Win95Shell.Versao;

        hud.anchorMin = Vector2.zero;
        hud.anchorMax = Vector2.one;
        hud.offsetMin = hud.offsetMax = Vector2.zero;
        hud.localScale = Vector3.one;

        var s = tela.rect.width / FigmaLargura; // unidades do canvas por px do Figma
        // Tema Windows 95: a HUD fica dentro da janela (abaixo do título e do menu, acima da barra de tarefas).
        var notch = (Screen.height - Screen.safeArea.yMax + Win95Shell.TopoPx) / Screen.height * tela.rect.height;
        var pe = Win95Shell.BaixoPx / Screen.height * tela.rect.height;
        foreach (var (img, indice) in _pecas)
        {
            if (img == null) continue;
            var (_, cx, cy, largura, topo) = LayoutFigma[indice];
            var rt = img.rectTransform;
            var r = rt.rect;
            var sw = img.sprite.rect.width;
            var sh = img.sprite.rect.height;
            var exibida = img.preserveAspect ? Mathf.Min(r.width / sw, r.height / sh) * sw : r.width;
            if (exibida <= 0f) continue;
            var k = s * largura / exibida;
            rt.localScale = new Vector3(k, k, 1f);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, topo ? 1f : 0f);
            var alvo = new Vector2((cx - FigmaLargura / 2f) * s, topo ? -cy * s - notch : (FigmaAltura - cy) * s + pe);
            rt.anchoredPosition = alvo - r.center * k; // o centro da imagem cai no centro do Figma
        }
    }

    private void OnDestroy()
    {
        PerfilJogador.Mudou -= Atualizar;
        TelaRecompensa.Fechou -= AoFecharRecompensa;
        if (_vivo != null) Destroy(_vivo.gameObject);
    }

    private void AtualizarAviso()
    {
        if (_balao != null) _balao.Atualizar(PerfilJogador.Atual.Parceiro);
    }

    private float _proximaDigivolucao;

    // ------------------------------------------------------------ Esconder a HUD durante os diálogos
    private bool _hudVisivel = true;
    private readonly List<CanvasGroup> _gruposHud = new List<CanvasGroup>();

    /// <summary>Com um diálogo aberto no mapa, a HUD some (o personagem e a caixa de fala ficam sozinhos).</summary>
    private void MostrarHud(bool mostrar)
    {
        if (_hudVisivel == mostrar) return;
        _hudVisivel = mostrar;
        if (_gruposHud.Count == 0)
        {
            var alvos = new List<GameObject>();
            if (_pecas.Count > 0 && _pecas[0].img != null && _pecas[0].img.transform.parent != null) alvos.Add(_pecas[0].img.transform.parent.gameObject);
            foreach (var c in GetComponentsInChildren<Canvas>(true)) if (c.isRootCanvas || c.transform.parent == transform) alvos.Add(c.gameObject);
            foreach (var go in alvos)
            {
                var g = go.GetComponent<CanvasGroup>();
                if (g == null) g = go.AddComponent<CanvasGroup>();
                if (!_gruposHud.Contains(g)) _gruposHud.Add(g);
            }
        }
        foreach (var g in _gruposHud)
        {
            if (g == null) continue;
            g.alpha = mostrar ? 1f : 0f;
            g.blocksRaycasts = mostrar;
        }
    }

    private void Update()
    {
        MostrarHud(!Dialogo.Aberto && !TemaUI.Win95); // tema Windows 95: o mapa fica só com a janela (os menus estão no Start)
        // PvP e Eggs: só com a HUD na tela (somem no aviso "Stay Aware", nos diálogos e com uma tela aberta).
        if (_botoesExtras != null)
        {
            var ver = !TemaUI.Win95 && _barra != null && _barra.gameObject.activeInHierarchy && !Dialogo.Aberto && !TelaFigma.AlgumaAberta;
            if (_botoesExtras.activeSelf != ver) _botoesExtras.SetActive(ver);
        }
        if (Time.unscaledTime > _proximoAviso) { _proximoAviso = Time.unscaledTime + 30f; AtualizarAviso(); }
        VerificarOnline();
        // Desafio de duelo de um amigo: é ao vivo, então aparece mesmo com outra tela aberta (só não por cima de diálogo).
        if (_duelos.Count > 0 && !Dialogo.Aberto && !(TelaFigma.Aberta is TelaDuelo) && Tutoriais.JaViu("mapa"))
        {
            var c = _duelos[0];
            _duelos.RemoveAt(0);
            if (Rede.Agora - c.Em < Duelos.TempoConvite - 3) { TelaDuelo.Receber(c); return; }
        }
        // A contagem do grupo da raid acabou: a luta começa mesmo com a Bag ou a loja abertas (a tela da raid
        // do grupo cuida disso sozinha quando está aberta).
        Raids.VigiarGrupo(); // relê a sala: o host pode começar antes do tempo
        if (Raids.GrupoNaHora && !Dialogo.Aberto && !(TelaFigma.Aberta is TelaRaid tr && tr.Raid?.Id == Raids.MeuGrupo.Raid.Id))
        {
            if (TelaFigma.Aberta != null) TelaFigma.Aberta.Fechar();
            Raids.VoltarAoFechar = false;
            if (Raids.VerificarGrupo()) return;
        }
        // Foi da raid para a Bag/loja e fechou: volta para a raid (no tema Windows 95 a volta é pela aba "Raid").
        if (Raids.VoltarAoFechar && !TelaFigma.AlgumaAberta && !Dialogo.Aberto)
        {
            Raids.VoltarAoFechar = false;
            var r = Raids.DaAba;
            if (!TemaUI.Win95 && r != null) { TelaRaid.Abrir(r, Raids.PontoVisitado); return; }
        }
        // Espera a tela de aviso inicial ("Stay Aware") sair antes de anunciar o Level Up.
        if (_barra == null || !_barra.gameObject.activeInHierarchy || TelaFigma.AlgumaAberta || Dialogo.Aberto) return;
        if (TelaRecompensa.MostrarProxima()) return; // recompensas de missão concluída
        if (!_levelUpVerificado)
        {
            _levelUpVerificado = true;
            TelaLevelUp.MostrarSePreciso();
            return;
        }
        if (Raids.AbrirAoVoltar != null)
        {
            // Voltou de uma luta de raid: reabre a raid (resgatar a recompensa ou lutar de novo).
            var raid = Raids.AbrirAoVoltar;
            Raids.AbrirAoVoltar = null;
            TelaRaid.Abrir(raid, null);
            return;
        }
        if (Pvp.AbrirAoVoltar)
        {
            Pvp.AbrirAoVoltar = false;
            TelaFigma.Abrir<TelaPvp>();
            return;
        }
        if (Duelos.AbrirAmigosAoVoltar)
        {
            Duelos.AbrirAmigosAoVoltar = false;
            TelaFigma.Abrir<TelaAmigos>();
            return;
        }
        if (Time.unscaledTime < _proximoDialogo) return;
        _proximoDialogo = Time.unscaledTime + 1.5f;
        var pronto = Ovos.ProximoPronto(PerfilJogador.Atual);
        // Ovo chocando! (Storage cheio: avisa só de vez em quando, o ovo espera.)
        if (pronto != null && Tutoriais.JaViu("mapa") && (!PerfilJogador.Atual.StorageCheio || Time.unscaledTime > _proximoAvisoStorage))
        {
            if (PerfilJogador.Atual.StorageCheio) _proximoAvisoStorage = Time.unscaledTime + 300f;
            TelaChocarOvo.Mostrar(pronto);
            if (!PerfilJogador.Atual.StorageCheio) return;
        }
        if (_convites.Count > 0 && Tutoriais.JaViu("mapa"))
        {
            var (r, de) = _convites[0];
            _convites.RemoveAt(0);
            if (r.Ativa) { TelaConviteRaid.Mostrar(r, de); return; }
        }
        if (_pedidosAmizade.Count > 0 && Tutoriais.JaViu("mapa"))
        {
            var p = _pedidosAmizade[0];
            _pedidosAmizade.RemoveAt(0);
            Amigos.MarcarAvisado(p.Uid);
            MostrarPedidoAmizade(p);
            return;
        }
        if (DialogoDoMapa()) return;                        // tutorial e pedidos do Jijimon
        if (TelaRecompensaDiaria.MostrarSePreciso()) return; // recompensa diária (uma vez por dia)
        // Hora de digivolver? (nível ou idade, e o caminho pelas condições de cuidado)
        if (Time.unscaledTime < _proximaDigivolucao) return;
        _proximaDigivolucao = Time.unscaledTime + 5f;
        var parceiro = PerfilJogador.Atual.Parceiro;
        var nova = Digivolucao.Verificar(parceiro);
        if (nova != null)
            TelaDigivolucao.Abrir(parceiro, nova, f =>
            {
                var controlador = FindFirstObjectByType<DigimonController>();
                if (controlador != null) controlador.SetDigimon(f);
                Tutoriais.Agendar("digivolucao");
            });
    }

    private float _proximoDialogo;

    /// <summary>Chegou um pedido de amizade: janela com Accept / Later (no tema antigo, só um aviso).</summary>
    private static void MostrarPedidoAmizade(Amigos.Ficha p)
    {
        var nome = string.IsNullOrEmpty(p.Nome) ? "A Tamer" : p.Nome;
        if (!TemaUI.Win95)
        {
            AvisoNaTela.Mostrar($"Friend request from {nome}! Open Friends to answer.");
            return;
        }
        Win95Shell.Pergunta("Friend request", $"{nome} (Tamer level {p.Nivel}) wants to be your friend!", "amigo_add", null,
            ("Accept", () => Rede.Rodar(Amigos.Aceitar(p, msg =>
            {
                Amigos.PedidosPendentes = Mathf.Max(0, Amigos.PedidosPendentes - 1);
                AvisoNaTela.Mostrar(msg);
            }))),
            ("Later", null));
    }

    // ------------------------------------------------------------ Online (amigos e convites de raid)

    private readonly List<(InfoRaid raid, string de)> _convites = new List<(InfoRaid, string)>();
    private readonly HashSet<string> _convitesVistos = new HashSet<string>();
    private float _proximosConvites = 5f, _proximaPublicacao = 3f, _proximosPedidos = 8f, _proximosDuelos = 4f;
    private readonly List<Duelos.Convite> _duelos = new List<Duelos.Convite>();
    private readonly HashSet<string> _duelosVistos = new HashSet<string>();
    private bool _buscandoDuelos;
    private float _proximoAvisoStorage; // ovo pronto com o Storage cheio: avisa a cada 5 min
    private readonly List<Amigos.Ficha> _pedidosAmizade = new List<Amigos.Ficha>();

    private void VerificarOnline()
    {
        if (!Rede.Online) return;
        AvisosOnline.Atualizar(); // avisos com o jogo fechado (só muda algo quando o login ou a opção mudam)
        if (Time.unscaledTime > _proximosPedidos)
        {
            // Pedidos de amizade novos: uma janela para cada um (e o número no ícone Friends).
            _proximosPedidos = Time.unscaledTime + 45f;
            Rede.Rodar(Amigos.Pedidos(lista =>
            {
                Amigos.PedidosPendentes = lista.Count;
                foreach (var p in lista)
                    if (!Amigos.JaAvisado(p.Uid) && !_pedidosAmizade.Exists(x => x.Uid == p.Uid)) _pedidosAmizade.Add(p);
            }));
        }
        if (Time.unscaledTime > _proximaPublicacao)
        {
            _proximaPublicacao = Time.unscaledTime + 180f; // "visto por último" para os amigos
            Rede.Rodar(Amigos.Publicar());
        }
        if (Time.unscaledTime > _proximosDuelos && !_buscandoDuelos)
        {
            // Desafios de duelo: olha com frequência (o amigo está esperando ao vivo).
            _proximosDuelos = Time.unscaledTime + 4f;
            _buscandoDuelos = true;
            Rede.Rodar(Duelos.Recebidos(lista =>
            {
                _buscandoDuelos = false;
                foreach (var c in lista)
                    if (_duelosVistos.Add(c.Id)) _duelos.Add(c);
            }));
        }
        if (Time.unscaledTime > _proximosConvites)
        {
            _proximosConvites = Time.unscaledTime + 45f;
            Rede.Rodar(Raids.Convites(lista =>
            {
                foreach (var c in lista)
                    if (_convitesVistos.Add(c.raid.Id))
                    {
                        _convites.Add(c);
                        AvisosOnline.MarcarVisto("raid_" + c.raid.Id); // já vai aparecer no jogo: sem notificação depois
                    }
            }));
        }
    }

    /// <summary>
    /// Diálogos do Jijimon no mapa, em ordem: o primeiro explica a HUD; cada um dos outros aparece quando o
    /// pedido anterior (missão de personagem) termina, e entrega o próximo pedido.
    /// </summary>
    private static readonly (string pedidoAnterior, string dialogo)[] DialogosMapa =
    {
        (null, "mapa"),
        ("npc_dados1", "pedido_batalha"),
        ("npc_vencer1", "pedido_cuidado"),
        ("npc_alimentar1", "pedido_scan"),
        ("npc_capturar1", "pedido_lure"),
        ("npc_lure", "pedido_andar"),
    };

    /// <summary>
    /// Diálogos da história (Resources/Dialogos/hist_&lt;id&gt;_inicio e _fim): o "fim" de cada passo já concluído e,
    /// depois, o "inicio" do passo atual. Cada um aparece uma vez só.
    /// </summary>
    private static bool DialogoDaHistoria(PerfilJogador p)
    {
        var feitos = Mathf.Max(0, p.historiaPasso);
        var i = 0;
        foreach (var cap in Missoes.Historia)
            foreach (var passo in cap.Passos)
            {
                if (i < feitos)
                {
                    var fim = $"hist_{passo.Id}_fim";
                    if (!Tutoriais.JaViu(fim) && Tutoriais.Mostrar(fim)) return true;
                }
                else if (i == feitos)
                {
                    var inicio = $"hist_{passo.Id}_inicio";
                    return !Tutoriais.JaViu(inicio) && Tutoriais.Mostrar(inicio);
                }
                i++;
            }
        return false;
    }

    private static bool DialogoDoMapa()
    {
        if (Tutoriais.MostrarAgendado()) return true; // ex.: explicação depois da primeira digivolução
        // Primeiro selvagem com o anel vermelho por perto: o Jijimon explica que ele é bem mais forte.
        if (CorDificuldade.ApareceuVermelho && Tutoriais.JaViu("mapa") && !Tutoriais.JaViu("anel_vermelho"))
            return Tutoriais.Mostrar("anel_vermelho");
        var p = PerfilJogador.Atual;
        if (DialogoDaHistoria(p)) return true;
        foreach (var (anterior, dialogo) in DialogosMapa)
        {
            if (Tutoriais.JaViu(dialogo)) continue;
            if (anterior != null && !p.missoesNpc.Exists(m => m.id == anterior && m.resgatada)) continue;
            return Tutoriais.Mostrar(dialogo);
        }
        return false;
    }

    /// <summary>Jogo novo (sem Digitama escolhido): vai direto para a escolha do ovo.</summary>
    private static bool IrParaDigitamaSePreciso()
    {
        if (PerfilJogador.Atual.inicioFeito) return false;
        TelaCarregamento.Ir(Cenas.Digitama);
        return true;
    }

    /// <summary>
    /// Monta a barra do parceiro por cima da imagem antiga, nas medidas do Figma.
    /// A imagem "Group 19" tem 998 x 259; as peças são posicionadas na mesma escala.
    /// </summary>
    private void MontarBarra(Image antiga)
    {
        var antigaRt = (RectTransform)antiga.transform;
        antiga.color = new Color(1, 1, 1, 0); // some com o "30 Gabumon" desenhado, mas continua ocupando o lugar

        // A imagem antiga é desenhada "preservando a proporção" dentro de um retângulo maior:
        // a barra fica centralizada nele. As peças vão nessa área visível.
        var r = antigaRt.rect;
        var k = antiga.preserveAspect ? Mathf.Min(r.width / 998f, r.height / 259f) : r.width / 998f;
        _barra = new GameObject("BarraParceiro", typeof(RectTransform)).GetComponent<RectTransform>();
        _barra.SetParent(antigaRt, false);
        _barra.anchorMin = _barra.anchorMax = new Vector2(0.5f, 0.5f);
        _barra.pivot = new Vector2(0.5f, 0.5f);
        _barra.anchoredPosition = Vector2.zero; // âncora no centro do retângulo antigo
        _barra.sizeDelta = new Vector2(998f * k, 259f * k);

        RectTransform Peca(string nome, float x, float y, float w, float h)
        {
            var go = new GameObject(nome, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(_barra, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x * k, -y * k);
            rt.sizeDelta = new Vector2(w * k, h * k);
            return rt;
        }

        var painel = Peca("Painel", 1f, 41f, 998f, 222f);
        FigmaUI.Imagem(painel, FigmaUI.S("hud_painel_parceiro"));

        // Quadro do retrato: paisagem pixel art recortada no formato da "torre" do painel, com a sprite
        // animada do parceiro em pé no campo.
        var quadro = Peca("QuadroRetrato", 1f, 41f, 998f, 222f);
        FigmaUI.Imagem(quadro, FigmaUI.S("retrato_mascara"));
        quadro.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var paisagem = Peca("Paisagem", 9f, 44f, 160f, 176f);
        paisagem.SetParent(quadro, true);
        FigmaUI.Imagem(paisagem, FigmaUI.S("retrato_paisagem"));
        var sprite = Peca("Sprite", 25f, 84f, 128f, 128f); // 16 px x 8, em pé no campo
        sprite.SetParent(quadro, true);
        _sprite = FigmaUI.Imagem(sprite, null);
        _sprite.preserveAspect = true;

        // Retrato: arte 2D do Gabumon (Figma) ou foto 3D dos outros parceiros.
        var retrato = Peca("Retrato", 8f, 4f, 217f, 228f);
        _retrato2D = FigmaUI.Imagem(retrato, FigmaUI.S("hud_retrato_parceiro"));
        _retrato2D.preserveAspect = true;
        var foto = Peca("Foto", 0f, -10f, 235f, 235f);
        _retrato3D = foto.gameObject.AddComponent<RawImage>();
        _retrato3D.raycastTarget = false; // a foto 3D é maior que o quadro: não pode pegar o toque do botão ao lado
        // Tocar no quadro do parceiro abre a cena de cuidado (V-Pet em AR). A área de toque é só o quadro
        // (antes era a foto inteira, que em algumas telas cobria o botão do Digivice).
        var toque = Peca("ToqueRetrato", 9f, 44f, 160f, 176f);
        var alvoToque = FigmaUI.Imagem(toque, null, new Color(0, 0, 0, 0));
        alvoToque.raycastTarget = true;
        var botao = toque.gameObject.AddComponent<Button>();
        botao.targetGraphic = alvoToque;
        botao.onClick.AddListener(() => { if (!TelaFigma.AlgumaAberta) TelaCarregamento.Ir(Cenas.Cuidado); });

        // Balão do Digimon World com o que ele precisa (no lugar do antigo "!"), saindo do canto do quadro.
        _balao = BalaoNecessidade.Criar(Peca("Balao", 108f, -52f, 104f, 111f)); // 31 x 33 px da imagem, ampliados

        // Em cima da barra: o nome do parceiro à esquerda (logo depois do quadro) e o DP alinhado à direita da barra.
        _nivel = FigmaUI.Texto(Peca("DP", 184f, 131f, 791.5f, 80f), "", 48f * k, FigmaUI.Peso.Negrito, TextAlignmentOptions.BottomRight);
        FigmaUI.Esticar(_nivel.rectTransform);
        _nome = FigmaUI.Texto(Peca("Nome", 184f, 131f, 560f, 80f), "", 48f * k, FigmaUI.Peso.Normal, TextAlignmentOptions.BottomLeft);
        FigmaUI.Esticar(_nome.rectTransform);

        // Barra de EXP de ponta a ponta da faixa de baixo (começa embaixo do quadro).
        _xpFundo = Peca("BarraFundo", 50f, 225f, 925.5f, 18f);
        FigmaUI.Imagem(_xpFundo, FigmaUI.S("hud_barra_fundo"));
        _xp = Peca("BarraEXP", 57f, 229f, 918f, 10f);
        var xpImg = FigmaUI.Imagem(_xp, FigmaUI.S("hud_barra_xp"));
        xpImg.type = Image.Type.Filled;
        xpImg.fillMethod = Image.FillMethod.Horizontal;
    }

    /// <summary>
    /// Troca o painel de missão desenhado (imagem "Group 17", com "Delete Digimon..." fixo) por um painel com a
    /// missão acompanhada de verdade: ícone, progresso, título e de onde ela é. Tocar abre a tela de missões
    /// (o botão da cena já chama MissionMenuController.AbrirMenuMissoes).
    /// </summary>
    private void MontarPainelMissao(Image antiga)
    {
        var antigaRt = (RectTransform)antiga.transform;
        antiga.color = new Color(1, 1, 1, 0); // continua recebendo o toque
        var r = antigaRt.rect;
        var k = antiga.preserveAspect ? Mathf.Min(r.width / 999f, r.height / 309f) : r.width / 999f;
        _painelMissao = new GameObject("PainelMissao", typeof(RectTransform)).GetComponent<RectTransform>();
        _painelMissao.SetParent(antigaRt, false);
        _painelMissao.anchorMin = _painelMissao.anchorMax = new Vector2(0.5f, 0.5f);
        _painelMissao.sizeDelta = new Vector2(999f * k, 309f * k);

        RectTransform Peca(string nome, float x, float y, float w, float h)
        {
            var rt = FigmaUI.Local(_painelMissao, nome, x * k, y * k, w * k, h * k);
            return rt;
        }

        FigmaUI.Imagem(Peca("Fundo", 0f, 0f, 999f, 309f), FigmaUI.S("hud_painel_missao"));
        var icone = Peca("Icone", 50f, 72f, 98f, 108f);
        FigmaUI.Imagem(icone, FigmaUI.S("hud_icone_missao_fundo"));
        _missaoIcone = FigmaUI.Imagem(FigmaUI.Local(icone, "Glifo", 24f * k, 28f * k, 50f * k, 50f * k), null);
        _missaoIcone.preserveAspect = true;
        if (TemaUI.Win95) _missaoIcone.color = Win95UI.Texto; // ícone branco vira preto no campo branco
        _missaoProgresso = FigmaUI.Texto(Peca("Progresso", 20f, 185f, 158f, 50f), "", 36f * k, FigmaUI.Peso.Normal, TextAlignmentOptions.Center);
        FigmaUI.Esticar(_missaoProgresso.rectTransform);
        _missaoProgresso.enableAutoSizing = true;
        _missaoProgresso.fontSizeMin = 20f * k;
        _missaoProgresso.fontSizeMax = 36f * k;
        _missaoTitulo = FigmaUI.Texto(Peca("Titulo", 205f, 82f, 750f, 70f), "", 44f * k, FigmaUI.Peso.Negrito, TextAlignmentOptions.MidlineLeft);
        FigmaUI.Esticar(_missaoTitulo.rectTransform);
        _missaoTitulo.overflowMode = TextOverflowModes.Ellipsis;
        _missaoSubtitulo = FigmaUI.Texto(Peca("Subtitulo", 205f, 158f, 750f, 56f), "", 36f * k, FigmaUI.Peso.Normal, TextAlignmentOptions.MidlineLeft);
        FigmaUI.Esticar(_missaoSubtitulo.rectTransform);
        _missaoSubtitulo.overflowMode = TextOverflowModes.Ellipsis;
        AtualizarMissao();
    }

    private void AtualizarMissao()
    {
        if (_painelMissao == null || _atualizandoMissao) return; // a consulta pode salvar o perfil e chamar isto de novo
        _atualizandoMissao = true;
        try
        {
            var m = Missoes.Acompanhada(out var subtitulo);
            _missaoSubtitulo.text = subtitulo;
            _missaoIcone.gameObject.SetActive(m.HasValue);
            if (m.HasValue)
            {
                var (def, prog) = m.Value;
                _missaoTitulo.text = def.Titulo;
                _missaoProgresso.text = Missoes.TextoProgresso(def, prog.progresso);
                _missaoIcone.sprite = FigmaUI.S(ListaMissoes.NomeIcone(def.Tipo));
            }
            else
            {
                _missaoTitulo.text = "Missions";
                _missaoProgresso.text = "";
            }
        }
        finally { _atualizandoMissao = false; }
    }

    private void Atualizar()
    {
        AtualizarMissao();
        if (_barra == null) return;
        var d = PerfilJogador.Atual.Parceiro;
        var ficha = d?.Ficha;
        var nome = ficha != null ? ficha.Name.Trim() : d?.especie ?? "";
        _nivel.text = d != null && ficha != null ? $"<size=75%>DP</size> {CrescimentoDigimon.DP(d)}" : ""; // DP à direita da barra
        _nome.text = nome;
        // A barra (antes EXP) mostra o tempo até a próxima digivolução.
        _xp.GetComponent<Image>().fillAmount = d != null ? Digivolucao.FracaoTempo(d) : 0f;

        // Sprite pixel art animada do parceiro. A foto continua lá, transparente, só para receber o toque.
        var temSprite = SpritesDigimon.Mostrar(_sprite, ficha);
        _sprite.enabled = temSprite;
        if (temSprite)
        {
            if (_vivo != null) { Destroy(_vivo.gameObject); _vivo = null; }
            _retrato2D.gameObject.SetActive(false);
            _retrato3D.texture = null;
            _retrato3D.color = new Color(1, 1, 1, 0);
            AtualizarAviso();
            return;
        }

        // Sem sprite: rosto 3D animado do parceiro (no lugar da arte 2D do Gabumon).
        if (_vivo == null || _vivo.Ficha != ficha)
        {
            if (_vivo != null) Destroy(_vivo.gameObject);
            _vivo = RetratoVivo.Criar(ficha);
        }
        var temVivo = _vivo != null;
        _retrato2D.gameObject.SetActive(!temVivo);
        _retrato3D.texture = temVivo ? _vivo.Textura : RetratoDigimon.Obter(ficha, 256);
        _retrato3D.color = _retrato3D.texture != null ? Color.white : new Color(1, 1, 1, 0);
        AtualizarAviso();
    }
}
