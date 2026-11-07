using System.Text.Json;
using GameBox.Server.Shared.Options;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Shared.Web;

/// <summary>
/// Раздача Frontend в разработке, как её делает Caddy в продакшене:
/// /config.json с адресами API и игр (доступен с любого сайта — загрузчику встраивания) и страница игры
/// в корне её собственного origin (http://snowcraft.localhost:5080/ → /games/snowcraft/).
/// </summary>
public sealed class DevFrontendMiddleware(RequestDelegate next, IOptions<GameBoxOptions> options)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        var frontend = options.Value.Frontend;
        if (HttpMethods.IsGet(request.Method) && request.Path == "/config.json")
        {
            context.Response.Headers.AccessControlAllowOrigin = "*";
            context.Response.Headers.CacheControl = "no-cache";
            return context.Response.WriteAsJsonAsync(new { api = frontend.Api ?? "", games = frontend.Games }, Json);
        }
        if (request.Path == "/" && GameOfHost(frontend, request.Host) is { } game)
        {
            request.Path = $"/games/{game}/";
        }
        return next(context);
    }

    /// <summary>Игра, чей адрес совпадает с хостом запроса (с портом).</summary>
    public static string? GameOfHost(FrontendOptions frontend, HostString host) =>
        frontend.Games.FirstOrDefault(g =>
            Uri.TryCreate(g.Value, UriKind.Absolute, out var url)
            && string.Equals(url.Authority, host.Value, StringComparison.OrdinalIgnoreCase)
            && url.AbsolutePath == "/").Key;
}
