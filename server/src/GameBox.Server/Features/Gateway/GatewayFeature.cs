using GameBox.Server.Features.Gateway.Services;

namespace GameBox.Server.Features.Gateway;

/// <summary>Игровой трафик по WebSocket (не REST): /ws?ticket=…</summary>
public static class GatewayFeature
{
    public const string Path = "/ws";

    public static IServiceCollection AddGatewayFeature(this IServiceCollection services)
    {
        services.AddSingleton<OriginPolicy>();
        services.AddSingleton<ConnectionLimiter>();
        services.AddSingleton<WebSocketGateway>();
        return services;
    }

    public static IEndpointRouteBuilder MapGameBoxGateway(this IEndpointRouteBuilder app)
    {
        app.Map(Path, (HttpContext http, WebSocketGateway gateway) => gateway.HandleAsync(http));
        return app;
    }
}
