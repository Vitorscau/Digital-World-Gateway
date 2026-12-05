using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Amigos: o meu código (com botão de copiar), adicionar pelo código, pedidos recebidos (aceitar/recusar) e a lista de
/// amigos (nível, parceiro, visto por último). Aberta para convidar numa raid, cada amigo ganha o botão "Invite".
/// Precisa de conta Google conectada (Settings).
/// </summary>
public class TelaAmigos : TelaFigma
{
    private const float LinhaW = 884f;

    private InfoRaid _raid;          // != null: modo convite de raid
    private PontoDados _pontoRaid;
    private RectTransform _lista;
    private TMP_InputField _campo;
    private TMP_Text _aviso;
    private string _confirmarRemover;

    public static TelaAmigos AbrirParaConvidar(InfoRaid raid, PontoDados ponto)
    {
        var t = Abrir<TelaAmigos>();
        t._raid = raid;
        t._pontoRaid = ponto;
        t.Recarregar();
        return t;
    }

    protected override void Construir()
    {
        MontarMolduraComTitulo("Friends");
        if (!Rede.Online)
        {
            var t = FigmaUI.TextoEm(Raiz, 107f, 600f, 815f, 400f,
                "Sign in with Google in Settings to add friends, see them online and invite them to raids.", 40f, FigmaUI.Peso.Normal);
            t.textWrappingMode = TextWrappingModes.Normal;
            FigmaUI.BotaoLargo(Raiz, 87f, 1100f, "Open Settings", () => Abrir<TelaSettings>());
            FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);
            return;
        }

        // Meu código.
        FigmaUI.CaixaVidro(Raiz, 87f, 215f, 855f, 200f);
        FigmaUI.TextoEm(Raiz, 107f, 228f, 520f, 50f, "Your friend code", 34f, FigmaUI.Peso.Normal, TextAlignmentOptions.Left);
        FigmaUI.TextoEm(Raiz, 107f, 285f, 520f, 100f, Amigos.Formatar(Amigos.MeuCodigo), 70f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left)
            .color = EstiloUI.Atual.Destaque;
        FigmaUI.BotaoBack(Raiz, 640f, 265f, () =>
        {
            GUIUtility.systemCopyBuffer = Amigos.Formatar(Amigos.MeuCodigo);
            AvisoNaTela.Mostrar("Friend code copied! Send it to your friends.");
        }, "Copy", 0.68f);

        // Adicionar pelo código.
        _campo = TelaStorage.CampoBusca(Raiz, 450f, null);
        _campo.placeholder.GetComponent<TMP_Text>().text = "Friend code (XXXX-XXXX)";
        _campo.characterLimit = 9;
        FigmaUI.BotaoLargo(Raiz, 87f, 600f, "Add friend", () =>
        {
            var codigo = _campo.text;
            StartCoroutine(Amigos.EnviarPedido(codigo, msg => { Aviso(msg); _campo.text = ""; }));
        });
        _aviso = FigmaUI.TextoEm(Raiz, 87f, 745f, 855f, 50f, "", 32f, FigmaUI.Peso.Normal);
        FigmaUI.Divisor(Raiz, 815f);

        var area = FigmaUI.Ret(Raiz, "Lista", 71f, 835f, LinhaW, 1180f);
        _lista = TelaStorage.Rolagem(area);
        var v = _lista.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 14f;
        v.childControlHeight = v.childControlWidth = false;
        v.childForceExpandHeight = false;

        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Voltar);
        // Duelo por NFC: encostar o celular no de outro Tamer (não precisa ser amigo).
        FigmaUI.BotaoBack(Raiz, 30f, 2061.5f + 15f, TelaDuelo.Nfc, "NFC Duel", 0.7f);
        Rede.Rodar(Amigos.Publicar());
        Recarregar();
    }

    private void Voltar()
    {
        if (_raid != null) TelaRaid.Abrir(_raid, _pontoRaid);
        else Fechar();
    }

    private void Aviso(string msg)
    {
        if (_aviso != null) _aviso.text = msg;
        AvisoNaTela.Mostrar(msg);
    }

    private Coroutine _carregando;

    private void Recarregar()
    {
        if (_lista == null) return;
        if (_carregando != null) StopCoroutine(_carregando);
        _carregando = StartCoroutine(Carregar());
    }

    private IEnumerator Carregar()
    {
        foreach (Transform c in _lista) Destroy(c.gameObject);
        Titulo(_raid != null ? $"Invite to the {_raid.Ficha?.Name.Trim()} raid" : "Loading...");
        List<Amigos.Ficha> pedidos = null, amigos = null;
        yield return Amigos.Pedidos(l => pedidos = l);
        if (pedidos != null)
        {
            Amigos.PedidosPendentes = pedidos.Count;
            foreach (var p in pedidos) Amigos.MarcarAvisado(p.Uid); // já viu aqui: sem janela nem notificação depois
        }
        yield return Amigos.Lista(l => amigos = l);
        foreach (Transform c in _lista) Destroy(c.gameObject);

        if (_raid != null) Titulo($"Invite to the {_raid.Ficha?.Name.Trim()} raid");
        if (pedidos != null && pedidos.Count > 0 && _raid == null)
        {
            Titulo($"Friend requests ({pedidos.Count})");
            foreach (var p in pedidos) LinhaPedido(p);
        }
        Titulo($"Friends ({amigos?.Count ?? 0})");
        if (amigos == null || amigos.Count == 0) Texto("No friends yet. Share your code!");
        else foreach (var a in amigos) LinhaAmigo(a);
    }

    private RectTransform Bloco(string nome, float altura)
    {
        var rt = (RectTransform)new GameObject(nome, typeof(RectTransform)).transform;
        rt.SetParent(_lista, false);
        rt.sizeDelta = new Vector2(LinhaW, altura);
        return rt;
    }

    private void Titulo(string texto) =>
        FigmaUI.TextoLocal(Bloco("Titulo", 70f), 0f, 10f, LinhaW, 60f, texto, 40f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left).color = EstiloUI.Atual.Destaque;

    private void Texto(string texto) =>
        FigmaUI.TextoLocal(Bloco("Texto", 80f), 0f, 0f, LinhaW, 80f, texto, 34f, FigmaUI.Peso.Normal, TextAlignmentOptions.Left);

    private RectTransform Cartao(Amigos.Ficha f, string detalhe, float altura = 190f)
    {
        var rt = Bloco(f.Uid, altura);
        FigmaUI.PainelAzul(rt, false);
        var ficha = CatalogoDigimon.Buscar(f.Parceiro);
        var foto = FigmaUI.Local(rt, "Parceiro", 20f, 20f, 150f, 150f);
        FigmaUI.Imagem(foto, FigmaUI.Arredondado(), TelaStorage.CorClaraDoElemento(ficha)).type = Image.Type.Sliced;
        if (ficha != null)
        {
            if (SpritesDigimon.Tem(ficha)) SpritesDigimon.Mostrar(FigmaUI.Imagem(FigmaUI.Local(rt, "Sprite", 31f, 31f, 128f, 128f), null), ficha);
            else
            {
                var img = FigmaUI.Local(rt, "Foto", 20f, 20f, 150f, 150f).gameObject.AddComponent<RawImage>();
                img.texture = RetratoDigimon.Obter(ficha, 256);
                img.raycastTarget = false;
            }
        }
        FigmaUI.TextoLocal(rt, 190f, 25f, 420f, 60f, f.Nome, 42f, FigmaUI.Peso.Negrito, TextAlignmentOptions.Left);
        var d = FigmaUI.TextoLocal(rt, 190f, 90f, 420f, altura - 110f, detalhe, 30f, FigmaUI.Peso.Normal, TextAlignmentOptions.TopLeft);
        d.textWrappingMode = TextWrappingModes.Normal;
        return rt;
    }

    private void LinhaPedido(Amigos.Ficha p)
    {
        var rt = Cartao(p, $"Lv {p.Nivel}  ·  wants to be your friend");
        FigmaUI.BotaoBack(rt, 0f, 0f, () => StartCoroutine(AceitarRotina(p)), "Accept", 0.55f).transform.SetParent(rt, false);
        Posicionar(rt.Find("Botao_Accept") as RectTransform, 640f, 18f);
        FigmaUI.BotaoBack(rt, 0f, 0f, () => StartCoroutine(RecusarRotina(p)), "Decline", 0.55f);
        Posicionar(rt.Find("Botao_Decline") as RectTransform, 640f, 100f);
    }

    private void LinhaAmigo(Amigos.Ficha a)
    {
        var parceiro = CatalogoDigimon.Buscar(a.Parceiro);
        var visto = a.VistoTexto;
        // Amigo numa raid (que eu ainda não venci): mostra qual e o botão Join (entra na sala dele, se ainda estiver aberta).
        var raid = _raid == null && a.Raid != null && !Raids.Vencida(a.Raid) ? a.Raid : null;
        var naRaid = raid != null ? $"\n<color=#FF6B70>In a {raid.Estrelas}-star raid: {raid.Ficha.Name.Trim()}</color>" : "";
        var rt = Cartao(a, $"Lv {a.Nivel}" + (parceiro != null ? $"  ·  {parceiro.Name.Trim()}" : "") + (visto.Length > 0 ? $"\n{visto}" : "") + naRaid,
            raid != null ? 272f : 190f);
        if (raid != null)
        {
            FigmaUI.BotaoBack(rt, 0f, 0f, () =>
            {
                if (Dialogo.Aberto) return;
                TelaRaid.Abrir(raid, null); // Join lá dentro entra na sala do amigo (raid.Sala)
            }, "Join", 0.55f);
            Posicionar(rt.Find("Botao_Join") as RectTransform, 640f, 182f);
        }
        if (_raid != null)
        {
            FigmaUI.BotaoBack(rt, 0f, 0f, () => StartCoroutine(Raids.Convidar(a, _raid, Aviso)), "Invite", 0.55f);
            Posicionar(rt.Find("Botao_Invite") as RectTransform, 640f, 58f);
        }
        else
        {
            // Tocar no amigo (ou em Duel) desafia para um duelo ao vivo.
            FigmaUI.BotaoEm(rt, () => TelaDuelo.Desafiar(a)).transition = Selectable.Transition.None;
            FigmaUI.BotaoBack(rt, 0f, 0f, () => TelaDuelo.Desafiar(a), "Duel", 0.55f);
            Posicionar(rt.Find("Botao_Duel") as RectTransform, 640f, 18f);
            var rotulo = _confirmarRemover == a.Uid ? "Sure?" : "Remove";
            FigmaUI.BotaoBack(rt, 0f, 0f, () =>
            {
                if (_confirmarRemover != a.Uid) { _confirmarRemover = a.Uid; Recarregar(); return; }
                _confirmarRemover = null;
                StartCoroutine(RemoverRotina(a));
            }, rotulo, 0.55f);
            Posicionar(rt.Find("Botao_" + rotulo) as RectTransform, 640f, 100f);
        }
    }

    /// <summary>Botão (criado com BotaoBack, posicionado na tela) movido para dentro do cartão.</summary>
    private static void Posicionar(RectTransform b, float x, float y)
    {
        if (b == null) return;
        b.anchorMin = b.anchorMax = new Vector2(0f, 1f);
        b.pivot = new Vector2(0f, 1f);
        b.anchoredPosition = new Vector2(x, -y);
    }

    private IEnumerator AceitarRotina(Amigos.Ficha p)
    {
        yield return Amigos.Aceitar(p, Aviso);
        Recarregar();
    }

    private IEnumerator RecusarRotina(Amigos.Ficha p)
    {
        yield return Amigos.Recusar(p);
        Recarregar();
    }

    private IEnumerator RemoverRotina(Amigos.Ficha a)
    {
        yield return Amigos.Remover(a);
        Aviso($"{a.Nome} was removed.");
        Recarregar();
    }
}
