using GameBox.Server.Features.Matches.Repositories;
using GameBox.Server.Features.Matches.Services;

namespace GameBox.Server.Features.Matches;

public static class MatchesFeature
{
    public static IServiceCollection AddMatchesFeature(this IServiceCollection services)
    {
        services.AddScoped<IMatchRepository, MatchRepository>();
        services.AddScoped<IMatchService, MatchService>();
        services.AddSingleton<MatchRecorder>();
        services.AddHostedService(sp => sp.GetRequiredService<MatchRecorder>());
        return services;
    }
}
