using System.Security.Cryptography;
using System.Text;
using GameBox.Server.Shared.Options;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Features.NickScores.Controllers;

/// <summary>
/// Доступ администратора к скрытию ников: заголовок X-Admin-Token совпадает с GameBox:NickScores:AdminToken.
/// Без настроенного токена администрирование выключено (404), неверный токен — 403.
/// </summary>
public sealed class NickAdminFilter(IOptions<GameBoxOptions> options) : IActionFilter
{
    public const string Header = "X-Admin-Token";

    public void OnActionExecuting(ActionExecutingContext context)
    {
        var expected = options.Value.NickScores.AdminToken;
        if (string.IsNullOrEmpty(expected))
        {
            context.Result = new NotFoundResult();
            return;
        }
        var given = context.HttpContext.Request.Headers[Header].ToString();
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(given), Encoding.UTF8.GetBytes(expected)))
        {
            context.Result = new ObjectResult(new ProblemDetails { Status = 403, Title = "Нужен токен администратора" }) { StatusCode = 403 };
        }
    }

    public void OnActionExecuted(ActionExecutedContext context)
    {
    }
}
