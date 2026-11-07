using System.Text;
using System.Text.Json;
using GameBox.Server.Shared.Errors;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace GameBox.Server.Shared.Security;

/// <summary>
/// Схемы аутентификации игрока. «Player» — политика, выбирающая схему по токену:
/// RS256 от Identity Server (проверка по JWKS) или HS256 собственной выдачи (разработка без Identity, тестовые аккаунты).
/// </summary>
public static class PlayerAuthenticationSchemes
{
    public const string Player = "Player";
    public const string Identity = "IdentityBearer";

    public static AuthenticationBuilder AddPlayerAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var authority = configuration["GameBox:IdentityAuthority"];
        var internalAddress = configuration["GameBox:IdentityInternalAddress"];
        var requireHttps = configuration.GetValue("GameBox:IdentityRequireHttps", true);
        var audience = configuration["GameBox:Audience"] ?? "gamebox";
        var builder = services.AddAuthentication(Player)
            .AddPolicyScheme(Player, Player, o => o.ForwardDefaultSelector = ctx =>
                !string.IsNullOrEmpty(authority) && !IsLocalToken(ctx.Request.Headers.Authorization.ToString())
                    ? Identity
                    : GameBoxAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, GameBoxAuthenticationHandler>(
                GameBoxAuthenticationHandler.SchemeName, null);

        if (!string.IsNullOrEmpty(authority))
        {
            builder.AddJwtBearer(Identity, o =>
            {
                o.Authority = authority;
                o.Audience = audience;
                o.RequireHttpsMetadata = requireHttps;
                if (!string.IsNullOrEmpty(internalAddress))
                {
                    // контейнеры: ключи берём напрямую у Identity во внутренней сети, а не через публичный домен
                    var retriever = new InternalAddressDocumentRetriever(Slash(authority), Slash(internalAddress), requireHttps: false);
                    o.ConfigurationManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                        retriever.Rewrite(Slash(authority) + ".well-known/openid-configuration"),
                        new OpenIdConnectConfigurationRetriever(),
                        retriever);
                }
                o.MapInboundClaims = false; // sub, name, player_type остаются как есть
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    NameClaimType = PlayerIdentity.NickClaim,
                    ValidAudience = audience,
                    ValidateIssuer = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
                o.Events = new JwtBearerEvents
                {
                    OnChallenge = async ctx =>
                    {
                        ctx.HandleResponse();
                        await WriteUnauthorizedAsync(ctx.HttpContext);
                    },
                };
            });
        }
        return builder;
    }

    /// <summary>401 в формате ProblemDetails с кодом unauthorized.</summary>
    public static async Task WriteUnauthorizedAsync(HttpContext http)
    {
        http.Response.StatusCode = StatusCodes.Status401Unauthorized;
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Detail = "Нужен токен игрока: войдите или начните гостевую сессию",
            Instance = http.Request.Path,
        };
        problem.Extensions["code"] = ErrorCodes.Unauthorized;
        await http.RequestServices.GetRequiredService<IProblemDetailsService>()
            .WriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problem });
    }

    private static string Slash(string address) => address.EndsWith('/') ? address : address + "/";

    /// <summary>Токен собственной выдачи (HS256) — его проверяет GameBoxAuthenticationHandler.</summary>
    private static bool IsLocalToken(string header)
    {
        if (!header.StartsWith("Bearer ", StringComparison.Ordinal)) return true;
        var token = header["Bearer ".Length..].Trim();
        var dot = token.IndexOf('.');
        if (dot <= 0) return true;
        try
        {
            using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(token[..dot])));
            return doc.RootElement.TryGetProperty("alg", out var alg) && alg.GetString() == "HS256";
        }
        catch (Exception e) when (e is JsonException or FormatException or ArgumentException)
        {
            return true;
        }
    }
}
