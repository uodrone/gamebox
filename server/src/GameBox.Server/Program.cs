using System.Threading.RateLimiting;
using GameBox.Abstractions;
using GameBox.Games.SnowCraft.Module;
using GameBox.Server;
using GameBox.Server.Auth;
using GameBox.Server.Gateway;
using GameBox.Server.Games;
using GameBox.Server.Leaderboards;
using GameBox.Server.Matchmaking;
using GameBox.Server.Persistence;
using GameBox.Server.Rooms;
using GameBox.Server.Web;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.FileProviders;
using Npgsql;

// Healthcheck контейнера: в образе aspnet нет curl, поэтому проверку делает сам сервер (dotnet GameBox.Server.dll --healthcheck).
if (args.Contains("--healthcheck"))
{
    using var probe = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
    try
    {
        var url = Environment.GetEnvironmentVariable("HEALTHCHECK_URL") ?? "http://localhost:8080/healthz";
        return (await probe.GetAsync(url)).IsSuccessStatusCode ? 0 : 1;
    }
    catch (HttpRequestException)
    {
        return 1;
    }
    catch (TaskCanceledException)
    {
        return 1;
    }
}

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOptions<GameBoxOptions>()
    .Bind(builder.Configuration.GetSection(GameBoxOptions.Section))
    .Validate(o => o.TokenSecret.Length >= 32, "GameBox:TokenSecret: не меньше 32 символов")
    .ValidateOnStart();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<JwtSigner>();
builder.Services.AddSingleton<NickFilter>();
builder.Services.AddSingleton<PlayerAuth>();
builder.Services.AddSingleton<TicketService>();
builder.Services.AddSingleton<RoomRegistry>();
builder.Services.AddSingleton<QuickMatchQueue>();
builder.Services.AddSingleton<OriginPolicy>();
builder.Services.AddSingleton<ConnectionLimiter>();
builder.Services.AddSingleton<WebSocketGateway>();
builder.Services.AddSingleton<GameCatalog>();

// Хранилище: PostgreSQL при заданной строке подключения, иначе — в памяти (разработка без БД, тесты).
var connectionString = builder.Configuration.GetConnectionString("GameBox");
if (!string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));
    builder.Services.AddSingleton<IGameBoxStore, PostgresStore>();
}
else
{
    builder.Services.AddSingleton<IGameBoxStore, InMemoryStore>();
}
builder.Services.AddSingleton<MatchRecorder>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<MatchRecorder>());
builder.Services.AddSingleton<SoloResultService>();

// Игровые модули: доверенные, в процессе сервера (ТЗ 7.1). Новая игра — ещё одна строка.
builder.Services.AddSingleton<IGameModule, SnowCraftModule>();

builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase);
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    // Реальный IP игрока приходит от прокси на VPS через туннель; доверяем только известным прокси (ТЗ 10).
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var proxy in builder.Configuration.GetSection("GameBox:TrustedProxies").Get<string[]>() ?? [])
    {
        if (System.Net.IPAddress.TryParse(proxy, out var ip)) o.KnownProxies.Add(ip);
    }
});
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(ApiEndpoints.JoinRateLimit, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy(ApiEndpoints.AuthRateLimit, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy(ApiEndpoints.ResultsRateLimit, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
{
    var origins = builder.Configuration.GetSection("GameBox:AllowedOrigins").Get<string[]>() ?? [];
    p.WithOrigins(origins).AllowAnyHeader().WithMethods("GET", "POST", "DELETE");
}));
builder.Services.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(o => o.Limits.MaxRequestBodySize = 4 * 1024 * 1024);

var app = builder.Build();

if (!string.IsNullOrWhiteSpace(connectionString))
{
    DatabaseMigrator.Migrate(connectionString, app.Logger, createDatabase: app.Environment.IsDevelopment());
}
else
{
    app.Logger.LogWarning("ConnectionStrings:GameBox не задана: таблицы лидеров и матчи хранятся в памяти до перезапуска");
}

app.UseForwardedHeaders();
app.UseMiddleware<EmbedPolicyMiddleware>();
app.UseCors();
app.UseRateLimiter();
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

app.MapGameBoxApi();
app.Map("/ws", (HttpContext http, WebSocketGateway gateway) => gateway.HandleAsync(http));

await app.RunAsync();
return 0;

/// <summary>Точка входа (нужна тестам через WebApplicationFactory).</summary>
public partial class Program;
