using GameBox.Server.Features.Privacy.Services;

namespace GameBox.Server.Features.Privacy;

public static class PrivacyFeature
{
    public static IServiceCollection AddPrivacyFeature(this IServiceCollection services)
    {
        services.AddScoped<IPlayerErasureService, PlayerErasureService>();
        return services;
    }
}
