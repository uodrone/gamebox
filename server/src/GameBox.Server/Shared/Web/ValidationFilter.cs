using FluentValidation;
using GameBox.Server.Shared.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace GameBox.Server.Shared.Web;

/// <summary>
/// Проверка входных DTO валидаторами FluentValidation до контроллера:
/// ошибки → 400 ValidationProblemDetails с ошибками по полям и кодом validation_failed.
/// </summary>
public sealed class ValidationFilter(IServiceProvider services) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, string[]>();
        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;
            if (services.GetService(typeof(IValidator<>).MakeGenericType(argument.GetType())) is not IValidator validator) continue;
            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            foreach (var group in result.Errors.GroupBy(e => JsonName(e.PropertyName)))
            {
                errors[group.Key] = group.Select(e => e.ErrorMessage).ToArray();
            }
        }
        if (errors.Count == 0)
        {
            await next();
            return;
        }
        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Detail = "Проверьте поля запроса",
            Instance = context.HttpContext.Request.Path,
        };
        problem.Extensions["code"] = ErrorCodes.ValidationFailed;
        context.Result = new BadRequestObjectResult(problem);
    }

    private static string JsonName(string property) =>
        string.IsNullOrEmpty(property) ? property : char.ToLowerInvariant(property[0]) + property[1..];
}
