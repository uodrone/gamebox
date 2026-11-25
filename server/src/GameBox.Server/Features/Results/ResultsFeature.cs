using FluentValidation;
using GameBox.Server.Features.Results.Dtos;
using GameBox.Server.Features.Results.Repositories;
using GameBox.Server.Features.Results.Services;
using GameBox.Server.Features.Results.Validators;

namespace GameBox.Server.Features.Results;

public static class ResultsFeature
{
    public static IServiceCollection AddResultsFeature(this IServiceCollection services)
    {
        services.AddScoped<IInputLogRepository, InputLogRepository>();
        services.AddScoped<ISoloReplayVerifier, SoloReplayVerifier>();
        services.AddScoped<ISoloResultService, SoloResultService>();
        services.AddSingleton<IValidator<SoloResultRequest>, SoloResultRequestValidator>();
        return services;
    }
}
