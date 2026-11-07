using GameBox.Identity.Features.Accounts;
using GameBox.Observability;
using GameBox.Identity.Features.Clients.Services;
using GameBox.Identity.Features.Email;
using GameBox.Identity.Features.Erasure;
using GameBox.Identity.Features.Tokens;
using GameBox.Identity.Shared.Options;
using GameBox.Identity.Shared.Persistence;
using GameBox.Identity.Shared.Web;
using System.Text.Encodings.Web;
using FluentValidation;
using System.Text.Unicode;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.WebEncoders;

// Healthcheck контейнера без curl в образе: dotnet GameBox.Identity.dll --healthcheck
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
builder.AddGameBoxObservability("identity");
builder.Services.Configure<IdentityServiceOptions>(builder.Configuration.GetSection(IdentityServiceOptions.Section));
builder.Services.AddSingleton(TimeProvider.System);

builder.Services
    .AddIdentityPersistence(builder.Configuration)
    .AddAccountsFeature(builder.Configuration)
    .AddEmailFeature(builder.Configuration)
    .AddTokensFeature(builder.Configuration, builder.Environment)
    .AddErasureFeature(builder.Configuration);

// проверку полей делает FluentValidation: без неявного [Required] (английские сообщения) и по одной ошибке на поле
builder.Services.AddRazorPages().AddMvcOptions(o => o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true);
ValidatorOptions.Global.DefaultRuleLevelCascadeMode = CascadeMode.Stop;
// кириллица в разметке как есть, а не HTML-сущностями (&#x41D;…)
builder.Services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));
// ключи cookie входа и кодов из писем переживают перезапуск контейнера (том /keys)
var dataProtectionPath = builder.Configuration["Identity:DataProtectionPath"];
if (!string.IsNullOrEmpty(dataProtectionPath))
{
    builder.Services.AddDataProtection().SetApplicationName("GameBox.Identity").PersistKeysToFileSystem(new DirectoryInfo(dataProtectionPath));
}
builder.Services.AddControllers();
builder.Services.AddAccountRateLimits();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
{
    // страницы платформы обменивают код и обновляют токены напрямую в /connect/token
    var origins = builder.Configuration.GetSection("Identity:AllowedOrigins").Get<string[]>() ?? [];
    p.WithOrigins(origins).WithMethods("POST").WithHeaders("content-type");
}));
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    foreach (var proxy in builder.Configuration.GetSection("Identity:TrustedProxies").Get<string[]>() ?? [])
    {
        if (System.Net.IPAddress.TryParse(proxy, out var ip)) o.KnownProxies.Add(ip);
    }
});

var app = builder.Build();

await PersistenceSetup.MigrateAsync(app.Services, app.Logger);
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<ClientRegistrar>().EnsureAsync(CancellationToken.None);
}

app.UseForwardedHeaders();
app.UseGameBoxObservability();
if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Error");
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseStaticFiles();
app.UseRouting();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapRazorPages();
app.MapHealthChecks("/health");
app.MapGameBoxMetrics();

await app.RunAsync();
return 0;

/// <summary>Точка входа (нужна тестам через WebApplicationFactory).</summary>
public partial class Program;
