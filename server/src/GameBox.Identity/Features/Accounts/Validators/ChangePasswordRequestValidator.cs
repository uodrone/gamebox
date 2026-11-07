using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Services;

namespace GameBox.Identity.Features.Accounts.Validators;

/// <summary>Формат полей смены пароля. Текущий пароль проверяет сервис: у аккаунта через Google его может не быть.</summary>
public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(r => r.CurrentPassword).MaximumLength(MaxLengthPasswordValidator.MaxLength);
        RuleFor(r => r.Password).NotEmpty().WithMessage("Придумайте новый пароль").MaximumLength(MaxLengthPasswordValidator.MaxLength);
        RuleFor(r => r.ConfirmPassword).Equal(r => r.Password).WithMessage("Пароли не совпадают");
    }
}
