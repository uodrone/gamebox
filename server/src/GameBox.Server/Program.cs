using GameBox.Server.Features.NickScores;
using System.Diagnostics;
using GameBox.Observability;
using GameBox.Server.Features.Auth;
using GameBox.Server.Features.Games;
using GameBox.Server.Features.Gateway;
using GameBox.Server.Features.Leaderboards;
using GameBox.Server.Features.Matches;
using GameBox.Server.Features.Matchmaking;
using GameBox.Server.Features.Privacy;
using GameBox.Server.Features.Results;
using GameBox.Server.Features.Rooms;
using GameBox.Server.Features.Rooms.Runtime;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Observability;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Persistence;
using GameBox.Server.Shared.Web;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.FileProviders;

// Healthcheck контейнера: в образе aspnet нет curl, поэтому проверку делает сам сервер (dotnet GameBox.Server.dll --healthcheck).
if (args.Contains("--healthcheck"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
    try
    {
        var url = Environment.GetEnvironmentVariable("HEALTHCHECK_URL") ?? "http://localhost:8080/health";
        return (await probe.GetAsync(url)).IsSuccessStatusCode ? 0 : 1;
    }
    catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);
builder.AddGameBoxObservability("gamebox", GameBoxMetrics.MeterName);

builder.Services.AddOptions<GameBoxOptions>()
    .Bind(builder.Configuration.GetSection(GameBoxOptions.Section))
    .Validate(o => o.TokenSecret.Length >= 32, "GameBox:TokenSecret: не меньше 32 символов")
    .ValidateOnStart();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<GameBoxMetrics>();

// Домены
builder.Services
    .AddGameBoxPersistence(builder.Configuration)
    .AddAuthFeature(builder.Configuration)
    .AddGamesFeature()
    .AddRoomsFeature()
    .AddMatchmakingFeature()
    .AddGatewayFeature()
    .AddLeaderboardsFeature()
    .AddResultsFeature()
    .AddMatchesFeature()
    .AddPrivacyFeature()
    .AddNickScoresFeature();

// Веб: контроллеры, проверка входных DTO, единый формат ошибок
builder.Services.AddControllers(o => o.Filters.Add<ValidationFilter>())
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ctx =>
    {
        var problem = new ValidationProblemDetails(ctx.ModelState) { Status = StatusCodes.Status400BadRequest, Detail = "Проверьте поля запроса" };
        problem.Extensions["code"] = ErrorCodes.ValidationFailed;
        return new BadRequestObjectResult(problem);
    });
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
    ctx.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? ctx.HttpContext.TraceIdentifier);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddOpenApi("v1");
builder.Services.AddGameBoxRateLimits();
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    // Реальный IP игрока приходит от прокси на VPS через туннель; доверяем только известным прокси (ТЗ 10).
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var proxy in builder.Configuration.GetSection("GameBox:TrustedProxies").Get<string[]>() ?? [])
    {
        if (System.Net.IPAddress.TryParse(proxy, out var ip)) o.KnownProxies.Add(ip);
    }
});
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
{
    var origins = builder.Configuration.GetSection("GameBox:AllowedOrigins").Get<string[]>() ?? [];
    p.WithOrigins(origins).AllowAnyHeader().WithMethods("GET", "POST", "DELETE").WithExposedHeaders(CorrelationId.Header);
}));
builder.Services.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(o => o.Limits.MaxRequestBodySize = 4 * 1024 * 1024);

var app = builder.Build();

await DatabaseMigrator.MigrateAsync(app.Services, app.Logger);
// метрики сервера игр публикуются с первой секунды (нулевые значения), а не после первого матча
app.Services.GetRequiredService<GameBoxMetrics>().TrackRooms(app.Services.GetRequiredService<RoomRegistry>().Snapshot);

app.UseForwardedHeaders();
app.UseGameBoxObservability();
app.UseExceptionHandler();
// статика Frontend в разработке: config.json и страницы игр на их собственных origin (*.localhost)
if (!string.IsNullOrEmpty(app.Configuration["GameBox:StaticRoot"])) app.UseMiddleware<DevFrontendMiddleware>();
app.UseMiddleware<EmbedPolicyMiddleware>();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15) });

// Статика Frontend — только для локальной разработки: в продакшене её раздаёт VPS/CDN, а не туннель (ТЗ 6, 10).
var staticRoot = app.Configuration["GameBox:StaticRoot"];
if (!string.IsNullOrEmpty(staticRoot))
{
    var full = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, staticRoot));
    if (Directory.Exists(full))
    {
        var files = new PhysicalFileProvider(full);
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
        app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
        app.Logger.LogInformation("Статика Frontend раздаётся из {Path}", full);
    }
    else
    {
        app.Logger.LogWarning("Каталог статики {Path} не найден: соберите frontend (npm run build в frontend/)", full);
    }
}

app.MapOpenApi();
app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "GameBox API v1"));
app.MapControllers();
app.MapGameBoxGateway();
app.MapHealthChecks("/health");
app.MapGameBoxMetrics();

await app.RunAsync();
return 0;

/// <summary>Точка входа (нужна тестам через WebApplicationFactory).</summary>
public partial class Program;
