namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Итог операции с аккаунтом: успех или ошибки по полям (ключ — имя поля формы, пустой — общая ошибка).</summary>
public sealed record AccountResult(bool Succeeded, IReadOnlyList<KeyValuePair<string, string>> Errors)
{
    public static readonly AccountResult Success = new(true, []);

    public static AccountResult Fail(string field, string message) => new(false, [new(field, message)]);

    public static AccountResult Fail(IEnumerable<KeyValuePair<string, string>> errors) => new(false, errors.ToList());
}
