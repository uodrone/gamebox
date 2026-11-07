using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Identity.Shared.Web;

/// <summary>Ограничение частоты: вход, регистрация, сброс пароля, гостевые токены (ТЗ 5, 12).</summary>
public static class AccountRateLimits
{
    public const string Account = "account";
    public const string Token = "token";

    public static IServiceCollection AddAccountRateLimits(this IServiceCollection services) =>
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            // отдельный счётчик на каждую форму: попытки входа не съедают лимит регистрации и сброса
            o.AddPolicy(Account, ctx => HttpMethods.IsPost(ctx.Request.Method)
                ? PerIp(ctx, 10, ctx.Request.Path.Value ?? "")
                : RateLimitPartition.GetNoLimiter("get"));
            o.AddPolicy(Token, ctx => PerIp(ctx, 60, "token"));
        });

    private static RateLimitPartition<string> PerIp(HttpContext ctx, int perMinute, string scope) =>
        RateLimitPartition.GetFixedWindowLimiter(
            $"{ctx.Connection.RemoteIpAddress}|{scope.ToLowerInvariant()}",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) });
}
