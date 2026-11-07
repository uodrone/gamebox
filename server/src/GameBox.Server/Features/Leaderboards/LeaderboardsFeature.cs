using GameBox.Server.Features.Leaderboards.Repositories;
using GameBox.Server.Features.Leaderboards.Services;

namespace GameBox.Server.Features.Leaderboards;

public static class LeaderboardsFeature
{
    public static IServiceCollection AddLeaderboardsFeature(this IServiceCollection services)
    {
        services.AddScoped<ILeaderboardRepository, LeaderboardRepository>();
        services.AddScoped<IPlayerRepository, PlayerRepository>();
        services.AddScoped<ILeaderboardService, LeaderboardService>();
        return services;
    }
}
