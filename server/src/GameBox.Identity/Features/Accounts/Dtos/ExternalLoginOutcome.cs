namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Итог входа через внешнего провайдера.</summary>
/// <param name="SignedIn">Вход выполнен (способ уже привязан или найден аккаунт с тем же подтверждённым адресом).</param>
/// <param name="NeedsRegistration">Новый игрок: нужно выбрать ник и дать согласие.</param>
/// <param name="SuggestedNick">Ник, предложенный по имени из профиля провайдера.</param>
/// <param name="Error">Почему вход не выполнен.</param>
public sealed record ExternalLoginOutcome(bool SignedIn, bool NeedsRegistration, string? SuggestedNick, string? Error);
