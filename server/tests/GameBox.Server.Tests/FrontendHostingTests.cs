using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace GameBox.Server.Tests;

/// <summary>Статика в разработке: config.json и страница игры в корне собственного origin (ТЗ 6).</summary>
public sealed class FrontendHostingTests(FrontendHostingTests.Factory factory) : IClassFixture<FrontendHostingTests.Factory>
{
    public sealed class Factory : WebApplicationFactory<Program>
    {
        public string Root { get; } = Directory.CreateTempSubdirectory("gamebox-static-").FullName;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            Directory.CreateDirectory(Path.Combine(Root, "games", "snowcraft"));
            File.WriteAllText(Path.Combine(Root, "index.html"), "<title>Каталог</title>");
            File.WriteAllText(Path.Combine(Root, "games", "snowcraft", "index.html"), "<title>SnowCraft</title>");
            builder.UseEnvironment("Development");
            builder.UseSetting("GameBox:TokenSecret", "test-secret-0123456789-0123456789-abcdef");
            builder.UseSetting("GameBox:StaticRoot", Root);
            builder.UseSetting("GameBox:Frontend:Api", "http://localhost:5080");
            builder.UseSetting("GameBox:Frontend:Games:snowcraft", "http://snowcraft.localhost:5080/");
            builder.UseSetting("GameBox:EmbedSites:demo:0", "https://blog.example");
        }
    }

    private static HttpRequestMessage Get(string url, string host)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Host = host;
        return request;
    }

    [Fact]
    public async Task Config_json_сообщает_адреса_API_и_игр_любому_сайту()
    {
        var res = await factory.CreateClient().GetAsync("/config.json");
        Assert.Equal("*", res.Headers.GetValues("Access-Control-Allow-Origin").Single());
        var config = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("http://localhost:5080", config.GetProperty("api").GetString());
        Assert.Equal("http://snowcraft.localhost:5080/", config.GetProperty("games").GetProperty("snowcraft").GetString());
    }

    [Fact]
    public async Task Origin_игры_отдаёт_страницу_игры_а_платформа_каталог()
    {
        var http = factory.CreateClient();
        var game = await http.SendAsync(Get("/?site=demo", "snowcraft.localhost:5080"));
        Assert.Contains("SnowCraft", await game.Content.ReadAsStringAsync());
        Assert.Equal("frame-ancestors 'self' https://blog.example", game.Headers.GetValues("Content-Security-Policy").Single());

        var platform = await http.SendAsync(Get("/", "localhost:5080"));
        Assert.Contains("Каталог", await platform.Content.ReadAsStringAsync());
        Assert.False(platform.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task Origin_игры_принимается_для_API()
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/v1/guest-sessions");
        request.Headers.Add("Origin", "http://snowcraft.localhost:5080");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type");
        var res = await factory.CreateClient().SendAsync(request);
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal("http://snowcraft.localhost:5080", res.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }
}
