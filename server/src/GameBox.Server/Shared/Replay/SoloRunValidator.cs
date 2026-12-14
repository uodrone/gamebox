using FluentValidation;

namespace GameBox.Server.Shared.Replay;

/// <summary>Валидация соло-прогона: формат полей и предел длины лога (защита сервера от перегрузки повтором).</summary>
public sealed class SoloRunValidator : AbstractValidator<SoloRun>
{
    /// <summary>Предел длины лога ввода.</summary>
    public const int MaxLogEntries = 250_000;

    public SoloRunValidator()
    {
        RuleFor(r => r.Game).NotEmpty().MaximumLength(32).Matches("^[a-z0-9-]+$").WithMessage("Неверный идентификатор игры");
        RuleFor(r => r.EndTick).GreaterThan(0).WithMessage("Тик окончания должен быть положительным");
        RuleFor(r => r.Score).GreaterThanOrEqualTo(0);
        RuleFor(r => r.Version).GreaterThan(0);
        RuleFor(r => r.Log).NotNull().WithMessage("Нужен лог ввода")
            .Must(log => log.Length <= MaxLogEntries).WithMessage($"Лог длиннее {MaxLogEntries} записей")
            .Must(log => log.All(row => row is { Length: 6 })).WithMessage("Каждая запись лога — 6 чисел");
    }
}
