using FluentValidation;
using GameBox.Server.Features.NickScores.Controllers;
using GameBox.Server.Features.NickScores.Dtos;
using GameBox.Server.Features.NickScores.Repositories;
using GameBox.Server.Features.NickScores.Services;
using GameBox.Server.Features.NickScores.Validators;
using GameBox.Server.Shared.Replay;

namespace GameBox.Server.Features.NickScores;

/// <summary>Рекорды по нику для отдельной версии игры без аккаунтов. Включается настройкой GameBox:NickScores:Enabled.</summary>
public static class NickScoresFeature
{
    public static IServiceCollection AddNickScoresFeature(this IServiceCollection services)
    {
        services.AddScoped<ISoloReplayVerifier, SoloReplayVerifier>();
        services.AddScoped<INickScoreRepository, NickScoreRepository>();
        services.AddScoped<INickScoreService, NickScoreService>();
        services.AddScoped<NickAdminFilter>();
        services.AddSingleton<IValidator<NickScoreRequest>, NickScoreRequestValidator>();
        return services;
    }
}
