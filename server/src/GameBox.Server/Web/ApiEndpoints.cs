using System.Text.Json.Serialization;
using GameBox.Abstractions;
using GameBox.Server.Auth;
using GameBox.Server.Gateway;
using GameBox.Server.Games;
using GameBox.Server.Matchmaking;
using GameBox.Server.Rooms;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Web;

/// <summary>HTTP API управления (ТЗ 7.2): гостевой вход, комнаты, очередь, проверка результатов.</summary>
public static class ApiEndpoints
{
    public const string JoinRateLimit = "join";
    public const string AuthRateLimit = "auth";

    public sealed record GuestRequest(string? Nick);
    public sealed record GuestResponse(string Token, string PlayerId, string Nick, DateTimeOffset ExpiresAt);
    public sealed record CreateRoomRequest(string Game, string Mode);
    public sealed record RoomTicketResponse(string Code, string Ticket, int Seat, DateTimeOffset ExpiresAt);
    public sealed record QuickMatchRequest(string Game, string Mode);
    public sealed record QuickMatchResponse(string Status, string? Code, string? Ticket, int Seat);
    public sealed record ErrorResponse(string Code, string Message);

    public sealed record SoloResultRequest(
        string Game,
        [property: JsonRequired] uint Seed,
        [property: JsonRequired] int EndTick,
        [property: JsonRequired] int[][] Log,
        [property: JsonRequired] int Score,
        [property: JsonRequired] int Version);

    public sealed record SoloResultResponse(bool Accepted, bool Stored, int Score, int Round, string? Reason);

    public static void MapGameBoxApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapPost("/auth/guest", (GuestRequest? body, PlayerAuth auth) =>
        {
            var (token, player, expires) = auth.IssueGuest(body?.Nick);
            return Results.Ok(new GuestResponse(token, player.PlayerId, player.Nick, expires));
        }).RequireRateLimiting(AuthRateLimit);

        api.MapGet("/games", (GameCatalog catalog) => catalog.All.Select(m => m.Info));

        api.MapPost("/rooms", (CreateRoomRequest body, HttpRequest req, PlayerAuth auth, GameCatalog catalog, RoomRegistry rooms,
            TicketService tickets, IOptions<GameBoxOptions> options, TimeProvider time) =>
        {
            if (auth.FromRequest(req) is not { } player) return Unauthorized();
            if (catalog.FindMode(body.Game, body.Mode) is not { } found) return Error(StatusCodes.Status404NotFound, "unknown_game", "Такой игры или режима нет");
            if (rooms.ActiveRoomsOf(player.PlayerId) >= options.Value.MaxRoomsPerPlayer)
            {
                return Error(StatusCodes.Status429TooManyRequests, Protocol.Errors.TooManyRooms, "Слишком много открытых комнат: завершите одну из них");
            }
            var room = rooms.Create(found.Module, found.Mode, player);
            var seat = room.Reserve(player);
            return Results.Ok(new RoomTicketResponse(room.Code, tickets.Issue(room.Code, seat.Seat, player), seat.Seat,
                room.CreatedAt.AddSeconds(options.Value.RoomTtlSeconds)));
        });

        api.MapPost("/rooms/{code}/join", (string code, HttpRequest req, PlayerAuth auth, RoomRegistry rooms, TicketService tickets,
            IOptions<GameBoxOptions> options) =>
        {
            if (auth.FromRequest(req) is not { } player) return Unauthorized();
            var room = RoomRegistry.LooksLikeCode(code) ? rooms.Find(code) : null;
            if (room is null) return Error(StatusCodes.Status404NotFound, Protocol.Errors.RoomNotFound, "Комната не найдена или срок приглашения истёк");
            var seat = room.Reserve(player);
            if (!seat.Success)
            {
                return seat.Error == Protocol.Errors.RoomFull
                    ? Error(StatusCodes.Status409Conflict, Protocol.Errors.RoomFull, "В комнате уже два игрока")
                    : Error(StatusCodes.Status410Gone, Protocol.Errors.RoomClosed, "Комната уже закрыта");
            }
            return Results.Ok(new RoomTicketResponse(room.Code, tickets.Issue(room.Code, seat.Seat, player), seat.Seat,
                room.CreatedAt.AddSeconds(options.Value.RoomTtlSeconds)));
        }).RequireRateLimiting(JoinRateLimit);

        api.MapPost("/match/quick", async (QuickMatchRequest body, HttpRequest req, PlayerAuth auth, QuickMatchQueue queue,
            IOptions<GameBoxOptions> options, CancellationToken ct) =>
        {
            if (auth.FromRequest(req) is not { } player) return Unauthorized();
            try
            {
                var r = await queue.EnqueueAsync(player, body.Game, body.Mode, TimeSpan.FromSeconds(options.Value.QuickMatchWaitSeconds), ct);
                var status = r.Ticket is not null ? "matched" : r.TimedOut ? "timeout" : "cancelled";
                return Results.Ok(new QuickMatchResponse(status, r.RoomCode, r.Ticket, r.Seat));
            }
            catch (ArgumentException)
            {
                return Error(StatusCodes.Status404NotFound, "unknown_game", "Такой игры или режима нет");
            }
        });

        api.MapDelete("/match/quick", (HttpRequest req, PlayerAuth auth, QuickMatchQueue queue) =>
            auth.FromRequest(req) is { } player ? Results.Ok(new { cancelled = queue.Cancel(player) }) : Unauthorized());

        api.MapPost("/results/solo", (SoloResultRequest body, HttpRequest req, PlayerAuth auth, GameCatalog catalog, ILoggerFactory loggers) =>
        {
            if (auth.FromRequest(req) is not { } player) return Unauthorized();
            if (catalog.Find(body.Game) is not { } module) return Error(StatusCodes.Status404NotFound, "unknown_game", "Такой игры нет");
            var result = module.Verify(new VerifyRequest("solo", body.Seed, body.EndTick, body.Log, body.Score, body.Version));
            loggers.CreateLogger("Results").LogInformation(
                "Проверка соло {Game}: игрок {Player}, заявлено {Claimed}, насчитано {Score}, принято {Accepted} ({Reason})",
                body.Game, player.PlayerId, body.Score, result.Score, result.Accepted, result.Reason);
            // Таблицы лидеров (этап 5): гостевые результаты не сохраняются; запись в БД — следующим шагом.
            var stored = false;
            var reason = result.Accepted && player.IsGuest ? "guest_not_stored" : result.Reason;
            return Results.Ok(new SoloResultResponse(result.Accepted, stored, result.Score, result.Round, reason));
        });

        app.MapGet("/healthz", (RoomRegistry rooms) => Results.Ok(new { status = "ok", rooms = rooms.Count }));
    }

    private static IResult Unauthorized() =>
        Error(StatusCodes.Status401Unauthorized, Protocol.Errors.Unauthorized, "Нужен токен игрока (гостевой вход: POST /api/auth/guest)");

    private static IResult Error(int status, string code, string message) =>
        Results.Json(new ErrorResponse(code, message), statusCode: status);
}
