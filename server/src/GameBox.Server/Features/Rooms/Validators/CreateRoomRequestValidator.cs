using FluentValidation;
using GameBox.Server.Features.Rooms.Dtos;

namespace GameBox.Server.Features.Rooms.Validators;

public sealed class CreateRoomRequestValidator : AbstractValidator<CreateRoomRequest>
{
    public CreateRoomRequestValidator()
    {
        RuleFor(r => r.Game).NotEmpty().MaximumLength(32).Matches("^[a-z0-9-]+$").WithMessage("Неверный идентификатор игры");
        RuleFor(r => r.Mode).NotEmpty().MaximumLength(32).Matches("^[a-z0-9-]+$").WithMessage("Неверный режим");
        RuleFor(r => r.Nick).MaximumLength(24).When(r => !string.IsNullOrWhiteSpace(r.Nick));
    }
}
