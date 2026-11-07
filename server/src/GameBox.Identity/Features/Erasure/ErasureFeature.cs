using GameBox.Identity.Features.Erasure.Repositories;
using GameBox.Identity.Features.Erasure.Services;
using GameBox.Identity.Shared.Options;

namespace GameBox.Identity.Features.Erasure;

/// <summary>Удаление данных игрока в GameBox после удаления аккаунта: outbox в базе Identity и фоновая доставка.</summary>
public static class ErasureFeature
{
    public static IServiceCollection AddErasureFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IPendingErasureRepository, PendingErasureRepository>();
        services.AddScoped<IErasureQueue, ErasureQueue>();
        services.AddSingleton<ServiceTokenIssuer>();
        var baseUrl = configuration[$"{IdentityServiceOptions.Section}:{nameof(IdentityServiceOptions.GameBoxInternalUrl)}"];
        services.AddHttpClient<IGameBoxClient, GameBoxClient>(http =>
        {
            if (!string.IsNullOrEmpty(baseUrl)) http.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
            http.Timeout = TimeSpan.FromSeconds(10);
        });
        services.AddHostedService<ErasureDispatcher>();
        return services;
    }
}
