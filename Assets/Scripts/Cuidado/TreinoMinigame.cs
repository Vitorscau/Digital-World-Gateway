using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Treino do V-Pet: escolhe o treino (Physical, Wisdom, Offense, Defense, Mental, Resolve, Agility) e faz 5 rodadas de
/// "toque quando o anel encostar no círculo". Cada acerto vira pontos de treino: o status escolhido sobe e o vizinho
/// sobe a metade (estilo academia do Next Order; CrescimentoDigimon), até o teto do estágio. O Digimon faz o golpe de cada rodada no AR.
/// </summary>
public class TreinoMinigame : MonoBehaviour
{
    private const int Rodadas = 5;
    private const float TamanhoInicial = 640f;
    /// <summary>Distância (px) entre o anel e o círculo para valer Perfect / Good.</summary>
    private const float JanelaPerfeito = 25f, JanelaBom = 70f;
    /// <summary>Pontos de treino a mais por acertar todas as rodadas.</summary>
    private const int BonusSemErro = 2;
    private static readonly Color CorAnel = new Color(1f, 0.85f, 0.2f);
    private static readonly Color CorPerfeito = new Color(1f, 0.82f, 0.15f);
    private static readonly Color CorBom = new Color(0.45f, 1f, 0.55f);
    private static readonly Color CorErro = new Color(1f, 0.45f, 0.45f);
    /// <summary>Quanto custa cada treino (pago ao escolher o status): sobe com o estágio do Digimon.</summary>
    public static int CustoBits(DigimonSalvo d)
    {
        switch (d?.Ficha != null ? d.Ficha.Stage : DigimonStage.Rookie)
        {
            case DigimonStage.Fresh: return 10;
            case DigimonStage.InTraining: return 15;
            case DigimonStage.Rookie: return 50;
            case DigimonStage.Champion: return 100;
            case DigimonStage.Ultimate: case DigimonStage.Armor: return 150;
            default: return 200; // Mega, Hybrid, Burst Mode, Fusion, Super Ultimate
        }
    }
    private const float TamanhoAlvo = 230f;
    private const float CentroX = FigmaUI.Largura / 2f, CentroY = 1110f;

    private DigimonVirtual _pet;
    private DigimonSalvo _d;
    private string _nome;
    private Action _aoFechar;
    private RectTransform _raiz;
    private TMP_Text _titulo, _texto, _retorno;
    private GameObject _escolhas;
    private RectTransform _anel, _alvo;
    private StatusTreino _status;
    private bool _tocou;

    public static TreinoMinigame Abrir(RectTransform canvas, DigimonVirtual pet, DigimonSalvo d, string nome, Action aoFechar)
    {
        var fundo = FigmaUI.Ret(canvas, "Treino", 0, 0, FigmaUI.Largura, FigmaUI.Altura);
        var img = FigmaUI.Imagem(fundo, null, new Color(0f, 0f, 0f, 0.35f));
        img.raycastTarget = true;
        // Por cima das janelinhas do Digimon (PopupDigimon, 460) para elas não atrapalharem; abaixo dos avisos (500).
        var camada = fundo.gameObject.AddComponent<Canvas>();
        camada.overrideSorting = true;
        camada.sortingOrder = 480;
        fundo.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        var t = fundo.gameObject.AddComponent<TreinoMinigame>();
        t._raiz = fundo;
        t._pet = pet;
        t._d = d;
        t._nome = nome;
        t._aoFechar = aoFechar;
        t.Montar();
        return t;
    }

    private void Montar()
    {
        FigmaUI.CaixaVidro(_raiz, 87f, 560f, 855f, 1080f);
        _titulo = FigmaUI.TextoEm(_raiz, 87f, 585f, 855f, 80f, "Training", 62f, FigmaUI.Peso.Negrito);
        _texto = FigmaUI.TextoEm(_raiz, 127f, 675f, 775f, 100f,
            $"What will {_nome} train?\n<size=80%>Costs {CustoBits(_d)} BIT  ·  You have {PerfilJogador.Atual.bits} BIT</size>", 42f, FigmaUI.Peso.Normal);
        _texto.textWrappingMode = TextWrappingModes.Normal;

        _escolhas = new GameObject("Escolhas", typeof(RectTransform));
        _escolhas.transform.SetParent(_raiz, false);
        FigmaUI.Esticar((RectTransform)_escolhas.transform);
        // Um treino para cada status, na ordem da tela de status: Physical (HP), Wisdom (SP), Offense (ATK),
        // Defense (DEF), Mental (INT), Resolve (SPI) e Agility (SPD, no meio da última fileira).
        Escolha(StatusTreino.Physical, 107f, 780f);
        Escolha(StatusTreino.Wisdom, 527f, 780f);
        Escolha(StatusTreino.Offense, 107f, 940f);
        Escolha(StatusTreino.Defense, 527f, 940f);
        Escolha(StatusTreino.Brains, 107f, 1100f);
        Escolha(StatusTreino.Spirit, 527f, 1100f);
        Escolha(StatusTreino.Speed, (FigmaUI.Largura - 395f) / 2f, 1260f);
        FigmaUI.BotaoBack(_escolhas.transform, (FigmaUI.Largura - 300f) / 2f, 1440f, Fechar, "Cancel", 300f / 395f);
    }

    /// <summary>
    /// Botão de um treino: o botão normal do jogo (o mesmo do Back; cinza no tema Windows 95) com o texto na cor do
    /// status. Um contorno escuro fino nas letras deixa as cores claras (Defense) legíveis.
    /// </summary>
    private void Escolha(StatusTreino s, float x, float y)
    {
        var valor = CrescimentoDigimon.NaLuta(_d, CrescimentoDigimon.DoTreino(s));
        var rotulo = CuidadoDigimon.NoTeto(_d, s) ? $"{CuidadoDigimon.Nome(s)} (MAX)" : $"{CuidadoDigimon.Nome(s)} ({valor})";
        var botao = FigmaUI.BotaoBack(_escolhas.transform, x, y, () => Pagar(s), rotulo);
        botao.name = "Treino_" + s;
        var t = botao.GetComponentInChildren<TMP_Text>();
        if (t == null) return;
        t.fontSize = 40f;
        t.fontStyle |= FontStyles.Bold;
        t.color = CuidadoDigimon.Cor(s);
        t.fontMaterial.EnableKeyword("OUTLINE_ON");
        t.outlineWidth = 0.15f;
        t.outlineColor = new Color32(30, 30, 40, 255);
        t.gameObject.AddComponent<SemContraste>(); // cor escolhida de propósito
    }

    /// <summary>Cobra o treino e começa (sem Bits suficientes, só avisa).</summary>
    private void Pagar(StatusTreino s)
    {
        var p = PerfilJogador.Atual;
        var custo = CustoBits(_d);
        if (p.bits < custo) { AvisoNaTela.Mostrar($"Training costs {custo} BIT. You have {p.bits} BIT."); return; }
        p.bits -= custo;
        p.Salvar();
        StartCoroutine(Treinar(s));
    }

    private IEnumerator Treinar(StatusTreino s)
    {
        _status = s;
        Destroy(_escolhas);
        _titulo.text = $"{CuidadoDigimon.Nome(s)} Training";
        _texto.text = "Tap when the ring touches the circle!";

        // Zona "Good" (dois anéis fracos), o alvo ("Perfect") e o anel que se mexe.
        var zonaFora = Circulo("ZonaFora", new Color(1f, 1f, 1f, 0.18f));
        var zonaDentro = Circulo("ZonaDentro", new Color(1f, 1f, 1f, 0.18f));
        Tamanho(zonaFora, TamanhoAlvo + JanelaBom);
        Tamanho(zonaDentro, TamanhoAlvo - JanelaBom);
        _alvo = Circulo("Alvo", new Color(1f, 1f, 1f, 0.9f));
        _anel = Circulo("Anel", CorAnel);
        Tamanho(_alvo, TamanhoAlvo);
        _retorno = FigmaUI.TextoEm(_raiz, 87f, 1345f, 855f, 90f, "", 62f, FigmaUI.Peso.Negrito);
        var combo = FigmaUI.TextoEm(_raiz, 87f, 1275f, 855f, 65f, "", 44f, FigmaUI.Peso.Negrito);
        var bolinhas = Bolinhas();

        // A tela inteira vira o botão de "agora!".
        var botao = gameObject.AddComponent<Button>();
        botao.targetGraphic = GetComponent<Image>();
        botao.transition = Selectable.Transition.None;
        botao.onClick.AddListener(() => _tocou = true);

        // Preparar...
        Tamanho(_anel, 0f);
        foreach (var aviso in new[] { "Ready...", "Go!" })
        {
            Retorno(aviso, Color.white);
            yield return new WaitForSeconds(0.6f);
        }
        Retorno("", Color.white);

        var pontos = 0;
        var perfeitos = 0;
        var acertos = 0;
        var seguidos = 0;
        for (var r = 0; r < Rodadas; r++)
        {
            // Da 3ª rodada em diante o anel às vezes nasce no centro e cresce (pega quem só decorou o ritmo).
            var crescendo = r >= 2 && UnityEngine.Random.value < 0.45f;
            var duracao = (1.7f - r * 0.1f) * UnityEngine.Random.Range(0.88f, 1.12f); // ~25% mais lento que antes (era 1,35)
            _texto.text = $"Round {r + 1} of {Rodadas}  ·  " + (crescendo ? "the ring GROWS this time!" : "tap when the ring touches the circle!");
            Tamanho(_anel, crescendo ? 0f : TamanhoInicial);
            yield return new WaitForSeconds(0.5f);
            _tocou = false;
            var tam = crescendo ? 0f : TamanhoInicial;
            var nota = 0;
            for (float t = 0; t < duracao * 1.25f; t += Time.deltaTime)
            {
                tam = crescendo ? Mathf.Lerp(0f, TamanhoInicial, t / duracao) : Mathf.Lerp(TamanhoInicial, 0f, t / duracao);
                Tamanho(_anel, tam);
                // O anel avisa a hora: verde dentro da zona Good, dourado no Perfect.
                var dist = Mathf.Abs(tam - TamanhoAlvo);
                _anel.GetComponent<Image>().color = dist < JanelaPerfeito ? CorPerfeito : dist < JanelaBom ? CorBom : CorAnel;
                if (_tocou) break;
                yield return null;
            }
            var erro = tam - TamanhoAlvo;
            var cedo = crescendo ? erro < 0f : erro > 0f; // ainda não tinha chegado no círculo
            Color cor;
            if (_tocou && Mathf.Abs(erro) < JanelaPerfeito) { nota = 2; perfeitos++; Retorno("Perfect!", cor = CorPerfeito); }
            else if (_tocou && Mathf.Abs(erro) < JanelaBom) { nota = 1; Retorno("Good!", cor = CorBom); }
            else { Retorno(!_tocou ? "Too slow!" : cedo ? "Too early!" : "Too late!", cor = CorErro); }
            bolinhas[r].color = cor;
            if (nota > 0)
            {
                acertos++;
                seguidos++;
                StartCoroutine(Pulsar(_alvo, cor));
            }
            else seguidos = 0;
            combo.text = seguidos >= 2 ? $"Combo x{seguidos}!" : "";
            combo.color = CorPerfeito;
            pontos += nota;
            _pet.AnimarTreino(_status, nota > 0);
            yield return new WaitForSeconds(0.9f);
        }

        // Acertou todas as rodadas: bônus.
        var semErro = acertos == Rodadas;
        if (semErro) pontos += BonusSemErro;

        Destroy(botao);
        Destroy(_anel.gameObject);
        Destroy(_alvo.gameObject);
        Destroy(zonaFora.gameObject);
        Destroy(zonaDentro.gameObject);
        combo.text = semErro ? $"Flawless! +{BonusSemErro} bonus" : "";
        var antes = CuidadoDigimon.Treinar(_d, _status, pontos);
        var ganhos = CrescimentoDigimon.TextoGanhos(_d, antes, "   ");
        var nivel = perfeitos == Rodadas ? "Perfect training!" : pontos >= 6 ? "Great training!" : pontos >= 3 ? "Good training." : "Weak training...";
        _titulo.text = nivel;
        _retorno.text = "";
        var estagio = _d.Ficha != null ? CrescimentoDigimon.NomeEstagio(_d.Ficha.Stage) : "this stage";
        _texto.text = ganhos.Length > 0
            ? ganhos + (CuidadoDigimon.NoTeto(_d, _status) ? $"\n{CuidadoDigimon.Sigla(_status)} reached the {estagio} limit!" : "")
            : pontos > 0
                ? $"{CuidadoDigimon.Sigla(_status)} is at the {estagio} limit.\nDigivolve to grow more."
                : "No points this time. Try again!";
        _texto.rectTransform.sizeDelta = new Vector2(_texto.rectTransform.sizeDelta.x, 300f);
        if (pontos >= 6) _pet.Comemorar();
        FigmaUI.BotaoBack(_raiz, (FigmaUI.Largura - 395f) / 2f, 1440f, Fechar, "OK");
    }

    /// <summary>Uma bolinha por rodada embaixo do texto (cinza = falta; dourado/verde/vermelho = resultado).</summary>
    private Image[] Bolinhas()
    {
        const float lado = 30f, espaco = 22f;
        var x0 = CentroX - (Rodadas * lado + (Rodadas - 1) * espaco) / 2f;
        var lista = new Image[Rodadas];
        for (var i = 0; i < Rodadas; i++)
        {
            var img = FigmaUI.Imagem(FigmaUI.Ret(_raiz, "Rodada" + i, x0 + i * (lado + espaco), 790f, lado, lado), FigmaUI.Arredondado(),
                new Color(1f, 1f, 1f, 0.3f));
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.25f; // cantos maiores que a bolinha: fica redonda
            lista[i] = img;
        }
        return lista;
    }

    /// <summary>Acertou: o alvo brilha na cor do acerto e dá um "pulo".</summary>
    private IEnumerator Pulsar(RectTransform alvo, Color cor)
    {
        var img = alvo.GetComponent<Image>();
        var corBase = img.color;
        for (float t = 0; t < 0.25f && alvo != null; t += Time.deltaTime)
        {
            var k = Mathf.Sin(t / 0.25f * Mathf.PI);
            alvo.localScale = Vector3.one * (1f + 0.2f * k);
            img.color = Color.Lerp(corBase, cor, k);
            yield return null;
        }
        if (alvo == null) yield break;
        alvo.localScale = Vector3.one;
        img.color = corBase;
    }

    private RectTransform Circulo(string nome, Color cor)
    {
        var rt = FigmaUI.Ret(_raiz, nome, 0, 0, 10, 10);
        rt.pivot = new Vector2(0.5f, 0.5f);
        FigmaUI.Imagem(rt, Formas.Anel(), cor);
        return rt;
    }

    private static void Tamanho(RectTransform rt, float t)
    {
        rt.anchoredPosition = new Vector2(CentroX - FigmaUI.Largura / 2f, -CentroY);
        rt.sizeDelta = new Vector2(t, t);
    }

    private void Retorno(string texto, Color cor)
    {
        _retorno.text = texto;
        _retorno.color = cor;
    }

    private void Fechar()
    {
        if (_pet != null) _pet.FimDoTreino();
        _aoFechar?.Invoke();
        Destroy(gameObject);
    }
}
