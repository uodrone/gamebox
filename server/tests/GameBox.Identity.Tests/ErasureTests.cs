using GameBox.Identity.Features.Accounts.Dtos;
using GameBox.Identity.Features.Accounts.Entities;
using GameBox.Identity.Features.Accounts.Services;
using GameBox.Identity.Features.Erasure.Entities;
using GameBox.Identity.Features.Erasure.Repositories;
using GameBox.Identity.Features.Erasure.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using OpenIddict.Server;

namespace GameBox.Identity.Tests;

/// <summary>Удаление аккаунта → задание на стирание данных в GameBox (outbox) → доставка с повторами.</summary>
public sealed class ErasureTests(IdentityFactory factory) : IClassFixture<IdentityFactory>
{
    private const string Password = "Snow!Ball2026";

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        return await action(scope.ServiceProvider);
    }

    private Task<string> CreateAndDeleteAccountAsync() =>
        InScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var email = $"gone-{Guid.NewGuid():N}@example.test";
            var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, Nick = "Уходящий", CreatedAt = DateTimeOffset.UtcNow };
            Assert.True((await users.CreateAsync(user, Password)).Succeeded);
            var principal = await sp.GetRequiredService<SignInManager<ApplicationUser>>().CreateUserPrincipalAsync(user);
            var deleted = await sp.GetRequiredService<IAccountService>().DeleteAsync(principal, new DeleteAccountRequest { Confirmation = Password }, default);
            Assert.True(deleted.Succeeded);
            return user.Id;
        });

    private Task<IReadOnlyList<PendingErasure>> ErasuresOfAsync(string playerId) =>
        InScopeAsync(sp => sp.GetRequiredService<IPendingErasureRepository>().GetOfPlayerAsync(playerId, default));

    private Task<int> DeliverAsync() => InScopeAsync(sp => ErasureDispatcher.DeliverDueAsync(sp, default));

    [Fact]
    public async Task Удаление_аккаунта_ставит_задание_в_той_же_транзакции()
    {
        var id = await CreateAndDeleteAccountAsync();
        Assert.Null(await InScopeAsync(sp => sp.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(id)));
        var pending = Assert.Single(await ErasuresOfAsync(id));
        Assert.Null(pending.DeliveredAt);
        Assert.Equal(0, pending.Attempts);
    }

    [Fact]
    public async Task Неверное_подтверждение_не_удаляет_и_не_ставит_задание()
    {
        var id = await InScopeAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var email = $"stay-{Guid.NewGuid():N}@example.test";
            var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, Nick = "Остаюсь", CreatedAt = DateTimeOffset.UtcNow };
            await users.CreateAsync(user, Password);
            var principal = await sp.GetRequiredService<SignInManager<ApplicationUser>>().CreateUserPrincipalAsync(user);
            Assert.False((await sp.GetRequiredService<IAccountService>().DeleteAsync(principal, new DeleteAccountRequest { Confirmation = "Wrong!Pass1" }, default)).Succeeded);
            return user.Id;
        });
        Assert.Empty(await ErasuresOfAsync(id));
    }

    [Fact]
    public async Task Задание_повторяется_пока_GameBox_не_подтвердит()
    {
        var id = await CreateAndDeleteAccountAsync();
        factory.GameBox.Available = false; // тесты одного класса идут последовательно
        try
        {
            await DeliverAsync();
            var failed = Assert.Single(await ErasuresOfAsync(id));
            Assert.Null(failed.DeliveredAt);
            Assert.Equal(1, failed.Attempts);
            Assert.Equal("HTTP 503", failed.LastError);
            Assert.True(failed.NextAttemptAt > DateTimeOffset.UtcNow.AddSeconds(5)); // пауза перед повтором

            await DeliverAsync(); // срок повтора ещё не наступил — задание не трогаем
            Assert.Equal(1, Assert.Single(await ErasuresOfAsync(id)).Attempts);
        }
        finally
        {
            factory.GameBox.Available = true;
        }
    }

    [Fact]
    public async Task Доставленное_задание_больше_не_отправляется()
    {
        var id = await CreateAndDeleteAccountAsync();
        await DeliverAsync();
        var done = Assert.Single(await ErasuresOfAsync(id));
        Assert.NotNull(done.DeliveredAt);
        Assert.Contains(factory.GameBox.Calls, c => c.PlayerId == id);
        var calls = factory.GameBox.Calls.Count(c => c.PlayerId == id);
        await DeliverAsync();
        Assert.Equal(calls, factory.GameBox.Calls.Count(c => c.PlayerId == id));
    }

    [Fact]
    public void Пауза_повтора_растёт_до_часа()
    {
        var now = DateTimeOffset.UtcNow;
        var erasure = new PendingErasure("p", now);
        var delays = new List<TimeSpan>();
        for (var i = 0; i < 12; i++)
        {
            erasure.MarkFailed("x", now);
            delays.Add(erasure.NextAttemptAt - now);
        }
        Assert.Equal(TimeSpan.FromSeconds(10), delays[0]);
        Assert.Equal(TimeSpan.FromSeconds(20), delays[1]);
        Assert.Equal(TimeSpan.FromHours(1), delays[^1]);
    }

    [Fact]
    public async Task Сервисный_токен_подписан_ключом_Identity_и_не_является_игроком()
    {
        var token = factory.Services.GetRequiredService<ServiceTokenIssuer>().Issue();
        Assert.NotNull(token);
        var server = factory.Services.GetRequiredService<IOptionsMonitor<OpenIddictServerOptions>>().CurrentValue;
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(token, new TokenValidationParameters
        {
            ValidIssuer = "http://localhost/",
            ValidAudience = "gamebox",
            IssuerSigningKeys = server.SigningCredentials.Select(c => c.Key),
        });
        Assert.True(result.IsValid, result.Exception?.Message);
        Assert.Equal("service:identity", result.Claims["sub"]);
        Assert.Equal("service", result.Claims["player_type"]);
        var jwt = new JsonWebToken(token);
        Assert.InRange(jwt.ValidTo - jwt.ValidFrom, TimeSpan.FromMinutes(4), TimeSpan.FromMinutes(5));
    }
}
