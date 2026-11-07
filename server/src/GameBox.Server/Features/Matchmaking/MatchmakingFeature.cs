using FluentValidation;
using GameBox.Server.Features.Matchmaking.Dtos;
using GameBox.Server.Features.Matchmaking.Services;
using GameBox.Server.Features.Matchmaking.Validators;

namespace GameBox.Server.Features.Matchmaking;

public static class MatchmakingFeature
{
    public static IServiceCollection AddMatchmakingFeature(this IServiceCollection services)
    {
        services.AddSingleton<QuickMatchQueue>();
        services.AddScoped<IQuickMatchService, QuickMatchService>();
        services.AddSingleton<IValidator<QuickMatchRequest>, QuickMatchRequestValidator>();
        return services;
    }
}
