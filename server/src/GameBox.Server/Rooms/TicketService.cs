using System.Text.Json.Nodes;
using GameBox.Server.Auth;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Rooms;

/// <summary>Билет на вход в комнату: короткоживущий подписанный токен с id комнаты, местом и игроком (ТЗ 7.2).</summary>
public sealed record Ticket(string RoomCode, int Seat, PlayerIdentity Player);

public sealed class TicketService(JwtSigner signer, IOptions<GameBoxOptions> options)
{
    public const string Audience = "gamebox-ticket";

    /// <summary>
    /// Билет живёт столько же, сколько неиспользованная комната: по нему же клиент переподключается
    /// после обрыва в течение grace-периода.
    /// </summary>
    public string Issue(string roomCode, int seat, PlayerIdentity player) =>
        signer.Issue(
            new JsonObject
            {
                ["room"] = roomCode,
                ["seat"] = seat,
                ["sub"] = player.PlayerId,
                ["name"] = player.Nick,
                ["typ"] = player.IsGuest ? "guest" : "account",
            },
            Audience,
            TimeSpan.FromSeconds(options.Value.RoomTtlSeconds + 3600));

    public Ticket? Validate(string? token)
    {
        if (!signer.TryValidate(token, Audience, out var claims)) return null;
        var player = PlayerIdentity.FromClaims(claims);
        var room = claims["room"]?.GetValue<string>();
        var seat = claims["seat"]?.GetValue<int>();
        if (player is null || room is null || seat is null) return null;
        return new Ticket(room, seat.Value, player);
    }
}
