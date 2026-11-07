using GameBox.Server.Shared.Security;

namespace GameBox.Server.Tests;

/// <summary>Текущий игрок для тестов сервисов без HTTP.</summary>
public sealed class TestCurrentPlayer : ICurrentPlayer
{
    public PlayerIdentity? Player { get; set; }

    public PlayerIdentity Required => Player ?? throw new InvalidOperationException("Игрок не задан");
}
