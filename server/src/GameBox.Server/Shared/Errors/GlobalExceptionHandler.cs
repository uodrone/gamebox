using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GameBox.Server.Shared.Errors;

/// <summary>
/// Единая точка превращения исключений в ProblemDetails (с traceId и машинным кодом <c>code</c>).
/// 4xx пишутся в лог как Warning, 5xx — как Error; для 500 в продакшене наружу не уходят детали.
/// </summary>
public sealed class GlobalExceptionHandler(IProblemDetailsService problems, IHostEnvironment env, ILogger<GlobalExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        var (status, code, detail) = exception switch
        {
            AppException app => (app.StatusCode, app.Code, app.Message),
            // нарушение уникального ключа — гонка, которую предварительная проверка не поймала
            DbUpdateException => (StatusCodes.Status409Conflict, ErrorCodes.Conflict, "Данные изменились одновременно, повторите действие"),
            OperationCanceledException when ct.IsCancellationRequested => (499, "cancelled", "Запрос отменён"),
            _ => (StatusCodes.Status500InternalServerError, ErrorCodes.Internal,
                env.IsDevelopment() ? exception.Message : "Внутренняя ошибка сервера"),
        };

        if (status >= 500) logger.LogError(exception, "Ошибка {Code} на {Path}", code, http.Request.Path);
        else logger.LogWarning("Ошибка {Status} {Code} на {Path}: {Detail}", status, code, http.Request.Path, detail);

        http.Response.StatusCode = status;
        var problem = new ProblemDetails { Status = status, Detail = detail, Instance = http.Request.Path };
        problem.Extensions["code"] = code;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problem, Exception = exception });
    }
}
