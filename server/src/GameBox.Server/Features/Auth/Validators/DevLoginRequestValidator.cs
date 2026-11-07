using FluentValidation;
using GameBox.Server.Features.Auth.Dtos;

namespace GameBox.Server.Features.Auth.Validators;

public sealed class DevLoginRequestValidator : AbstractValidator<DevLoginRequest>
{
    public DevLoginRequestValidator()
    {
        RuleFor(r => r.Nick)
            .NotEmpty().WithMessage("Укажите ник")
            .Length(2, 24).WithMessage("Ник — от 2 до 24 символов");
    }
}
