using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using GameBox.Observability;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GameBox.Server.Tests;

/// <summary>Наблюдаемость: correlation-id в ответах, метрики Prometheus с собственными счётчиками сервера.</summary>
public sealed class ObservabilityTests(ObservabilityTests.Factory factory) : IClassFixture<ObservabilityTests.Factory>
{
    public sealed class Factory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("GameBox:TokenSecret", "test-secret-0123456789-0123456789-abcdef");
            builder.UseSetting("GameBox:StaticRoot", "");
        }
    }

    [Fact]
    public async Task Correlation_id_из_запроса_возвращается_а_без_него_выдаётся_новый()
    {
        var http = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/games");
        request.Headers.Add(CorrelationId.Header, "req-123");
        var echoed = await http.SendAsync(request);
        Assert.Equal("req-123", echoed.Headers.GetValues(CorrelationId.Header).Single());

        var generated = await http.GetAsync("/api/v1/games");
        var id = generated.Headers.GetValues(CorrelationId.Header).Single();
        Assert.Equal(32, id.Length); // trace id

        // подделка строк лога через заголовок не проходит
        var forged = new HttpRequestMessage(HttpMethod.Get, "/api/v1/games");
        forged.Headers.TryAddWithoutValidation(CorrelationId.Header, "x\" fake=1");
        Assert.NotEqual("x\" fake=1", (await http.SendAsync(forged)).Headers.GetValues(CorrelationId.Header).Single());
    }

    [Fact]
    public async Task Метрики_публикуются_в_формате_Prometheus()
    {
        var http = factory.CreateClient();
        // создаём комнату и отправляем заведомо неверный соло-результат, чтобы счётчики получили значения
        var guest = await (await http.PostAsJsonAsync("/api/v1/guest-sessions", new { nick = (string?)null })).Content.ReadFromJsonAsync<JsonElement>();
        var create = new HttpRequestMessage(HttpMethod.Post, "/api/v1/rooms") { Content = JsonContent.Create(new { game = "snowcraft", mode = "duel" }) };
        create.Headers.Authorization = new("Bearer", guest.GetProperty("token").GetString());
        Assert.Equal(HttpStatusCode.Created, (await http.SendAsync(create)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await http.GetAsync("/ws")).StatusCode); // не WebSocket → отказ

        var metrics = await http.GetStringAsync("/metrics");
        Assert.Contains("gamebox_rooms_active", metrics);
        Assert.Contains("status=\"waiting\"", metrics);
        Assert.Contains("gamebox_connections_rejected", metrics);
        Assert.Contains("reason=\"not_websocket\"", metrics);
        Assert.Contains("http_server_request_duration", metrics); // метрики ASP.NET Core
    }

    [Fact]
    public async Task Метрики_сервера_игр_видны_сразу_после_старта()
    {
        // свежий сервер без единой комнаты и соединения: панели Grafana не должны быть пустыми
        await using var fresh = new Factory();
        var metrics = await fresh.CreateClient().GetStringAsync("/metrics");
        Assert.Contains("gamebox_rooms_active{", metrics);
        Assert.Contains("gamebox_connections_active{", metrics);
    }

    [Fact]
    public void Уровень_журнала_запросов_по_статусу()
    {
        var ok = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        ok.Request.Path = "/api/v1/games";
        Assert.Equal(Serilog.Events.LogEventLevel.Information, LevelOf(ok, 200));
        Assert.Equal(Serilog.Events.LogEventLevel.Warning, LevelOf(ok, 404));
        Assert.Equal(Serilog.Events.LogEventLevel.Error, LevelOf(ok, 500));
        var health = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        health.Request.Path = "/health";
        Assert.Equal(Serilog.Events.LogEventLevel.Verbose, LevelOf(health, 200));
    }

    private static Serilog.Events.LogEventLevel LevelOf(Microsoft.AspNetCore.Http.HttpContext http, int status)
    {
        http.Response.StatusCode = status;
        return ObservabilityExtensions.Level(http, null);
    }
}
