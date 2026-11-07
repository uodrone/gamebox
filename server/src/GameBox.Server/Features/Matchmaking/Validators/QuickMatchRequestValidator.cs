using FluentValidation;
using GameBox.Server.Features.Matchmaking.Dtos;

namespace GameBox.Server.Features.Matchmaking.Validators;

public sealed class QuickMatchRequestValidator : AbstractValidator<QuickMatchRequest>
{
    public QuickMatchRequestValidator()
    {
        RuleFor(r => r.Game).NotEmpty().MaximumLength(32).Matches("^[a-z0-9-]+$").WithMessage("Неверный идентификатор игры");
        RuleFor(r => r.Mode).NotEmpty().MaximumLength(32).Matches("^[a-z0-9-]+$").WithMessage("Неверный режим");
    }
}
