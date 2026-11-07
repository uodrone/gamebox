using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;

namespace GameBox.Identity.Features.Accounts.Validators;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().WithMessage("Укажите почту").MaximumLength(256);
        RuleFor(r => r.Password).NotEmpty().WithMessage("Укажите пароль").MaximumLength(128);
    }
}
