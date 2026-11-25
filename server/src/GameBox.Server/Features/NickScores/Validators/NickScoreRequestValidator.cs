using FluentValidation;
using GameBox.Server.Features.NickScores.Dtos;
using GameBox.Server.Features.Results.Validators;

namespace GameBox.Server.Features.NickScores.Validators;

public sealed class NickScoreRequestValidator : AbstractValidator<NickScoreRequest>
{
    public NickScoreRequestValidator()
    {
        RuleFor(r => r.Nick).NotEmpty().WithMessage("Введите ник")
            .Must(n => n is null || n.Trim().Length is >= 2 and <= 24).WithMessage("Ник — от 2 до 24 символов")
            .Matches(@"^[\p{L}\d _\-.]+$").WithMessage("В нике можно использовать буквы, цифры, пробел и знаки _ - .");
        RuleFor(r => r.Run).NotNull().WithMessage("Нужен прогон").SetValidator(new SoloResultRequestValidator());
    }
}
