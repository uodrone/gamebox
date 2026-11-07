namespace GameBox.Identity.Features.Tokens.Services;

/// <summary>Claims токена игрока (ТЗ 5): sub — идентификатор игрока, name — ник, player_type — гость или аккаунт.</summary>
public static class PlayerClaims
{
    public const string PlayerType = "player_type";
    public const string Guest = "guest";
    public const string Account = "account";

    /// <summary>Нестандартный grant для гостевого входа: токен выдаётся сразу, без регистрации.</summary>
    public const string GuestGrantType = "urn:gamebox:grant-type:guest";

    /// <summary>Область доступа к API игр; её ресурс — аудитория access-токена.</summary>
    public const string GameScope = "gamebox";

    public const string GuestPrefix = "guest:";
}
