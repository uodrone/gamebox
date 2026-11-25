using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace GameBox.Server.Shared.Security;

/// <summary>
/// Ники: генерация и фильтр недопустимых слов (ТЗ 5, 12). Ники видны всем в таблице рекордов, поэтому фильтр ловит и
/// обходы: латиницу вместо похожих русских букв (xyй), цифры вместо букв (3ае6), разделители (х.у.й) и повторы (хууууй).
/// Дополнительные слова — настройка GameBox:BlockedNickWords (без перезапуска сборки).
/// </summary>
public sealed partial class NickFilter
{
    private static readonly string[] Adjectives = ["Снежный", "Ловкий", "Меткий", "Быстрый", "Хитрый", "Весёлый", "Смелый", "Зимний"];
    private static readonly string[] Nouns = ["Снеговик", "Пингвин", "Барс", "Ёж", "Заяц", "Медведь", "Филин", "Лис"];

    /// <summary>Корни, которые проверяются в русском прочтении ника (латиница и цифры заменены похожими русскими буквами).</summary>
    private static readonly string[] RussianRoots =
    [
        "хуй", "хуе", "хуя", "хуи", "пизд", "ебат", "ебан", "ебал", "ебло", "ебну", "ебуч", "еблан", "заеб", "уеб", "выеб",
        "наеб", "долбоеб", "бляд", "блят", "сука", "суки", "сучк", "мудак", "мудил", "пидор", "пидар", "пидр", "педик",
        "гандон", "гондон", "шлюх", "залуп", "дроч", "говн", "жоп", "дебил", "нацист", "фашист",
        // не выдавать себя за владельца сайта или службу поддержки
        "админ", "модератор", "директум", "поддержка",
    ];

    /// <summary>Корни, которые проверяются в латинском прочтении ника (цифры заменены похожими буквами).</summary>
    private static readonly string[] LatinRoots =
    [
        "fuck", "shit", "bitch", "cunt", "nigg", "faggot", "whore", "slut", "nazi", "hitler",
        // русский мат латиницей
        "pizd", "huy", "hui", "xuy", "xui", "ebat", "eban", "ebal", "blyad", "blyat", "suka", "pidor", "pidar", "mudak",
        "gandon", "zalup", "dolboeb",
        "admin", "moderator", "directum", "support",
    ];

    private static readonly Dictionary<char, char> ToCyrillic = new()
    {
        ['a'] = 'а', ['b'] = 'в', ['c'] = 'с', ['e'] = 'е', ['h'] = 'н', ['k'] = 'к', ['m'] = 'м', ['o'] = 'о', ['p'] = 'р',
        ['t'] = 'т', ['x'] = 'х', ['y'] = 'у', ['u'] = 'и', ['r'] = 'г', ['n'] = 'п',
        ['0'] = 'о', ['1'] = 'и', ['3'] = 'з', ['4'] = 'ч', ['6'] = 'б', ['8'] = 'в', ['9'] = 'д',
    };

    private static readonly Dictionary<char, char> ToLatin = new()
    {
        ['0'] = 'o', ['1'] = 'i', ['3'] = 'e', ['4'] = 'a', ['5'] = 's', ['7'] = 't', ['8'] = 'b',
        ['а'] = 'a', ['с'] = 'c', ['е'] = 'e', ['о'] = 'o', ['р'] = 'p', ['х'] = 'x', ['у'] = 'y', ['к'] = 'k', ['м'] = 'm', ['т'] = 't',
    };

    private readonly string[] _extra;

    public NickFilter()
        : this([])
    {
    }

    public NickFilter(IEnumerable<string> extraWords)
    {
        _extra = extraWords.Select(w => Normalize(w.Trim().ToLowerInvariant())).Where(w => w.Length > 0).Distinct().ToArray();
    }

    public string Generate() =>
        $"{Adjectives[RandomNumberGenerator.GetInt32(Adjectives.Length)]}{Nouns[RandomNumberGenerator.GetInt32(Nouns.Length)]}{RandomNumberGenerator.GetInt32(10, 100)}";

    /// <summary>Очищенный ник или null, если он пустой или недопустимый.</summary>
    public string? Clean(string? nick)
    {
        if (string.IsNullOrWhiteSpace(nick)) return null;
        var s = Spaces().Replace(nick.Trim(), " ");
        if (s.Length is < 2 or > 24 || !Allowed().IsMatch(s)) return null;
        return IsBlocked(s) ? null : s;
    }

    /// <summary>Ключ ника для сравнения: без регистра, ё = е, без лишних пробелов («Снежок» и «снежок» — один ник).</summary>
    public static string Key(string nick) => Spaces().Replace(nick.Trim(), " ").ToLowerInvariant().Replace('ё', 'е');

    private bool IsBlocked(string nick)
    {
        var compact = Normalize(nick.ToLowerInvariant());
        var cyrillic = Collapse(Map(compact, ToCyrillic));
        var latin = Collapse(Map(compact, ToLatin));
        var variants = new[] { compact, Collapse(compact), cyrillic, latin };
        return variants.Any(v => RussianRoots.Any(r => v.Contains(r, StringComparison.Ordinal)))
               || new[] { latin, compact }.Any(v => LatinRoots.Any(r => v.Contains(r, StringComparison.Ordinal)))
               || variants.Any(v => _extra.Any(r => v.Contains(r, StringComparison.Ordinal)));
    }

    /// <summary>Нижний регистр уже есть; ё = е, разделители и мягкие/твёрдые знаки внутри слова убираются.</summary>
    private static string Normalize(string lower)
    {
        var sb = new StringBuilder(lower.Length);
        foreach (var c in lower.Replace('ё', 'е'))
        {
            if (c is ' ' or '_' or '-' or '.' or 'ъ' or 'ь') continue;
            sb.Append(c);
        }
        return sb.ToString();
    }

    private static string Map(string s, Dictionary<char, char> table)
    {
        var chars = s.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (table.TryGetValue(chars[i], out var m)) chars[i] = m;
        }
        return new string(chars);
    }

    /// <summary>Повторы одной буквы схлопываются: «хууууй» → «хуй».</summary>
    private static string Collapse(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s)
        {
            if (sb.Length == 0 || sb[^1] != c) sb.Append(c);
        }
        return sb.ToString();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^[\p{L}\d _\-.]+$")]
    private static partial Regex Allowed();
}
