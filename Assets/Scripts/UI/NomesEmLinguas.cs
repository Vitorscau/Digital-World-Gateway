using System.Collections.Generic;
using System.Text;

/// <summary>
/// Nome de um Digimon "em várias línguas", para a janela de nova descoberta: katakana e hangul (lendo o nome como
/// romaji: Agumon → アグモン / 아구몬), cirílico e grego (letra a letra). As letras estão na fonte
/// Resources/Fontes/noto_cjk_nomes.otf (Noto Sans CJK, SIL OFL), recortada só com o que estas tabelas usam.
/// Arquivo gerado (tabelas): mude as tabelas pelo gerador gerar_nomes.py, não à mão.
/// </summary>
public static class NomesEmLinguas
{
    private static readonly Dictionary<string, (string kana, string hangul)> Tabela = new Dictionary<string, (string, string)>
    {
        { "bya", ("ビャ", "뱌") },
        { "bye", ("ビェ", "베") },
        { "byi", ("ビ", "비") },
        { "byo", ("ビョ", "뵤") },
        { "byu", ("ビュ", "뷰") },
        { "cha", ("チャ", "차") },
        { "che", ("チェ", "체") },
        { "chi", ("チ", "치") },
        { "cho", ("チョ", "초") },
        { "chu", ("チュ", "추") },
        { "gha", ("ガ", "가") },
        { "ghe", ("ゲ", "게") },
        { "ghi", ("ギ", "기") },
        { "gho", ("ゴ", "고") },
        { "ghu", ("グ", "구") },
        { "gya", ("ギャ", "갸") },
        { "gye", ("ギェ", "게") },
        { "gyi", ("ギ", "기") },
        { "gyo", ("ギョ", "교") },
        { "gyu", ("ギュ", "규") },
        { "hya", ("ヒャ", "햐") },
        { "hye", ("ヒェ", "헤") },
        { "hyi", ("ヒ", "히") },
        { "hyo", ("ヒョ", "효") },
        { "hyu", ("ヒュ", "휴") },
        { "kya", ("キャ", "캬") },
        { "kye", ("キェ", "케") },
        { "kyi", ("キ", "키") },
        { "kyo", ("キョ", "쿄") },
        { "kyu", ("キュ", "큐") },
        { "mya", ("ミャ", "먀") },
        { "mye", ("ミェ", "메") },
        { "myi", ("ミ", "미") },
        { "myo", ("ミョ", "묘") },
        { "myu", ("ミュ", "뮤") },
        { "nya", ("ニャ", "냐") },
        { "nye", ("ニェ", "네") },
        { "nyi", ("ニ", "니") },
        { "nyo", ("ニョ", "뇨") },
        { "nyu", ("ニュ", "뉴") },
        { "pha", ("ファ", "파") },
        { "phe", ("フェ", "페") },
        { "phi", ("フィ", "피") },
        { "pho", ("フォ", "포") },
        { "phu", ("フ", "후") },
        { "pya", ("ピャ", "퍄") },
        { "pye", ("ピェ", "페") },
        { "pyi", ("ピ", "피") },
        { "pyo", ("ピョ", "표") },
        { "pyu", ("ピュ", "퓨") },
        { "rya", ("リャ", "랴") },
        { "rye", ("リェ", "레") },
        { "ryi", ("リ", "리") },
        { "ryo", ("リョ", "료") },
        { "ryu", ("リュ", "류") },
        { "sha", ("シャ", "샤") },
        { "she", ("シェ", "셰") },
        { "shi", ("シ", "시") },
        { "sho", ("ショ", "쇼") },
        { "shu", ("シュ", "슈") },
        { "tha", ("サ", "사") },
        { "the", ("セ", "세") },
        { "thi", ("シ", "시") },
        { "tho", ("ソ", "소") },
        { "thu", ("ス", "스") },
        { "tsa", ("ツァ", "차") },
        { "tse", ("ツェ", "체") },
        { "tsi", ("ツィ", "치") },
        { "tso", ("ツォ", "초") },
        { "tsu", ("ツ", "츠") },
        { "ba", ("バ", "바") },
        { "be", ("ベ", "베") },
        { "bi", ("ビ", "비") },
        { "bo", ("ボ", "보") },
        { "bu", ("ブ", "부") },
        { "ca", ("カ", "카") },
        { "ce", ("セ", "세") },
        { "ch", ("チ", "치") },
        { "ci", ("シ", "시") },
        { "co", ("コ", "코") },
        { "cu", ("ク", "쿠") },
        { "da", ("ダ", "다") },
        { "de", ("デ", "데") },
        { "di", ("ディ", "디") },
        { "do", ("ド", "도") },
        { "du", ("ドゥ", "두") },
        { "fa", ("ファ", "파") },
        { "fe", ("フェ", "페") },
        { "fi", ("フィ", "피") },
        { "fo", ("フォ", "포") },
        { "fu", ("フ", "후") },
        { "ga", ("ガ", "가") },
        { "ge", ("ゲ", "게") },
        { "gh", ("グ", "그") },
        { "gi", ("ギ", "기") },
        { "go", ("ゴ", "고") },
        { "gu", ("グ", "구") },
        { "ha", ("ハ", "하") },
        { "he", ("ヘ", "헤") },
        { "hi", ("ヒ", "히") },
        { "ho", ("ホ", "호") },
        { "hu", ("フ", "후") },
        { "ja", ("ジャ", "자") },
        { "je", ("ジェ", "제") },
        { "ji", ("ジ", "지") },
        { "jo", ("ジョ", "조") },
        { "ju", ("ジュ", "주") },
        { "ka", ("カ", "카") },
        { "ke", ("ケ", "케") },
        { "ki", ("キ", "키") },
        { "ko", ("コ", "코") },
        { "ku", ("ク", "쿠") },
        { "la", ("ラ", "라") },
        { "le", ("レ", "레") },
        { "li", ("リ", "리") },
        { "lo", ("ロ", "로") },
        { "lu", ("ル", "루") },
        { "ma", ("マ", "마") },
        { "me", ("メ", "메") },
        { "mi", ("ミ", "미") },
        { "mo", ("モ", "모") },
        { "mu", ("ム", "무") },
        { "na", ("ナ", "나") },
        { "ne", ("ネ", "네") },
        { "ni", ("ニ", "니") },
        { "no", ("ノ", "노") },
        { "nu", ("ヌ", "누") },
        { "pa", ("パ", "파") },
        { "pe", ("ペ", "페") },
        { "ph", ("フ", "프") },
        { "pi", ("ピ", "피") },
        { "po", ("ポ", "포") },
        { "pu", ("プ", "푸") },
        { "qa", ("クア", "콰") },
        { "qe", ("クエ", "퀘") },
        { "qi", ("クイ", "퀴") },
        { "qo", ("クオ", "쿼") },
        { "qu", ("ク", "쿠") },
        { "ra", ("ラ", "라") },
        { "re", ("レ", "레") },
        { "ri", ("リ", "리") },
        { "ro", ("ロ", "로") },
        { "ru", ("ル", "루") },
        { "sa", ("サ", "사") },
        { "se", ("セ", "세") },
        { "sh", ("シュ", "시") },
        { "si", ("シ", "시") },
        { "so", ("ソ", "소") },
        { "su", ("ス", "스") },
        { "ta", ("タ", "타") },
        { "te", ("テ", "테") },
        { "th", ("ス", "스") },
        { "ti", ("ティ", "티") },
        { "to", ("ト", "토") },
        { "ts", ("ツ", "츠") },
        { "tu", ("トゥ", "투") },
        { "va", ("ヴァ", "바") },
        { "ve", ("ヴェ", "베") },
        { "vi", ("ヴィ", "비") },
        { "vo", ("ヴォ", "보") },
        { "vu", ("ヴ", "부") },
        { "wa", ("ワ", "와") },
        { "we", ("ウェ", "웨") },
        { "wi", ("ウィ", "위") },
        { "wo", ("ウォ", "워") },
        { "wu", ("ウ", "우") },
        { "xa", ("クサ", "크사") },
        { "xe", ("クセ", "크세") },
        { "xi", ("クシ", "크시") },
        { "xo", ("クソ", "크소") },
        { "xu", ("クス", "크스") },
        { "ya", ("ヤ", "야") },
        { "ye", ("イェ", "예") },
        { "yi", ("イ", "이") },
        { "yo", ("ヨ", "요") },
        { "yu", ("ユ", "유") },
        { "za", ("ザ", "자") },
        { "ze", ("ゼ", "제") },
        { "zi", ("ジ", "지") },
        { "zo", ("ゾ", "조") },
        { "zu", ("ズ", "즈") },
        { "a", ("ア", "아") },
        { "b", ("ブ", "브") },
        { "c", ("ク", "크") },
        { "d", ("ド", "드") },
        { "e", ("エ", "에") },
        { "f", ("フ", "프") },
        { "g", ("グ", "그") },
        { "h", ("フ", "흐") },
        { "i", ("イ", "이") },
        { "j", ("ジ", "지") },
        { "k", ("ク", "크") },
        { "l", ("ル", "르") },
        { "m", ("ム", "무") },
        { "n", ("ン", "은") },
        { "o", ("オ", "오") },
        { "p", ("プ", "프") },
        { "q", ("ク", "크") },
        { "r", ("ル", "르") },
        { "s", ("ス", "스") },
        { "t", ("ト", "트") },
        { "u", ("ウ", "우") },
        { "v", ("ヴ", "브") },
        { "w", ("ウ", "우") },
        { "x", ("クス", "크스") },
        { "y", ("イ", "이") },
        { "z", ("ズ", "즈") }
    };

    private static bool Vogal(char c) => c == 'a' || c == 'i' || c == 'u' || c == 'e' || c == 'o';

    private static string SoLetras(string nome)
    {
        var sb = new StringBuilder();
        foreach (var ch in nome.ToLowerInvariant())
        {
            if (ch >= 'a' && ch <= 'z') sb.Append(ch);
            else if (sb.Length > 0 && sb[sb.Length - 1] != ' ') sb.Append(' ');
        }
        return sb.ToString().Trim();
    }

    private static string Batchim(string s, int t)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var o = s[s.Length - 1];
        if (o >= 0xAC00 && o <= 0xD7A3 && (o - 0xAC00) % 28 == 0) return s.Substring(0, s.Length - 1) + (char)(o + t);
        return s;
    }

    /// <summary>Katakana e hangul do nome (lido como romaji).</summary>
    public static (string kana, string hangul) Japones(string nome)
    {
        var s = SoLetras(nome).Replace("ck", "kk");
        var kana = new StringBuilder();
        var hangul = "";
        char ultimaVogal = '\0';
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (c == ' ')
            {
                kana.Append('・');
                hangul += " ";
                ultimaVogal = '\0';
                i++;
                continue;
            }
            // Vogal repetida: alonga (ー).
            if (Vogal(c) && c == ultimaVogal)
            {
                kana.Append('ー');
                ultimaVogal = '\0';
                i++;
                continue;
            }
            // n antes de consoante (ou no fim): ン (ㄴ no fim da sílaba coreana).
            if (c == 'n' && (i + 1 >= s.Length || (!Vogal(s[i + 1]) && s[i + 1] != 'y')))
            {
                kana.Append('ン');
                var h = Batchim(hangul, 4);
                hangul = h == hangul ? hangul + "은" : h;
                ultimaVogal = '\0';
                i++;
                continue;
            }
            // Consoante dobrada: ッ (ㅅ no fim da sílaba coreana).
            if (!Vogal(c) && i + 1 < s.Length && s[i + 1] == c)
            {
                kana.Append('ッ');
                hangul = Batchim(hangul, 19);
                i++;
                continue;
            }
            var achou = false;
            for (var n = 3; n >= 1 && !achou; n--)
            {
                if (i + n > s.Length) continue;
                var chave = s.Substring(i, n);
                if (!Tabela.TryGetValue(chave, out var par)) continue;
                kana.Append(par.kana);
                hangul += par.hangul;
                ultimaVogal = Vogal(chave[chave.Length - 1]) ? chave[chave.Length - 1] : '\0';
                i += n;
                achou = true;
            }
            if (!achou) i++;
        }
        return (kana.ToString(), hangul);
    }

    private static readonly (string de, string para)[] Cirilico =
    {
        ("shch", "Щ"), ("sh", "Ш"), ("ch", "Ч"), ("ts", "Ц"), ("ya", "Я"), ("yu", "Ю"), ("yo", "Ё"), ("ye", "Е"), ("zh", "Ж"),
        ("kh", "Х"), ("th", "Т"), ("ph", "Ф"), ("ck", "К"), ("a", "А"), ("b", "Б"), ("c", "К"), ("d", "Д"), ("e", "Е"),
        ("f", "Ф"), ("g", "Г"), ("h", "Х"), ("i", "И"), ("j", "ДЖ"), ("k", "К"), ("l", "Л"), ("m", "М"), ("n", "Н"),
        ("o", "О"), ("p", "П"), ("q", "К"), ("r", "Р"), ("s", "С"), ("t", "Т"), ("u", "У"), ("v", "В"), ("w", "В"),
        ("x", "КС"), ("y", "Й"), ("z", "З"), (" ", " "),
    };

    private static readonly (string de, string para)[] Grego =
    {
        ("th", "Θ"), ("ph", "Φ"), ("ps", "Ψ"), ("ch", "ΤΣ"), ("sh", "Σ"), ("ck", "Κ"), ("ks", "Ξ"), ("ou", "ΟΥ"),
        ("a", "Α"), ("b", "Β"), ("c", "Κ"), ("d", "Δ"), ("e", "Ε"), ("f", "Φ"), ("g", "Γ"), ("h", "Χ"), ("i", "Ι"),
        ("j", "ΤΖ"), ("k", "Κ"), ("l", "Λ"), ("m", "Μ"), ("n", "Ν"), ("o", "Ο"), ("p", "Π"), ("q", "Κ"), ("r", "Ρ"),
        ("s", "Σ"), ("t", "Τ"), ("u", "ΟΥ"), ("v", "Β"), ("w", "ΟΥ"), ("x", "Ξ"), ("y", "Υ"), ("z", "Ζ"), (" ", " "),
    };

    private static string Trocar(string nome, (string de, string para)[] mapa)
    {
        var s = SoLetras(nome);
        var sb = new StringBuilder();
        var i = 0;
        while (i < s.Length)
        {
            var achou = false;
            foreach (var (de, para) in mapa)
            {
                if (string.CompareOrdinal(s, i, de, 0, de.Length) != 0) continue;
                sb.Append(para);
                i += de.Length;
                achou = true;
                break;
            }
            if (!achou) i++;
        }
        return sb.ToString();
    }

    public static string EmCirilico(string nome) => Trocar(nome, Cirilico);
    public static string EmGrego(string nome) => Trocar(nome, Grego);
}
