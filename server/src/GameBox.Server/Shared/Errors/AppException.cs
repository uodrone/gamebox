namespace GameBox.Server.Shared.Errors;

/// <summary>
/// Базовое исключение приложения: глобальный обработчик превращает его в ProblemDetails с HTTP-статусом
/// и машинным кодом ошибки (поле <c>code</c>), по которому клиент показывает понятный текст.
/// </summary>
public abstract class AppException(int statusCode, string code, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public string Code { get; } = code;
}
