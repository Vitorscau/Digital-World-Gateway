using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ovos: as incubadoras (a infinita e as de 3 usos) e até 9 ovos guardados. Tocar num ovo guardado põe ele numa
/// incubadora livre; os que estão incubando mostram quanto falta andar. Ovo pronto choca na hora (tela de nascimento).
/// </summary>
public class TelaOvos : TelaFigma
{
    private const float CelW = 270f, CelH = 360f, Vao = 22f;
    private RectTransform _grade;
    private TMP_Text _info;

    protected override void Construir()
    {
        MontarMolduraComTitulo("Eggs");
        _info = FigmaUI.TextoEm(Raiz, 87f, 215f, 855f, 110f, "", 34f, FigmaUI.Peso.Normal);
        _info.textWrappingMode = TextWrappingModes.Normal;
        FigmaUI.Divisor(Raiz, 340f);
        var area = FigmaUI.Ret(Raiz, "Ovos", 71f, 365f, 884f, 1640f);
        _grade = TelaStorage.Rolagem(area);
        var g = _grade.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(CelW, CelH);
        g.spacing = new Vector2(Vao, Vao);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 3;
        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);
        Atualizar();
    }

    protected override void AoMudarPerfil() => Atualizar();

    private void Atualizar()
    {
        if (_grade == null) return;
        foreach (Transform c in _grade) Destroy(c.gameObject);
        var p = PerfilJogador.Atual;
        Ovos.Garantir(p);
        var livres = p.incubadoras.FindAll(i => Ovos.Livre(p, i)).Count;
        var extras = p.Quantidade(Ovos.ItemIncubadora);
        _info.text = $"Eggs: {p.ovos.Count}/{Ovos.Maximo}   ·   Free incubators: {livres}" + (extras > 0 ? $" (+{extras} in Bag)" : "") +
                     "\nFind eggs in Encrypted Data and raids. Walk to hatch them!";

        // Incubando primeiro, depois os guardados (mais longos primeiro).
        var lista = new System.Collections.Generic.List<OvoSalvo>(p.ovos);
        lista.Sort((a, b) =>
        {
            var ia = string.IsNullOrEmpty(a.incubadora) ? 1 : 0;
            var ib = string.IsNullOrEmpty(b.incubadora) ? 1 : 0;
            return ia != ib ? ia.CompareTo(ib) : b.km.CompareTo(a.km);
        });
        foreach (var o in lista) Celula(o);
        for (var i = lista.Count; i < Ovos.Maximo; i++) Vazia();
    }

    private void Celula(OvoSalvo o)
    {
        var p = PerfilJogador.Atual;
        var rt = (RectTransform)new GameObject("Ovo_" + o.id, typeof(RectTransform)).transform;
        rt.SetParent(_grade, false);
        FigmaUI.PainelAzul(rt, !string.IsNullOrEmpty(o.incubadora));
        var cor = Ovos.CorDaDistancia(o.km);

        // Selo da distância.
        var selo = FigmaUI.Local(rt, "Km", 14f, 14f, 110f, 52f);
        FigmaUI.Imagem(selo, FigmaUI.Arredondado(), cor).type = Image.Type.Sliced;
        FigmaUI.TextoLocal(selo, 0f, 0f, 110f, 52f, $"{o.km} km", 32f, FigmaUI.Peso.Negrito);

        var foto = FigmaUI.Local(rt, "Foto", 35f, 60f, 200f, 200f).gameObject.AddComponent<RawImage>();
        foto.texture = Ovos.Foto(o.tipo);
        foto.raycastTarget = false;

        if (string.IsNullOrEmpty(o.incubadora))
        {
            FigmaUI.TextoLocal(rt, 0f, 285f, CelW, 50f, "Tap to incubate", 28f, FigmaUI.Peso.Normal).color = new Color(1, 1, 1, 0.85f);
            FigmaUI.BotaoEm(rt, () => AvisoNaTela.Mostrar(Ovos.Incubar(p, o)));
        }
        else
        {
            var prog = Mathf.Clamp01(o.metros / (o.km * 1000f));
            FigmaUI.Imagem(FigmaUI.Local(rt, "BarraFundo", 25f, 272f, CelW - 50f, 22f), FigmaUI.Arredondado(), new Color(0f, 0.25f, 0.4f)).type = Image.Type.Sliced;
            if (prog > 0.01f)
                FigmaUI.Imagem(FigmaUI.Local(rt, "Barra", 25f, 272f, (CelW - 50f) * prog, 22f), FigmaUI.Arredondado(), cor).type = Image.Type.Sliced;
            var inc = p.incubadoras.Find(i => i.id == o.incubadora);
            var usos = inc == null || inc.usos < 0 ? "" : $"  ({inc.usos})";
            FigmaUI.TextoLocal(rt, 0f, 300f, CelW, 50f, Ovos.Pronto(o) ? "Ready!" : $"{o.metros / 1000f:0.0}/{o.km} km{usos}", 30f, FigmaUI.Peso.Negrito);
            FigmaUI.BotaoEm(rt, () =>
            {
                if (Ovos.Pronto(o)) TelaChocarOvo.Mostrar(o);
                else AvisoNaTela.Mostrar($"Walk {(o.km * 1000f - o.metros) / 1000f:0.0} km more to hatch this egg.");
            });
        }
    }

    private void Vazia()
    {
        var rt = (RectTransform)new GameObject("Vazio", typeof(RectTransform)).transform;
        rt.SetParent(_grade, false);
        FigmaUI.Imagem(FigmaUI.Local(rt, "Fundo", 0f, 0f, CelW, CelH), FigmaUI.Vidro()).type = Image.Type.Sliced;
        FigmaUI.TextoLocal(rt, 0f, 0f, CelW, CelH, "Empty", 30f, FigmaUI.Peso.Normal).color = new Color(1, 1, 1, 0.4f);
    }
}

/// <summary>Nascimento: o ovo treme, brilha e racha; aparece o bebê (foto 3D) que foi para o Storage.</summary>
public class TelaChocarOvo : TelaFigma
{
    private OvoSalvo _ovo;
    private RawImage _foto;
    private RetratoVivo _retrato;

    public static void Mostrar(OvoSalvo ovo)
    {
        var p = PerfilJogador.Atual;
        if (p.StorageCheio)
        {
            // O ovo espera pronto; choca quando abrir espaço.
            AvisoNaTela.Mostrar($"An egg is ready to hatch, but your Storage is full ({p.colecao.Count}/{p.LimiteStorage}). Release a Digimon or buy more space in the Shop.");
            return;
        }
        var t = Abrir<TelaChocarOvo>();
        t._ovo = ovo;
        t.StartCoroutine(t.Animar());
    }

    protected override void Construir()
    {
        var veu = FigmaUI.Ret(Raiz, "Veu", 0, 0, 1, 1);
        FigmaUI.TelaCheia(veu);
        FigmaUI.Imagem(veu, null, new Color(0.02f, 0.06f, 0.14f, 0.92f)).raycastTarget = true;
    }

    private System.Collections.IEnumerator Animar()
    {
        var titulo = FigmaUI.TextoEm(Raiz, 0f, 380f, FigmaUI.Largura, 80f, "Oh?", 64f, FigmaUI.Peso.Negrito);
        const float lado = 640f;
        var rt = FigmaUI.Ret(Raiz, "Ovo", (FigmaUI.Largura - lado) / 2f, 650f, lado, lado);
        _foto = rt.gameObject.AddComponent<RawImage>();
        _foto.texture = Ovos.Foto(_ovo.tipo);
        _foto.raycastTarget = false;
        rt.pivot = new Vector2(0.5f, 0.1f);
        rt.anchoredPosition += new Vector2(lado / 2f, -lado * 0.9f);

        // Treme cada vez mais forte.
        for (var t = 0f; t < 2.4f; t += Time.unscaledDeltaTime)
        {
            var forca = Mathf.Lerp(3f, 16f, t / 2.4f);
            rt.localEulerAngles = new Vector3(0, 0, Mathf.Sin(t * 28f) * forca * (Mathf.Repeat(t, 0.8f) < 0.45f ? 1f : 0.15f));
            yield return null;
        }
        rt.localEulerAngles = Vector3.zero;

        // Clarão branco e o bebê aparece.
        var clarao = FigmaUI.Ret(Raiz, "Clarao", 0, 0, 1, 1);
        FigmaUI.TelaCheia(clarao);
        var img = FigmaUI.Imagem(clarao, null, Color.white);
        var d = Ovos.Chocar(PerfilJogador.Atual, _ovo);
        var ficha = d?.Ficha;
        for (var t = 0f; t < 0.25f; t += Time.unscaledDeltaTime) { img.color = new Color(1, 1, 1, t / 0.25f); yield return null; }
        if (ficha != null)
        {
            _retrato = RetratoVivo.Criar(ficha, 512, true);
            _foto.texture = _retrato.Textura;
        }
        titulo.text = ficha != null ? $"{ficha.Name.Trim()} hatched!" : "It hatched!";
        FigmaUI.TextoEm(Raiz, 87f, 1330f, 855f, 120f, $"From a {_ovo.km} km egg. It's waiting for you in the Storage!", 36f, FigmaUI.Peso.Normal)
            .textWrappingMode = TextWrappingModes.Normal;
        for (var t = 0f; t < 0.6f; t += Time.unscaledDeltaTime) { img.color = new Color(1, 1, 1, 1f - t / 0.6f); yield return null; }
        Destroy(clarao.gameObject);
        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 1520f, Fechar, "OK");
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        if (_retrato != null) Destroy(_retrato.gameObject);
    }
}
