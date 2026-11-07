using FluentValidation.Results;
using GameBox.Identity.Features.Accounts.Dtos;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace GameBox.Identity.Shared.Web;

/// <summary>Перенос ошибок FluentValidation и сервисов аккаунта в ModelState страницы (ошибки по полям формы).</summary>
public static class ValidationExtensions
{
    public static bool AddTo(this ValidationResult result, ModelStateDictionary modelState, string prefix = "Input")
    {
        foreach (var error in result.Errors) modelState.AddModelError($"{prefix}.{error.PropertyName}", error.ErrorMessage);
        return result.IsValid;
    }

    public static void AddTo(this AccountResult result, ModelStateDictionary modelState, string prefix = "Input")
    {
        foreach (var (field, message) in result.Errors) modelState.AddModelError(string.IsNullOrEmpty(field) ? "" : $"{prefix}.{field}", message);
    }
}
