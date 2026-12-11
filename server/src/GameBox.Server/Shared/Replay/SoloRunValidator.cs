using FluentValidation;

namespace GameBox.Server.Shared.Replay;

/// <summary>Валидация полей соло-прогона (общая для всех потребителей SoloRun).</summary>
public sealed class SoloRunValidator : AbstractValidator<SoloRun>
{
    public SoloRunValidator()
    {
        RuleFor(r => r.Game).NotEmpty();
        RuleFor(r => r.EndTick).GreaterThan(0);
        RuleFor(r => r.Log).NotNull();
        RuleFor(r => r.Version).GreaterThan(0);
    }
}