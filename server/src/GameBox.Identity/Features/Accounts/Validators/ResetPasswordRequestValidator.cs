using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Services;

namespace GameBox.Identity.Features.Accounts.Validators;

public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().EmailAddress().WithMessage("Неверный адрес почты");
        RuleFor(r => r.Code).NotEmpty().WithMessage("Ссылка недействительна");
        RuleFor(r => r.Password).NotEmpty().WithMessage("Придумайте пароль").MaximumLength(MaxLengthPasswordValidator.MaxLength);
        RuleFor(r => r.ConfirmPassword).Equal(r => r.Password).WithMessage("Пароли не совпадают");
    }
}
