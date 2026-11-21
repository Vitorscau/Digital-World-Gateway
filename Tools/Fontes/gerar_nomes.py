import io
import sys
sys.path.insert(0, r'pylibs')  # pasta com fonttools e brotli (pip install --target pylibs fonttools brotli)
from fontTools.ttLib import TTFont
from fontTools import subset

PROJ = r'D:\Projetos\Unity_Projects\Digimon_Nexus'
V = 'aiueo'

# Linhas: consoante romaji -> 5 kana (a i u e o) e 5 hangul.
def L(k, h):
    if isinstance(k, str): k = list(k)
    if isinstance(h, str): h = list(h)
    return k, h

ROWS = {
    '': L('アイウエオ', '아이우에오'),
    'k': L('カキクケコ', '카키쿠케코'),
    'g': L('ガギグゲゴ', '가기구게고'),
    's': L('サシスセソ', '사시스세소'),
    'z': L('ザジズゼゾ', '자지즈제조'),
    't': L(['タ', 'ティ', 'トゥ', 'テ', 'ト'], '타티투테토'),
    'd': L(['ダ', 'ディ', 'ドゥ', 'デ', 'ド'], '다디두데도'),
    'n': L('ナニヌネノ', '나니누네노'),
    'h': L('ハヒフヘホ', '하히후헤호'),
    'b': L('バビブベボ', '바비부베보'),
    'p': L('パピプペポ', '파피푸페포'),
    'm': L('マミムメモ', '마미무메모'),
    'y': L(['ヤ', 'イ', 'ユ', 'イェ', 'ヨ'], '야이유예요'),
    'r': L('ラリルレロ', '라리루레로'),
    'l': L('ラリルレロ', '라리루레로'),
    'w': L(['ワ', 'ウィ', 'ウ', 'ウェ', 'ウォ'], '와위우웨워'),
    'v': L(['ヴァ', 'ヴィ', 'ヴ', 'ヴェ', 'ヴォ'], '바비부베보'),
    'f': L(['ファ', 'フィ', 'フ', 'フェ', 'フォ'], '파피후페포'),
    'ph': L(['ファ', 'フィ', 'フ', 'フェ', 'フォ'], '파피후페포'),
    'j': L(['ジャ', 'ジ', 'ジュ', 'ジェ', 'ジョ'], '자지주제조'),
    'ch': L(['チャ', 'チ', 'チュ', 'チェ', 'チョ'], '차치추체초'),
    'sh': L(['シャ', 'シ', 'シュ', 'シェ', 'ショ'], '샤시슈셰쇼'),
    'ts': L(['ツァ', 'ツィ', 'ツ', 'ツェ', 'ツォ'], '차치츠체초'),
    'th': L('サシスセソ', '사시스세소'),
    'gh': L('ガギグゲゴ', '가기구게고'),
    'c': L(['カ', 'シ', 'ク', 'セ', 'コ'], '카시쿠세코'),
    'q': L(['クア', 'クイ', 'ク', 'クエ', 'クオ'], '콰퀴쿠퀘쿼'),
    'x': L(['クサ', 'クシ', 'クス', 'クセ', 'クソ'], ['크사', '크시', '크스', '크세', '크소']),
}
for c, (kana_i, han) in {'ky': ('キ', '캬큐쿄'), 'gy': ('ギ', '갸규교'), 'ny': ('ニ', '냐뉴뇨'), 'hy': ('ヒ', '햐휴효'),
                         'by': ('ビ', '뱌뷰뵤'), 'py': ('ピ', '퍄퓨표'), 'my': ('ミ', '먀뮤묘'), 'ry': ('リ', '랴류료')}.items():
    ROWS[c] = ([kana_i + 'ャ', kana_i, kana_i + 'ュ', kana_i + 'ェ', kana_i + 'ョ'],
               [han[0], ROWS[c[0]][1][1], han[1], ROWS[c[0]][1][3], han[2]])

# Consoante sozinha (sem vogal depois).
SOZINHA = {
    'k': ('ク', '크'), 'g': ('グ', '그'), 's': ('ス', '스'), 'z': ('ズ', '즈'), 't': ('ト', '트'), 'd': ('ド', '드'),
    'h': ('フ', '흐'), 'b': ('ブ', '브'), 'p': ('プ', '프'), 'm': ('ム', '무'), 'r': ('ル', '르'), 'l': ('ル', '르'),
    'f': ('フ', '프'), 'v': ('ヴ', '브'), 'j': ('ジ', '지'), 'w': ('ウ', '우'), 'y': ('イ', '이'), 'c': ('ク', '크'),
    'q': ('ク', '크'), 'x': ('クス', '크스'), 'ch': ('チ', '치'), 'sh': ('シュ', '시'), 'ts': ('ツ', '츠'),
    'th': ('ス', '스'), 'ph': ('フ', '프'), 'gh': ('グ', '그'), 'n': ('ン', '은'),
}

# Tabela final: chave romaji -> (kana, hangul)
TAB = {}
for c, (ks, hs) in ROWS.items():
    for i, v in enumerate(V):
        TAB[c + v] = (ks[i], hs[i])
for c, (k, h) in SOZINHA.items():
    TAB.setdefault(c, (k, h))


def batchim(s, t):
    """Põe a consoante final t (4 = ㄴ, 19 = ㅅ) na última sílaba hangul de s, se ela não tiver."""
    if not s: return s
    o = ord(s[-1])
    if 0xAC00 <= o <= 0xD7A3 and (o - 0xAC00) % 28 == 0:
        return s[:-1] + chr(o + t)
    return s


# ---------------------------------------------------------------- glifos
glifos = set()
for c in range(0x30A0, 0x3100): glifos.add(c)          # katakana
glifos.add(0x30FC); glifos.add(0x30FB)                  # ー ・
for k, h in TAB.values():
    for s in (h, batchim(h, 4), batchim(h, 19)):
        for ch in s: glifos.add(ord(ch))
for ch in '은': glifos.add(ord(ch))
for c in range(0x0410, 0x0430): glifos.add(c)           # cirílico maiúsculo
glifos.add(0x0401)
for c in range(0x0391, 0x03AA): glifos.add(c)           # grego maiúsculo
for c in range(0x20, 0x7F): glifos.add(c)               # latim básico
print('glifos', len(glifos))

f = TTFont(r'C:\Program Files\Blender Foundation\Blender 5.0\5.0\datafiles\fonts\Noto Sans CJK Regular.woff2')
f.flavor = None
opt = subset.Options()
opt.layout_features = []
opt.name_IDs = ['*']
opt.notdef_outline = True
opt.desubroutinize = True
s = subset.Subsetter(opt)
s.populate(unicodes=sorted(glifos))
s.subset(f)
saida = PROJ + r'\Assets\Resources\Fontes\noto_cjk_nomes.otf'
f.save(saida)
import os
print('fonte', os.path.getsize(saida), 'bytes')


# ---------------------------------------------------------------- C#
def cs(s):
    return '"' + s.replace('\\', '\\\\').replace('"', '\\"') + '"'

linhas = ',\n'.join(f'        {{ {cs(k)}, ({cs(v[0])}, {cs(v[1])}) }}' for k, v in sorted(TAB.items(), key=lambda x: (-len(x[0]), x[0])))
codigo = '''using System.Collections.Generic;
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
''' + linhas + '''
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
        char ultimaVogal = '\\0';
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (c == ' ')
            {
                kana.Append('・');
                hangul += " ";
                ultimaVogal = '\\0';
                i++;
                continue;
            }
            // Vogal repetida: alonga (ー).
            if (Vogal(c) && c == ultimaVogal)
            {
                kana.Append('ー');
                ultimaVogal = '\\0';
                i++;
                continue;
            }
            // n antes de consoante (ou no fim): ン (ㄴ no fim da sílaba coreana).
            if (c == 'n' && (i + 1 >= s.Length || (!Vogal(s[i + 1]) && s[i + 1] != 'y')))
            {
                kana.Append('ン');
                var h = Batchim(hangul, 4);
                hangul = h == hangul ? hangul + "은" : h;
                ultimaVogal = '\\0';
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
                ultimaVogal = Vogal(chave[chave.Length - 1]) ? chave[chave.Length - 1] : '\\0';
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
'''
io.open(PROJ + r'\Assets\Scripts\UI\NomesEmLinguas.cs', 'w', encoding='utf-8', newline='\n').write(codigo)
print('cs ok', len(TAB))
