using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Primeira página do "Scan Digimon Data": grade como a do Storage com as espécies que já têm dados escaneados,
/// mostrando a porcentagem de cada uma. Tocar numa abre a tela de Scan (QR) dela.
/// </summary>
public class TelaScanLista : TelaFigma
{
    private RectTransform _grade;
    private TMP_InputField _busca;
    private TMP_Text _vazio;

    private ExplorerWin95 _explorer;

    protected override void Construir()
    {
        if (TemaUI.Win95)
        {
            Titulo = "Scan Data";
            _explorer = ExplorerWin95.Montar(Raiz, Atualizar, ("All", ""), ("Complete", "Completo"), ("Partial", "Parcial"));
            _busca = _explorer.Busca;
            _grade = _explorer.Grade(214f);
            _vazio = FigmaUI.TextoEm(Raiz, 80f, 900f, FigmaUI.Largura - 160f, 200f, "Battle Digimon on the map to collect their data.", 40f, FigmaUI.Peso.Normal);
            _vazio.textWrappingMode = TextWrappingModes.Normal;
            Atualizar();
            return;
        }
        MontarMolduraComTitulo("Scan Digimon Data");
        _busca = TelaStorage.CampoBusca(Raiz, 219f, _ => Atualizar());
        FigmaUI.Divisor(Raiz, 429f);

        var area = FigmaUI.Ret(Raiz, "Lista", 71f, 465f, 884f, 1500f);
        _grade = TelaStorage.Rolagem(area);
        var g = _grade.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(215f, 214f);
        g.spacing = new Vector2(8f, 6f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 4;

        _vazio = FigmaUI.TextoEm(Raiz, 80f, 900f, FigmaUI.Largura - 160f, 200f, "Battle Digimon on the map to collect their data.", 40f, FigmaUI.Peso.Normal);
        _vazio.textWrappingMode = TextWrappingModes.Normal;

        FigmaUI.BotaoBack(Raiz, (FigmaUI.Largura - 395f) / 2f, 2061.5f, Fechar);
        Atualizar();
    }

    protected override void AoMudarPerfil() => Atualizar();

    private void Atualizar()
    {
        foreach (Transform c in _grade) Destroy(c.gameObject);
        var filtro = (_busca != null ? _busca.text : "").Trim().ToLowerInvariant();
        var lista = PerfilJogador.Atual.scans
            .Where(s => s.porcentagem > 0)
            .Select(s => (s, ficha: CatalogoDigimon.Buscar(s.especie)))
            .Where(x => string.IsNullOrEmpty(filtro) || (x.ficha != null ? x.ficha.Name : x.s.especie).ToLowerInvariant().Contains(filtro))
            .Where(x => _explorer == null || _explorer.Filtro == "" || (_explorer.Filtro == "Completo") == (x.s.porcentagem >= 100))
            .OrderByDescending(x => x.s.porcentagem).ToList();
        if (_explorer != null) _explorer.Status.text = $"{lista.Count} object(s)";
        foreach (var (s, ficha) in lista)
        {
            var especie = s.especie;
            var p = Mathf.Clamp01(s.porcentagem / 100f);
            // A foto vai aparecendo conforme os dados (como o Digimon atrás do QR na tela de Scan).
            TelaStorage.Celula(_grade, ficha, especie, $"{s.porcentagem}%", s.porcentagem >= 100,
                () => TelaScan.Abrir(especie), Mathf.Lerp(0.25f, 1f, p));
        }
        _vazio.gameObject.SetActive(lista.Count == 0 && string.IsNullOrEmpty(filtro));
    }
}
