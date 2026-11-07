using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace GameBox.Observability;

/// <summary>Кладёт correlation-id в контекст логов запроса и в заголовок ответа.</summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var id = CorrelationId.Resolve(context.Request.Headers[CorrelationId.Header], Activity.Current);
        context.Items[CorrelationId.LogProperty] = id;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationId.Header] = id;
            return Task.CompletedTask;
        });
        using (LogContext.PushProperty(CorrelationId.LogProperty, id))
        {
            await next(context);
        }
    }
}
