namespace GameBox.Identity.Features.Erasure.Services;

/// <summary>Служебные вызовы к GameBoxServer по внутренней сети.</summary>
public interface IGameBoxClient
{
    /// <summary>Стереть данные игрока. Успех — сервер подтвердил (в том числе повторно); неудача — повторить позже.</summary>
    Task<GameBoxCallResult> ErasePlayerAsync(string playerId, string serviceToken, CancellationToken ct);
}
