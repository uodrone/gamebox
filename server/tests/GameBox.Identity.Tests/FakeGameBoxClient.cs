using System.Collections.Concurrent;
using GameBox.Identity.Features.Erasure.Services;

namespace GameBox.Identity.Tests;

/// <summary>Сервер игр в тестах: запоминает вызовы, отвечает успехом или ошибкой по флагу.</summary>
public sealed class FakeGameBoxClient : IGameBoxClient
{
    public ConcurrentQueue<(string PlayerId, string Token)> Calls { get; } = new();

    public bool Available { get; set; } = true;

    public Task<GameBoxCallResult> ErasePlayerAsync(string playerId, string serviceToken, CancellationToken ct)
    {
        Calls.Enqueue((playerId, serviceToken));
        return Task.FromResult(Available ? GameBoxCallResult.Success : GameBoxCallResult.Fail("HTTP 503"));
    }
}
