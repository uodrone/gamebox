namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Привязанный внешний способ входа (Google и т. п.).</summary>
public sealed record LinkedLogin(string Provider, string ProviderKey, string DisplayName);
