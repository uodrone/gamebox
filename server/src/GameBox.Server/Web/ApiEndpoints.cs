using System.Text.Json.Serialization;
using GameBox.Abstractions;
using GameBox.Server.Auth;
using GameBox.Server.Gateway;
using GameBox.Server.Games;
using GameBox.Server.Leaderboards;
using GameBox.Server.Persistence;
using GameBox.Server.Matchmaking;
using GameBox.Server.Rooms;
using Microsoft.Extensions.Options;

namespace GameBox.Server.Web;

/// <summary>HTTP API управления (ТЗ 7.2): гостевой вход, комнаты, очередь, проверка результатов.</summary>
public static class ApiEndpoints
{
    public const string JoinRateLimit = "join";
    public const string AuthRateLimit = "auth";
    public const string ResultsRateLimit = "results";

    public sealed record GuestRequest(string? Nick);
    public sealed record GuestResponse(string Token, string PlayerId, string Nick, DateTimeOffset ExpiresAt, bool IsGuest = true);
    public sealed record LeaderboardRowResponse(int Rank, string Nick, long Value, DateTimeOffset AchievedAt, bool IsMe);
    public sealed record LeaderboardResponse(string Game, string Mode, string Season, int Total, LeaderboardRowResponse[] Top, LeaderboardRowResponse? Me);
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

    public sealed record SoloResultResponse(bool Accepted, bool Stored, bool Improved, int Score, int Round, long? Best, int? Rank, string? Reason);

    public static void MapGameBoxApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapPost("/auth/guest", (GuestRequest? body, PlayerAuth auth) =>
        {
            var (token, player, expires) = auth.IssueGuest(body?.Nick);
            return Results.Ok(new GuestResponse(token, player.PlayerId, player.Nick, expires));
        }).RequireRateLimiting(AuthRateLimit);

        api.MapGet("/auth/methods", (IOptions<GameBoxOptions> options, IHostEnvironment env) =>
            Results.Ok(new { guest = true, devAccount = DevAccountsEnabled(options.Value, env) }));

        // Тестовый вход «как аккаунт» до появления Identity (только Development + GameBox:DevAccounts).
        api.MapPost("/auth/dev-account", (GuestRequest? body, PlayerAuth auth, IOptions<GameBoxOptions> options, IHostEnvironment env) =>
        {
            if (!DevAccountsEnabled(options.Value, env)) return Results.NotFound();
            if (auth.IssueDevAccount(body?.Nick) is not { } issued) return Error(StatusCodes.Status400BadRequest, "bad_nick", "Недопустимый ник");
            return Results.Ok(new GuestResponse(issued.Token, issued.Player.PlayerId, issued.Player.Nick, issued.Expires, IsGuest: false));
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

        api.MapPost("/results/solo", async (SoloResultRequest body, HttpRequest req, PlayerAuth auth, SoloResultService results, CancellationToken ct) =>
        {
            if (auth.FromRequest(req) is not { } player) return Unauthorized();
            if (body.Log.Any(row => row is null)) return Error(StatusCodes.Status400BadRequest, "bad_log_entry", "Повреждённый лог ввода");
            var r = await results.SubmitAsync(player, body.Game, new VerifyRequest("solo", body.Seed, body.EndTick, body.Log, body.Score, body.Version), ct);
            return r is null
                ? Error(StatusCodes.Status404NotFound, "unknown_game", "Такой игры нет")
                : Results.Ok(new SoloResultResponse(r.Accepted, r.Stored, r.Improved, r.Score, r.Round, r.Best, r.Rank, r.Reason));
        }).RequireRateLimiting(ResultsRateLimit);

        api.MapGet("/leaderboards/{game}/{mode}", async (string game, string mode, int? limit, HttpRequest req, PlayerAuth auth,
            GameCatalog catalog, IGameBoxStore store, IOptions<GameBoxOptions> options, CancellationToken ct) =>
        {
            if (catalog.Find(game) is null || mode is not ("solo" or "duel")) return Error(StatusCodes.Status404NotFound, "unknown_game", "Такой таблицы нет");
            var me = auth.FromRequest(req);
            var page = await store.GetLeaderboardAsync(
                new LeaderboardQuery(game, mode, options.Value.Season, Math.Clamp(limit ?? 10, 1, 100), me is { IsGuest: false } ? me.PlayerId : null), ct);
            return Results.Ok(new LeaderboardResponse(
                page.Game, page.Mode, page.Season, page.Total,
                page.Top.Select(r => new LeaderboardRowResponse(r.Rank, r.Nick, r.Value, r.AchievedAt, r.PlayerId == me?.PlayerId)).ToArray(),
                page.Me is { } m ? new LeaderboardRowResponse(m.Rank, m.Nick, m.Value, m.AchievedAt, true) : null));
        });

        app.MapGet("/healthz", (RoomRegistry rooms) => Results.Ok(new { status = "ok", rooms = rooms.Count }));
    }

    private static bool DevAccountsEnabled(GameBoxOptions options, IHostEnvironment env) => options.DevAccounts && env.IsDevelopment();

    private static IResult Unauthorized() =>
        Error(StatusCodes.Status401Unauthorized, Protocol.Errors.Unauthorized, "Нужен токен игрока (гостевой вход: POST /api/auth/guest)");

    private static IResult Error(int status, string code, string message) =>
        Results.Json(new ErrorResponse(code, message), statusCode: status);
}
