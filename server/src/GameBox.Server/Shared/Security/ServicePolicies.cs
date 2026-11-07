using Microsoft.AspNetCore.Authorization;

namespace GameBox.Server.Shared.Security;

/// <summary>
/// Политики для вызовов от других сервисов. Identity подписывает сервисный токен своим ключом (RS256, проверка по JWKS),
/// с player_type=service и sub=service:identity. Токены собственной выдачи (HS256) этих claims не содержат,
/// а сервисный токен не может выступать игроком (PlayerIdentity его не принимает).
/// </summary>
public static class ServicePolicies
{
    public const string IdentityService = "IdentityService";
    public const string ServiceType = "service";
    public const string IdentitySubject = "service:identity";

    /// <param name="options">Настройки авторизации.</param>
    /// <param name="identityConfigured">Без Identity сервисные эндпоинты закрыты для всех.</param>
    public static AuthorizationOptions AddServicePolicies(this AuthorizationOptions options, bool identityConfigured)
    {
        options.AddPolicy(IdentityService, p =>
        {
            if (!identityConfigured)
            {
                p.RequireAssertion(_ => false);
                return;
            }
            p.AddAuthenticationSchemes(PlayerAuthenticationSchemes.Identity)
                .RequireAuthenticatedUser()
                .RequireClaim(PlayerIdentity.PlayerTypeClaim, ServiceType)
                .RequireClaim(PlayerIdentity.SubjectClaim, IdentitySubject);
        });
        // [Authorize] без политики — только игрок (гость или аккаунт), но не сервисный токен
        options.DefaultPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(ctx => PlayerIdentity.FromPrincipal(ctx.User) is not null)
            .Build();
        return options;
    }
}
