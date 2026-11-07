using Microsoft.AspNetCore.Identity;

namespace GameBox.Identity.Features.Accounts.Services;

/// <summary>Сообщения ASP.NET Core Identity на русском.</summary>
public sealed class RussianIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), $"Пароль должен быть не короче {length} символов");

    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "В пароле нужна заглавная буква");

    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "В пароле нужна строчная буква");

    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "В пароле нужна цифра");

    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "В пароле нужен спецсимвол");

    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "Этот адрес уже зарегистрирован");

    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "Этот адрес уже зарегистрирован");

    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "Неверный адрес почты");

    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "Ссылка недействительна или устарела");

    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "Неверный пароль");

    public override IdentityError LoginAlreadyAssociated() => Error(nameof(LoginAlreadyAssociated), "Этот способ входа уже привязан к другому аккаунту");

    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
}
