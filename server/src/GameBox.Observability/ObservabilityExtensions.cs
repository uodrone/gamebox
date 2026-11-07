using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace GameBox.Observability;

/// <summary>
/// Наблюдаемость сервиса (ТЗ 13): структурированные логи Serilog в stdout с correlation-id,
/// журнал запросов (4xx — Warning, 5xx — Error), метрики ASP.NET Core, рантайма и собственных счётчиков в формате Prometheus.
/// </summary>
public static class ObservabilityExtensions
{
    private const string TextTemplate = "[{Timestamp:HH:mm:ss} {Level:u3}] {CorrelationId} {SourceContext}: {Message:lj}{NewLine}{Exception}";

    /// <param name="builder">Построитель приложения.</param>
    /// <param name="serviceName">Имя сервиса в логах и метриках.</param>
    /// <param name="meters">Имена собственных Meter сервиса, которые нужно публиковать.</param>
    public static WebApplicationBuilder AddGameBoxObservability(this WebApplicationBuilder builder, string serviceName, params string[] meters)
    {
        var options = builder.Configuration.GetSection(ObservabilityOptions.Section).Get<ObservabilityOptions>() ?? new ObservabilityOptions();
        var json = options.JsonLogs ?? !builder.Environment.IsDevelopment();
        builder.Services.Configure<ObservabilityOptions>(builder.Configuration.GetSection(ObservabilityOptions.Section));

        builder.Services.AddSerilog((services, logger) =>
        {
            logger.MinimumLevel.Information()
                .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
                .MinimumLevel.Override("OpenIddict", LogEventLevel.Warning)
                .ReadFrom.Configuration(builder.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Service", serviceName);
            if (json) logger.WriteTo.Console(new RenderedCompactJsonFormatter());
            else logger.WriteTo.Console(outputTemplate: TextTemplate, formatProvider: System.Globalization.CultureInfo.InvariantCulture);
        }, preserveStaticLogger: true);

        if (options.MetricsEnabled)
        {
            builder.Services.AddOpenTelemetry()
                .ConfigureResource(r => r.AddService(serviceName))
                .WithMetrics(m => m
                    .AddAspNetCoreInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddMeter(meters)
                    .AddPrometheusExporter());
        }
        return builder;
    }

    /// <summary>Correlation-id и журнал запросов — в самом начале конвейера; /metrics — если метрики включены.</summary>
    public static WebApplication UseGameBoxObservability(this WebApplication app)
    {
        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseSerilogRequestLogging(o =>
        {
            o.MessageTemplate = "HTTP {RequestMethod} {RequestPath} → {StatusCode} за {Elapsed:0} мс";
            o.GetLevel = (http, _, error) => Level(http, error);
            o.EnrichDiagnosticContext = (diagnostics, http) =>
            {
                diagnostics.Set("ClientIp", http.Connection.RemoteIpAddress?.ToString());
                diagnostics.Set("UserAgent", http.Request.Headers.UserAgent.ToString());
            };
        });
        return app;
    }

    /// <summary>Эндпоинт метрик; вызывается после маршрутизации, рядом с MapHealthChecks.</summary>
    public static WebApplication MapGameBoxMetrics(this WebApplication app)
    {
        var options = app.Configuration.GetSection(ObservabilityOptions.Section).Get<ObservabilityOptions>() ?? new ObservabilityOptions();
        if (options.MetricsEnabled) app.MapPrometheusScrapingEndpoint(options.MetricsPath);
        return app;
    }

    internal static LogEventLevel Level(HttpContext http, Exception? error)
    {
        var status = http.Response.StatusCode;
        if (error is not null || status >= 500) return LogEventLevel.Error;
        if (status >= 400) return LogEventLevel.Warning;
        var path = http.Request.Path;
        // частые служебные запросы не засоряют журнал
        return path.StartsWithSegments("/health") || path.StartsWithSegments("/metrics") ? LogEventLevel.Verbose : LogEventLevel.Information;
    }
}
