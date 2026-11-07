using Npgsql;
using NpgsqlTypes;

namespace GameBox.Server.Persistence;

/// <summary>Хранилище на PostgreSQL 15 (Npgsql). Каждая запись — одна транзакция; повторная запись матча безопасна.</summary>
public sealed class PostgresStore(NpgsqlDataSource db) : IGameBoxStore
{
    public async Task<SoloSaveResult> SaveSoloAsync(SoloRecord r, CancellationToken ct)
    {
        var logId = Guid.CreateVersion7();
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await UpsertPlayerAsync(conn, tx, r.PlayerId, r.Nick, ct);

        await using (var cmd = new NpgsqlCommand(
            """
            INSERT INTO input_logs (id, game, mode, player_id, seed, end_tick, game_version, entries, claimed_score, log, created_at)
            VALUES (@id, @game, @mode, @player, @seed, @end, @ver, @entries, @score, @log, @at)
            """, conn, tx))
        {
            cmd.Parameters.AddWithValue("id", logId);
            cmd.Parameters.AddWithValue("game", r.Game);
            cmd.Parameters.AddWithValue("mode", r.Mode);
            cmd.Parameters.AddWithValue("player", r.PlayerId);
            cmd.Parameters.AddWithValue("seed", (long)r.Seed);
            cmd.Parameters.AddWithValue("end", r.EndTick);
            cmd.Parameters.AddWithValue("ver", r.GameVersion);
            cmd.Parameters.AddWithValue("entries", r.Log.Count);
            cmd.Parameters.AddWithValue("score", r.Score);
            cmd.Parameters.AddWithValue("log", InputLogCodec.Encode(r.Log));
            cmd.Parameters.AddWithValue("at", r.AchievedAt);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        // Лучший результат игрока: обновляется только строго большим значением (при равенстве выше тот, кто раньше).
        bool improved;
        await using (var cmd = new NpgsqlCommand(
            """
            INSERT INTO leaderboard_entries (game, mode, season, player_id, value, achieved_at, log_id)
            VALUES (@game, @mode, @season, @player, @value, @at, @log)
            ON CONFLICT (game, mode, season, player_id) DO UPDATE
                SET value = EXCLUDED.value, achieved_at = EXCLUDED.achieved_at, log_id = EXCLUDED.log_id, match_id = NULL
                WHERE EXCLUDED.value > leaderboard_entries.value
            RETURNING value
            """, conn, tx))
        {
            cmd.Parameters.AddWithValue("game", r.Game);
            cmd.Parameters.AddWithValue("mode", r.Mode);
            cmd.Parameters.AddWithValue("season", r.Season);
            cmd.Parameters.AddWithValue("player", r.PlayerId);
            cmd.Parameters.AddWithValue("value", (long)r.Score);
            cmd.Parameters.AddWithValue("at", r.AchievedAt);
            cmd.Parameters.AddWithValue("log", logId);
            improved = await cmd.ExecuteScalarAsync(ct) is not null;
        }

        long best;
        await using (var cmd = new NpgsqlCommand(
            "SELECT value FROM leaderboard_entries WHERE game = @game AND mode = @mode AND season = @season AND player_id = @player",
            conn, tx))
        {
            cmd.Parameters.AddWithValue("game", r.Game);
            cmd.Parameters.AddWithValue("mode", r.Mode);
            cmd.Parameters.AddWithValue("season", r.Season);
            cmd.Parameters.AddWithValue("player", r.PlayerId);
            best = (long)(await cmd.ExecuteScalarAsync(ct))!;
        }

        await tx.CommitAsync(ct);
        return new SoloSaveResult(logId, improved, best);
    }

    public async Task SaveMatchAsync(MatchRecord r, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        await using var tx = await conn.BeginTransactionAsync(ct);

        await using (var cmd = new NpgsqlCommand(
            """
            INSERT INTO matches (id, game, mode, room_code, winner_seat, scores, duration_ticks, game_version, ranked, finished_at)
            VALUES (@id, @game, @mode, @room, @winner, @scores, @ticks, @ver, @ranked, @at)
            ON CONFLICT (id) DO NOTHING
            """, conn, tx))
        {
            cmd.Parameters.AddWithValue("id", r.Id);
            cmd.Parameters.AddWithValue("game", r.Game);
            cmd.Parameters.AddWithValue("mode", r.Mode);
            cmd.Parameters.AddWithValue("room", r.RoomCode);
            cmd.Parameters.Add(new NpgsqlParameter("winner", NpgsqlDbType.Smallint) { Value = r.WinnerSeat is { } w ? (short)w : DBNull.Value });
            cmd.Parameters.AddWithValue("scores", r.Scores.ToArray());
            cmd.Parameters.AddWithValue("ticks", r.DurationTicks);
            cmd.Parameters.AddWithValue("ver", r.GameVersion);
            cmd.Parameters.AddWithValue("ranked", r.Ranked);
            cmd.Parameters.AddWithValue("at", r.FinishedAt);
            if (await cmd.ExecuteNonQueryAsync(ct) == 0)
            {
                await tx.RollbackAsync(ct); // уже записан (повторная попытка)
                return;
            }
        }

        foreach (var p in r.Players)
        {
            await using var cmd = new NpgsqlCommand(
                "INSERT INTO match_players (match_id, seat, player_id, nick, is_guest) VALUES (@m, @seat, @player, @nick, @guest)", conn, tx);
            cmd.Parameters.AddWithValue("m", r.Id);
            cmd.Parameters.AddWithValue("seat", (short)p.Seat);
            cmd.Parameters.AddWithValue("player", p.PlayerId);
            cmd.Parameters.AddWithValue("nick", p.Nick);
            cmd.Parameters.AddWithValue("guest", p.IsGuest);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        // PvP-таблица: число побед; матчи с гостями и ничьи на таблицу не влияют.
        if (r.Ranked && r.WinnerSeat is { } seat && r.Players.FirstOrDefault(p => p.Seat == seat) is { } winner)
        {
            foreach (var p in r.Players) await UpsertPlayerAsync(conn, tx, p.PlayerId, p.Nick, ct);
            await using var cmd = new NpgsqlCommand(
                """
                INSERT INTO leaderboard_entries (game, mode, season, player_id, value, achieved_at, match_id)
                VALUES (@game, @mode, @season, @player, 1, @at, @m)
                ON CONFLICT (game, mode, season, player_id) DO UPDATE
                    SET value = leaderboard_entries.value + 1, achieved_at = EXCLUDED.achieved_at, match_id = EXCLUDED.match_id
                """, conn, tx);
            cmd.Parameters.AddWithValue("game", r.Game);
            cmd.Parameters.AddWithValue("mode", r.Mode);
            cmd.Parameters.AddWithValue("season", r.Season);
            cmd.Parameters.AddWithValue("player", winner.PlayerId);
            cmd.Parameters.AddWithValue("at", r.FinishedAt);
            cmd.Parameters.AddWithValue("m", r.Id);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        await tx.CommitAsync(ct);
    }

    public async Task<LeaderboardPage> GetLeaderboardAsync(LeaderboardQuery q, CancellationToken ct)
    {
        await using var conn = await db.OpenConnectionAsync(ct);
        var top = new List<LeaderboardRow>();
        await using (var cmd = new NpgsqlCommand(
            """
            SELECT row_number() OVER (ORDER BY e.value DESC, e.achieved_at ASC, e.player_id ASC) AS rank,
                   e.player_id, p.nick, e.value, e.achieved_at
            FROM leaderboard_entries e
            JOIN players p ON p.player_id = e.player_id
            WHERE e.game = @game AND e.mode = @mode AND e.season = @season
            ORDER BY e.value DESC, e.achieved_at ASC, e.player_id ASC
            LIMIT @limit
            """, conn))
        {
            AddScope(cmd, q);
            cmd.Parameters.AddWithValue("limit", q.Limit);
            await using var rd = await cmd.ExecuteReaderAsync(ct);
            while (await rd.ReadAsync(ct))
            {
                top.Add(new LeaderboardRow((int)rd.GetInt64(0), rd.GetString(1), rd.GetString(2), rd.GetInt64(3), rd.GetFieldValue<DateTimeOffset>(4)));
            }
        }

        int total;
        await using (var cmd = new NpgsqlCommand(
            "SELECT count(*) FROM leaderboard_entries WHERE game = @game AND mode = @mode AND season = @season", conn))
        {
            AddScope(cmd, q);
            total = (int)(long)(await cmd.ExecuteScalarAsync(ct))!;
        }

        LeaderboardRow? me = null;
        if (q.PlayerId is not null)
        {
            await using var cmd = new NpgsqlCommand(
                """
                SELECT 1 + (SELECT count(*) FROM leaderboard_entries o
                            WHERE o.game = e.game AND o.mode = e.mode AND o.season = e.season
                              AND (o.value > e.value
                                   OR (o.value = e.value AND (o.achieved_at < e.achieved_at
                                       OR (o.achieved_at = e.achieved_at AND o.player_id < e.player_id))))) AS rank,
                       p.nick, e.value, e.achieved_at
                FROM leaderboard_entries e
                JOIN players p ON p.player_id = e.player_id
                WHERE e.game = @game AND e.mode = @mode AND e.season = @season AND e.player_id = @player
                """, conn);
            AddScope(cmd, q);
            cmd.Parameters.AddWithValue("player", q.PlayerId);
            await using var rd = await cmd.ExecuteReaderAsync(ct);
            if (await rd.ReadAsync(ct))
            {
                me = new LeaderboardRow((int)rd.GetInt64(0), q.PlayerId, rd.GetString(1), rd.GetInt64(2), rd.GetFieldValue<DateTimeOffset>(3));
            }
        }

        return new LeaderboardPage(q.Game, q.Mode, q.Season, top, me, total);
    }

    private static void AddScope(NpgsqlCommand cmd, LeaderboardQuery q)
    {
        cmd.Parameters.AddWithValue("game", q.Game);
        cmd.Parameters.AddWithValue("mode", q.Mode);
        cmd.Parameters.AddWithValue("season", q.Season);
    }

    private static async Task UpsertPlayerAsync(NpgsqlConnection conn, NpgsqlTransaction tx, string playerId, string nick, CancellationToken ct)
    {
        await using var cmd = new NpgsqlCommand(
            """
            INSERT INTO players (player_id, nick) VALUES (@player, @nick)
            ON CONFLICT (player_id) DO UPDATE SET nick = EXCLUDED.nick, updated_at = now()
                WHERE players.nick IS DISTINCT FROM EXCLUDED.nick
            """, conn, tx);
        cmd.Parameters.AddWithValue("player", playerId);
        cmd.Parameters.AddWithValue("nick", nick);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
