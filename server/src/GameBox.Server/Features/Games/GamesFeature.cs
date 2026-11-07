using GameBox.Abstractions;
using GameBox.Games.SnowCraft.Module;
using GameBox.Server.Features.Games.Services;

namespace GameBox.Server.Features.Games;

public static class GamesFeature
{
    public static IServiceCollection AddGamesFeature(this IServiceCollection services)
    {
        // Игровые модули: доверенные, в процессе сервера (ТЗ 7.1). Новая игра — ещё одна строка.
        services.AddSingleton<IGameModule, SnowCraftModule>();
        services.AddSingleton<GameCatalog>();
        return services;
    }
}
