namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Сводка аккаунта для страницы «Аккаунт».</summary>
public sealed record AccountProfile(
    string Nick,
    string? Email,
    DateTimeOffset CreatedAt,
    bool HasPassword,
    IReadOnlyList<LinkedLogin> Logins,
    bool CanRemoveLogin);
