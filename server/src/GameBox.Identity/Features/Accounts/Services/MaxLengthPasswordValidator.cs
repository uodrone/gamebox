using GameBox.Identity.Features.Accounts.Entities;
using Microsoft.AspNetCore.Identity;

namespace GameBox.Identity.Features.Accounts.Services;

/// <summary>Пароль не длиннее 128 символов — защита от перегрузки хешированием (ТЗ 5, допущение).</summary>
public sealed class MaxLengthPasswordValidator : IPasswordValidator<ApplicationUser>
{
    public const int MaxLength = 128;

    public Task<IdentityResult> ValidateAsync(UserManager<ApplicationUser> manager, ApplicationUser user, string? password) =>
        Task.FromResult(password is { Length: > MaxLength }
            ? IdentityResult.Failed(new IdentityError { Code = "PasswordTooLong", Description = $"Пароль должен быть не длиннее {MaxLength} символов" })
            : IdentityResult.Success);
}
