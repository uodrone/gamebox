using FluentValidation;
using GameBox.Server.Features.Results.Dtos;

namespace GameBox.Server.Features.Results.Validators;

public sealed class SoloResultRequestValidator : AbstractValidator<SoloResultRequest>
{
    /// <summary>Предел длины лога ввода (защита от перегрузки повтором).</summary>
    public const int MaxLogEntries = 250_000;

    public SoloResultRequestValidator()
    {
        RuleFor(r => r.Game).NotEmpty().MaximumLength(32).Matches("^[a-z0-9-]+$").WithMessage("Неверный идентификатор игры");
        RuleFor(r => r.EndTick).GreaterThan(0).WithMessage("Тик окончания должен быть положительным");
        RuleFor(r => r.Score).GreaterThanOrEqualTo(0);
        RuleFor(r => r.Log).NotNull().WithMessage("Нужен лог ввода")
            .Must(log => log.Length <= MaxLogEntries).WithMessage($"Лог длиннее {MaxLogEntries} записей")
            .Must(log => log.All(row => row is { Length: 6 })).WithMessage("Каждая запись лога — 6 чисел");
    }
}
