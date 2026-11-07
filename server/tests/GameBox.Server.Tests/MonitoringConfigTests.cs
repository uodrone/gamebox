using System.Diagnostics.Metrics;
using System.Text.Json;
using System.Text.RegularExpressions;
using GameBox.Server.Shared.Observability;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace GameBox.Server.Tests;

/// <summary>
/// Панели Grafana и алерты Prometheus (deploy/monitoring) ссылаются только на метрики, которые сервер действительно публикует:
/// переименовали метрику — тест покажет, какая панель или алерт перестанет работать.
/// </summary>
public sealed partial class MonitoringConfigTests(MonitoringConfigTests.Factory factory) : IClassFixture<MonitoringConfigTests.Factory>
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

    private static string Monitoring(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !Directory.Exists(Path.Combine(dir.FullName, "deploy", "monitoring"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine([dir!.FullName, "deploy", "monitoring", .. parts]);
    }

    private static readonly string Dashboard = File.ReadAllText(Monitoring("grafana", "dashboards", "gamebox.json"));
    private static readonly string Rules = File.ReadAllText(Monitoring("prometheus", "rules", "gamebox.rules.yml"));

    /// <summary>Имена метрик в выражениях панелей и алертов.</summary>
    private static HashSet<string> Referenced() =>
        MetricName().Matches(Dashboard + "\n" + Rules).Select(m => m.Value).ToHashSet();

    /// <summary>Имена в формате Prometheus для инструментов GameBoxMetrics (часть счётчиков появляется только после первого события).</summary>
    private static HashSet<string> GameBoxInstruments()
    {
        var names = new HashSet<string>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, _) =>
        {
            if (instrument.Meter.Name != GameBoxMetrics.MeterName) return;
            var name = instrument.Name.Replace('.', '_');
            var unit = instrument.Unit switch
            {
                "ms" => "_milliseconds",
                "By" when !name.EndsWith("_bytes", StringComparison.Ordinal) => "_bytes",
                _ => "",
            };
            name += unit;
            var type = instrument.GetType().GetGenericTypeDefinition();
            if (type == typeof(Counter<>)) names.Add(name + "_total");
            else if (type == typeof(Histogram<>)) names.UnionWith([name + "_bucket", name + "_sum", name + "_count"]);
            else names.Add(name);
        };
        listener.Start();
        using var services = new ServiceCollection().AddMetrics().BuildServiceProvider();
        _ = new GameBoxMetrics(services.GetRequiredService<IMeterFactory>());
        return names;
    }

    [Fact]
    public void Метрики_GameBox_в_панелях_и_алертах_существуют()
    {
        var known = GameBoxInstruments();
        Assert.Contains("gamebox_connections_dropped_total", known);
        Assert.True(Referenced().Count(n => n.StartsWith("gamebox_", StringComparison.Ordinal)) >= 8, "панели должны опираться на метрики сервера игр");
        var missing = Referenced().Where(n => n.StartsWith("gamebox_", StringComparison.Ordinal) && !known.Contains(n)).ToList();
        Assert.True(missing.Count == 0, $"Нет таких метрик: {string.Join(", ", missing)}");
    }

    [Fact]
    public async Task Метрики_ASP_NET_и_NET_в_панелях_и_алертах_публикуются()
    {
        var http = factory.CreateClient();
        await http.GetAsync("/api/v1/games");
        var exposed = MetricName().Matches(await http.GetStringAsync("/metrics")).Select(m => m.Value).ToHashSet();
        var missing = Referenced().Where(n => !n.StartsWith("gamebox_", StringComparison.Ordinal) && !exposed.Contains(n)).ToList();
        Assert.True(missing.Count == 0, $"Сервер не публикует: {string.Join(", ", missing)}");
    }

    [Fact]
    public void Дашборд_использует_источник_Prometheus_и_уникальные_панели()
    {
        using var doc = JsonDocument.Parse(Dashboard);
        var panels = doc.RootElement.GetProperty("panels").EnumerateArray().ToList();
        Assert.Equal(panels.Count, panels.Select(p => p.GetProperty("id").GetInt32()).Distinct().Count());
        foreach (var p in panels.Where(p => p.GetProperty("type").GetString() != "row"))
        {
            Assert.Equal("prometheus", p.GetProperty("datasource").GetProperty("uid").GetString());
            Assert.NotEmpty(p.GetProperty("targets").EnumerateArray().Select(t => t.GetProperty("expr").GetString()));
        }
        Assert.Contains("uid: prometheus", File.ReadAllText(Monitoring("grafana", "provisioning", "datasources", "prometheus.yml")));
    }

    [GeneratedRegex(@"\b(?:gamebox|http_server|dotnet|kestrel|aspnetcore)_[a-z0-9_]+")]
    private static partial Regex MetricName();
}
