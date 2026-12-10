using System.Text.Json.Nodes;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Security;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Tests;

public sealed class AuthTests
{
    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = start;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static (JwtSigner Signer, ManualTime Time) Create()
    {
        var time = new ManualTime(new DateTimeOffset(2026, 11, 7, 12, 0, 0, TimeSpan.Zero));
        var options = Options.Create(new GameBoxOptions { TokenSecret = new string('k', 40) });
        return (new JwtSigner(options, time), time);
    }

    [Fact]
    public void Токен_проверяется_и_возвращает_claims()
    {
        var (signer, _) = Create();
        var token = signer.Issue(new JsonObject { ["sub"] = "guest:1", ["name"] = "Ёж" }, "gamebox", TimeSpan.FromMinutes(15));
        Assert.True(signer.TryValidate(token, "gamebox", out var claims));
        Assert.Equal("guest:1", claims["sub"]!.GetValue<string>());
    }

    [Fact]
    public void Подделка_чужая_аудитория_и_истёкший_срок_отклоняются()
    {
        var (signer, time) = Create();
        var token = signer.Issue(new JsonObject { ["sub"] = "a" }, "gamebox", TimeSpan.FromMinutes(15));
        var parts = token.Split('.');
        var tampered = $"{parts[0]}.{parts[1]}x.{parts[2]}";
        Assert.False(signer.TryValidate(tampered, "gamebox", out _));
        Assert.False(signer.TryValidate(token, "gamebox-ticket", out _));
        Assert.False(signer.TryValidate("garbage", "gamebox", out _));
        time.Now = time.Now.AddMinutes(16);
        Assert.False(signer.TryValidate(token, "gamebox", out _));
    }

    [Fact]
    public void Истёкший_токен_годится_для_продления_только_в_пределах_запаса()
    {
        var (signer, time) = Create();
        var token = signer.Issue(new JsonObject { ["sub"] = "guest:1", ["name"] = "Ёж" }, "gamebox", TimeSpan.FromMinutes(15));
        time.Now = time.Now.AddDays(10);
        Assert.False(signer.TryValidate(token, "gamebox", out _));
        Assert.True(signer.TryValidate(token, "gamebox", out _, TimeSpan.FromDays(30)));
        time.Now = time.Now.AddDays(25);
        Assert.False(signer.TryValidate(token, "gamebox", out _, TimeSpan.FromDays(30)));
    }

    [Fact]
    public void Короткий_секрет_не_принимается()
    {
        Assert.Throws<InvalidOperationException>(() =>
            new JwtSigner(Options.Create(new GameBoxOptions { TokenSecret = "short" }), TimeProvider.System));
    }

    [Theory]
    [InlineData("Снежок", "Снежок")]
    [InlineData("  Лыжник   2000 ", "Лыжник 2000")]
    [InlineData("x", null)]
    [InlineData("<script>", null)]
    [InlineData("СуКа", null)]
    [InlineData("admin", null)]
    [InlineData("xyй", null)]
    [InlineData("Х.У.Й", null)]
    [InlineData("хууууй", null)]
    [InlineData("п1зда", null)]
    [InlineData("ПиДоР 2000", null)]
    [InlineData("f.u.c.k", null)]
    [InlineData("suka", null)]
    [InlineData("Директум", null)]
    [InlineData("Directum Team", null)]
    [InlineData("Барсук", "Барсук")]
    [InlineData("Команда А", "Команда А")]
    [InlineData("Modern", "Modern")]
    [InlineData("Superman", "Superman")]
    [InlineData("Хулиган", "Хулиган")]
    public void Ники_фильтруются(string input, string? expected)
    {
        Assert.Equal(expected, new NickFilter().Clean(input));
    }

    [Fact]
    public void Дополнительные_слова_из_настроек_тоже_запрещены()
    {
        var f = new NickFilter(["Конкурент"]);
        Assert.Null(f.Clean("Конкурент-1"));
        Assert.Null(f.Clean("k0нкурент"));
        Assert.Equal("Снежок", f.Clean("Снежок"));
    }

    [Fact]
    public void Сгенерированный_ник_проходит_фильтр()
    {
        var f = new NickFilter();
        for (var i = 0; i < 50; i++) Assert.NotNull(f.Clean(f.Generate()));
    }
}
