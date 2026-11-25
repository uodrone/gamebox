using GameBox.Server.Features.NickScores;
using GameBox.Server.Features.Games;
using GameBox.Server.Features.Leaderboards;
using GameBox.Server.Features.Matches.Repositories;
using GameBox.Server.Features.Matches.Services;
using GameBox.Server.Features.Privacy;
using GameBox.Server.Features.Results.Services;
using GameBox.Server.Shared.Observability;
using GameBox.Server.Features.Results.Repositories;
using GameBox.Server.Shared.Options;
using GameBox.Server.Shared.Persistence;
using GameBox.Server.Shared.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Tests;

/// <summary>
/// Контейнер зависимостей доменов таблиц и матчей поверх заданной базы (в памяти или PostgreSQL).
/// Каждый сценарий выполняется в своём scope — как HTTP-запрос или запись матча в фоне.
/// </summary>
public sealed class PersistenceHarness : IAsyncDisposable
{
    private readonly ServiceProvider _services;

    public PersistenceHarness(Action<DbContextOptionsBuilder> configureDb, string season = "s1", Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.SetMinimumLevel(LogLevel.Warning));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(Options.Create(new GameBoxOptions { Season = season, TokenSecret = new string('k', 40), NickScores = new() { Enabled = true } }));
        services.AddDbContext<GameBoxDbContext>(configureDb);
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<GameBoxDbContext>());
        services.AddScoped<TestCurrentPlayer>();
        services.AddScoped<ICurrentPlayer>(sp => sp.GetRequiredService<TestCurrentPlayer>());
        services.AddGamesFeature();
        services.AddLeaderboardsFeature();
        services.AddScoped<IMatchRepository, MatchRepository>();
        services.AddScoped<IMatchService, MatchService>();
        services.AddScoped<IInputLogRepository, InputLogRepository>();
        services.AddMetrics();
        services.AddSingleton<GameBoxMetrics>();
        services.AddScoped<ISoloReplayVerifier, SoloReplayVerifier>();
        services.AddScoped<ISoloResultService, SoloResultService>();
        services.AddPrivacyFeature();
        services.AddSingleton<NickFilter>();
        services.AddNickScoresFeature();
        configure?.Invoke(services);
        _services = services.BuildServiceProvider(validateScopes: true);
    }

    /// <summary>Выполнить сценарий в отдельном scope; currentPlayer — игрок «запроса».</summary>
    public async Task<T> RunAsync<T>(Func<IServiceProvider, Task<T>> scenario, PlayerIdentity? currentPlayer = null)
    {
        await using var scope = _services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TestCurrentPlayer>().Player = currentPlayer;
        return await scenario(scope.ServiceProvider);
    }

    public Task RunAsync(Func<IServiceProvider, Task> scenario, PlayerIdentity? currentPlayer = null) =>
        RunAsync(async sp =>
        {
            await scenario(sp);
            return true;
        }, currentPlayer);

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
