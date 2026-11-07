using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Services;

namespace GameBox.Identity.Features.Accounts.Validators;

public sealed class ChangeNickRequestValidator : AbstractValidator<ChangeNickRequest>
{
    public ChangeNickRequestValidator(NickPolicy nicks)
    {
        RuleFor(r => r.Nick).NotEmpty().WithMessage("Укажите ник")
            .Must(n => nicks.Clean(n) is not null).WithMessage($"Ник: {NickPolicy.MinLength}–{NickPolicy.MaxLength} символов, буквы, цифры, пробел, _ - . и без грубых слов");
    }
}
