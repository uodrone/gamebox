using System.Net;
using System.Net.Http.Headers;

namespace GameBox.Identity.Features.Erasure.Services;

/// <summary>Типизированный HttpClient к GameBoxServer (адрес — Identity:GameBoxInternalUrl, таймаут 10 с).</summary>
public sealed class GameBoxClient(HttpClient http) : IGameBoxClient
{
    public async Task<GameBoxCallResult> ErasePlayerAsync(string playerId, string serviceToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"api/v1/players/{Uri.EscapeDataString(playerId)}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", serviceToken);
        try
        {
            using var response = await http.SendAsync(request, ct);
            return response.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.OK
                ? GameBoxCallResult.Success
                : GameBoxCallResult.Fail($"HTTP {(int)response.StatusCode}");
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return GameBoxCallResult.Fail(e.Message);
        }
    }
}
