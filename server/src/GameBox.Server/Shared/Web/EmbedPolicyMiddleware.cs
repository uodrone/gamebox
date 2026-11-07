using GameBox.Server.Shared.Options;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Shared.Web;

/// <summary>
/// Контроль встраивания (ТЗ 6): страницы игр (/games/…) получают CSP frame-ancestors по публичному ключу сайта
/// из параметра <c>site</c>. Без ключа или с неизвестным ключом встраивание разрешено только на самой платформе.
/// В продакшене тот же заголовок формирует прокси/статический сервер; здесь — для локальной разработки и проверки.
/// </summary>
public sealed class EmbedPolicyMiddleware(RequestDelegate next, IOptions<GameBoxOptions> options)
{
    public Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;
        if (path.StartsWithSegments("/games"))
        {
            var ancestors = "'self'";
            var key = context.Request.Query["site"].ToString();
            if (key.Length is > 0 and <= 64 && options.Value.EmbedSites.TryGetValue(key, out var sites))
            {
                var clean = sites.Where(s => Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme is "https" or "http").Select(s => s.TrimEnd('/'));
                ancestors = string.Join(' ', clean.Prepend("'self'"));
            }
            context.Response.Headers.ContentSecurityPolicy = $"frame-ancestors {ancestors}";
        }
        context.Response.Headers.XContentTypeOptions = "nosniff";
        context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        return next(context);
    }
}
