using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace GameBox.Server.Shared.Web;

/// <summary>Политики ограничения частоты запросов по IP (ТЗ 12).</summary>
public static class RateLimits
{
    public const string Auth = "auth";
    public const string Join = "join";
    public const string Results = "results";

    public static IServiceCollection AddGameBoxRateLimits(this IServiceCollection services) =>
        services.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.AddPolicy(Auth, ctx => PerIp(ctx, 30));
            o.AddPolicy(Join, ctx => PerIp(ctx, 20));
            o.AddPolicy(Results, ctx => PerIp(ctx, 10));
        });

    private static RateLimitPartition<string> PerIp(HttpContext ctx, int perMinute) =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) });
}
