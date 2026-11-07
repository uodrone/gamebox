namespace GameBox.Observability;

/// <summary>Настройки наблюдаемости (секция "Observability", переменные окружения Observability__*).</summary>
public sealed class ObservabilityOptions
{
    public const string Section = "Observability";

    /// <summary>Логи в JSON (одна строка — одно событие) для сборщика логов. По умолчанию — вне Development.</summary>
    public bool? JsonLogs { get; set; }

    /// <summary>Публиковать метрики Prometheus. Эндпоинт закрывается от внешнего мира на прокси.</summary>
    public bool MetricsEnabled { get; set; } = true;

    public string MetricsPath { get; set; } = "/metrics";
}
