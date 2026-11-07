namespace GameBox.Server.Shared.Security;

/// <summary>Игрок текущего запроса (из токена).</summary>
public interface ICurrentPlayer
{
    /// <summary>Игрок или null, если запрос анонимный.</summary>
    PlayerIdentity? Player { get; }

    /// <summary>Игрок; для эндпоинтов с <c>[Authorize]</c> всегда есть.</summary>
    PlayerIdentity Required { get; }
}
