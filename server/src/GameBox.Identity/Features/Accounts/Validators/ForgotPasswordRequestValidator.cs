using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;

namespace GameBox.Identity.Features.Accounts.Validators;

public sealed class ForgotPasswordRequestValidator : AbstractValidator<ForgotPasswordRequest>
{
    public ForgotPasswordRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().WithMessage("Укажите почту").EmailAddress().WithMessage("Неверный адрес почты").MaximumLength(256);
    }
}
