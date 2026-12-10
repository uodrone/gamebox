using FluentValidation;
using GameBox.Server.Features.Auth.Dtos;

namespace GameBox.Server.Features.Auth.Validators;

public sealed class GuestLoginRequestValidator : AbstractValidator<GuestLoginRequest>
{
    public GuestLoginRequestValidator()
    {
        RuleFor(r => r.Nick).MaximumLength(64).WithMessage("Ник слишком длинный");
        RuleFor(r => r.Token).MaximumLength(2048).WithMessage("Токен слишком длинный");
    }
}
