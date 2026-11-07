namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Итог входа. Для неверной почты и неверного пароля ответ одинаковый (ТЗ 5).</summary>
public enum LoginOutcome
{
    Success,
    InvalidCredentials,
    EmailNotConfirmed,
    LockedOut,
}
