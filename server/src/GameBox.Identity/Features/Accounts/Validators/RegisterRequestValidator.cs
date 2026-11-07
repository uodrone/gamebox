using FluentValidation;
using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Services;

namespace GameBox.Identity.Features.Accounts.Validators;

/// <summary>Формат полей регистрации. Сложность пароля проверяет политика ASP.NET Core Identity.</summary>
public sealed class RegisterRequestValidator : AbstractValidator<RegisterRequest>
{
    public RegisterRequestValidator(NickPolicy nicks)
    {
        RuleFor(r => r.Email).NotEmpty().WithMessage("Укажите почту").EmailAddress().WithMessage("Неверный адрес почты").MaximumLength(256);
        RuleFor(r => r.Nick).NotEmpty().WithMessage("Укажите ник")
            .Must(n => nicks.Clean(n) is not null).WithMessage($"Ник: {NickPolicy.MinLength}–{NickPolicy.MaxLength} символов, буквы, цифры, пробел, _ - . и без грубых слов");
        RuleFor(r => r.Password).NotEmpty().WithMessage("Придумайте пароль").MaximumLength(MaxLengthPasswordValidator.MaxLength);
        RuleFor(r => r.ConfirmPassword).Equal(r => r.Password).WithMessage("Пароли не совпадают");
        RuleFor(r => r.Consent).Equal(true).WithMessage("Без согласия на обработку персональных данных регистрация невозможна");
    }
}
