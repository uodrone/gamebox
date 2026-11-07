namespace GameBox.Identity.Features.Tokens.Services;

/// <summary>Завершение всех сессий игрока: отзыв refresh-токенов и авторизаций (после сброса пароля, при удалении аккаунта).</summary>
public interface ISessionRevoker
{
    Task<int> RevokeAllAsync(string subject, CancellationToken ct);
}
