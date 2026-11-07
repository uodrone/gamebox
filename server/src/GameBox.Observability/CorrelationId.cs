using System.Diagnostics;

namespace GameBox.Observability;

/// <summary>
/// Идентификатор цепочки запросов: приходит в заголовке X-Correlation-Id (от прокси, клиента или другого сервиса)
/// или берётся из trace id текущего запроса. Возвращается в ответе и попадает в каждую строку лога.
/// </summary>
public static class CorrelationId
{
    public const string Header = "X-Correlation-Id";
    public const string LogProperty = "CorrelationId";
    public const int MaxLength = 64;

    /// <summary>Значение из заголовка принимается, только если оно короткое и без управляющих символов (защита логов от подделки строк).</summary>
    public static bool IsValid(string? value) =>
        !string.IsNullOrEmpty(value) && value.Length <= MaxLength && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':');

    public static string Resolve(string? incoming, Activity? activity) =>
        IsValid(incoming) ? incoming! : activity?.TraceId.ToString() ?? Guid.NewGuid().ToString("N");
}
