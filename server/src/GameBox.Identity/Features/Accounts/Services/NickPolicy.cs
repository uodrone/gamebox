using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace GameBox.Identity.Features.Accounts.Services;

/// <summary>Ники: генерация и фильтр недопустимых слов (ТЗ 5, 12). Список слов — заготовка, пополняется отдельно.</summary>
public sealed partial class NickPolicy
{
    public const int MinLength = 2;
    public const int MaxLength = 24;

    private static readonly string[] Adjectives = ["Снежный", "Ловкий", "Меткий", "Быстрый", "Хитрый", "Весёлый", "Смелый", "Зимний"];
    private static readonly string[] Nouns = ["Снеговик", "Пингвин", "Барс", "Ёж", "Заяц", "Медведь", "Филин", "Лис"];
    private static readonly string[] Banned = ["хуй", "пизд", "ебат", "ебан", "бляд", "сука", "fuck", "shit", "nigger", "admin", "модератор"];

    public string Generate() =>
        $"{Adjectives[RandomNumberGenerator.GetInt32(Adjectives.Length)]}{Nouns[RandomNumberGenerator.GetInt32(Nouns.Length)]}{RandomNumberGenerator.GetInt32(10, 100)}";

    /// <summary>Очищенный ник или null, если он пустой или недопустимый.</summary>
    public string? Clean(string? nick)
    {
        if (string.IsNullOrWhiteSpace(nick)) return null;
        var s = Spaces().Replace(nick.Trim(), " ");
        if (s.Length is < MinLength or > MaxLength || !Allowed().IsMatch(s)) return null;
        var lower = s.ToLowerInvariant().Replace('ё', 'е');
        return Banned.Any(bad => lower.Contains(bad, StringComparison.Ordinal)) ? null : s;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^[\p{L}\d _\-.]+$")]
    private static partial Regex Allowed();
}
