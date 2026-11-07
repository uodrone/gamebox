using GameBox.Server.Features.Leaderboards.Dtos;
using GameBox.Server.Features.Leaderboards.Services;
using GameBox.Server.Features.Matches.Dtos;
using GameBox.Server.Features.Matches.Services;
using GameBox.Server.Features.Results.Entities;
using GameBox.Server.Features.Results.Repositories;
using GameBox.Server.Shared.Persistence;
using GameBox.Server.Shared.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GameBox.Server.Tests;

/// <summary>Правила таблиц лидеров, одинаковые для любой базы: проверяются через сервисы доменов, как в приложении.</summary>
public abstract class LeaderboardContractTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);
    private readonly string _game = "snowcraft";
    private readonly string _tag = Guid.NewGuid().ToString("N")[..8]; // свои игроки на тест — тесты не мешают друг другу

    protected abstract PersistenceHarness Harness { get; }

    private PlayerIdentity Account(string name) => new($"{_tag}-{name}", $"Ник-{name}", IsGuest: false);

    private Task<SoloScoreOutcome> SaveSoloAsync(string name, long score, int minutes) =>
        Harness.RunAsync(async sp =>
        {
            // как в SoloResultService: лог ввода и запись таблицы сохраняются одним Unit of Work (FK log_id)
            var log = new InputLog(Guid.NewGuid(), _game, "solo", Account(name).PlayerId, 7, 1000, 2, 1, (int)score, [1], T0);
            sp.GetRequiredService<IInputLogRepository>().Add(log);
            var outcome = await sp.GetRequiredService<ILeaderboardService>()
                .ApplySoloScoreAsync(_game, Account(name), score, T0.AddMinutes(minutes), log.Id, default);
            await sp.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            return outcome;
        });

    private Task<LeaderboardDto> ReadAsync(string mode, string? me, int limit = 100) =>
        Harness.RunAsync(sp => sp.GetRequiredService<ILeaderboardService>().GetAsync(_game, mode, limit, default),
            me is null ? null : Account(me));

    private MatchRecordDto Match(int? winner, bool guest = false, string a = "a", string b = "b") =>
        new(Guid.NewGuid(), _game, "duel", "abcdefghjk", winner, [winner == 0 ? 2 : 1, winner == 1 ? 2 : 1], 9000, "2.0.0",
            [new MatchPlayerDto(0, Account(a).PlayerId, $"Ник-{a}", false), new MatchPlayerDto(1, Account(b).PlayerId, $"Ник-{b}", guest)],
            T0);

    private Task RecordAsync(MatchRecordDto match) =>
        Harness.RunAsync(sp => sp.GetRequiredService<IMatchService>().RecordAsync(match, default));

    [SkippableFact]
    public async Task Удаление_аккаунта_стирает_записи_логи_и_обезличивает_матчи()
    {
        // связанные таблицы: запись → лог (FK log_id), запись → матч (FK match_id), места в матчах
        await SaveSoloAsync("erase", 1_000_500, 0);
        var match = Match(winner: 0, a: "erase", b: "rival");
        await RecordAsync(match);
        Assert.Contains((await ReadAsync("duel", null)).Top, r => r.Nick == "Ник-erase");

        var erased = await Harness.RunAsync(sp => sp.GetRequiredService<Features.Privacy.Services.IPlayerErasureService>().EraseAsync(Account("erase").PlayerId, default));
        Assert.Equal(2, erased.LeaderboardEntries);
        Assert.Equal(1, erased.InputLogs);
        Assert.Equal(1, erased.MatchSeats);

        Assert.DoesNotContain((await ReadAsync("solo", null)).Top, r => r.Nick == "Ник-erase");
        Assert.DoesNotContain((await ReadAsync("duel", null)).Top, r => r.Nick == "Ник-erase");
        var seats = await Harness.RunAsync(sp => sp.GetRequiredService<GameBoxDbContext>().MatchPlayers
            .Where(p => p.MatchId == match.Id).OrderBy(p => p.Seat).Select(p => p.PlayerId + "|" + p.Nick).ToListAsync());
        Assert.Equal([$"{Features.Matches.Entities.MatchPlayer.ErasedId}|{Features.Matches.Entities.MatchPlayer.ErasedNick}", $"{Account("rival").PlayerId}|Ник-rival"], seats);

        // после удаления новые победы и рекорды этого игрока не записываются, повторное стирание ничего не ломает
        Assert.False((await SaveSoloAsync("erase", 2_000_000, 5)).Improved);
        await RecordAsync(Match(winner: 0, a: "erase", b: "rival"));
        Assert.DoesNotContain((await ReadAsync("duel", null)).Top, r => r.Nick == "Ник-erase");
        var again = await Harness.RunAsync(sp => sp.GetRequiredService<Features.Privacy.Services.IPlayerErasureService>().EraseAsync(Account("erase").PlayerId, default));
        Assert.Equal(0, again.LeaderboardEntries);
    }

    [SkippableFact]
    public async Task Лучший_результат_сохраняется_а_худший_нет()
    {
        Assert.True((await SaveSoloAsync("p1", 50, 0)).Improved);
        var worse = await SaveSoloAsync("p1", 30, 1);
        Assert.False(worse.Improved);
        Assert.Equal(50, worse.Best);
        Assert.True((await SaveSoloAsync("p1", 70, 2)).Improved);
        var page = await ReadAsync("solo", "p1");
        Assert.Equal(70, page.Me!.Value);
        Assert.True(page.Me.IsMe);
    }

    [SkippableFact]
    public async Task При_равенстве_выше_тот_кто_набрал_раньше()
    {
        // значения заведомо больше, чем в других тестах этой базы, чтобы занять верх таблицы
        await SaveSoloAsync("late", 1_000_040, 10);
        await SaveSoloAsync("early", 1_000_040, 5);
        await SaveSoloAsync("top", 1_000_090, 20);
        await SaveSoloAsync("low", 1_000_010, 0);
        var page = await ReadAsync("solo", "low", limit: 3);
        Assert.Equal(["Ник-top", "Ник-early", "Ник-late"], page.Top.Select(r => r.Nick));
        Assert.Equal([1, 2, 3], page.Top.Select(r => r.Rank));
        Assert.Equal(4, page.Me!.Rank); // позиция текущего игрока вне топа
        Assert.Equal(1_000_010, page.Me.Value);
    }

    [SkippableFact]
    public async Task Повтор_того_же_значения_не_сдвигает_дату()
    {
        await SaveSoloAsync("x", 2_000_040, 0);
        await SaveSoloAsync("y", 2_000_040, 5);
        await SaveSoloAsync("x", 2_000_040, 10); // тот же счёт позже — x остаётся выше
        var page = await ReadAsync("solo", null, limit: 2);
        Assert.Equal(["Ник-x", "Ник-y"], page.Top.Select(r => r.Nick));
        Assert.Null(page.Me);
    }

    [SkippableFact]
    public async Task Победы_в_дуэли_копятся_ничьи_и_матчи_с_гостями_не_считаются()
    {
        await RecordAsync(Match(0));
        await RecordAsync(Match(0));
        await RecordAsync(Match(1));
        await RecordAsync(Match(null));
        await RecordAsync(Match(0, guest: true));
        var a = await ReadAsync("duel", "a");
        var b = await ReadAsync("duel", "b");
        Assert.Equal(2, a.Me!.Value);
        Assert.Equal(1, b.Me!.Value);
        Assert.True(b.Me.Rank > a.Me.Rank);
    }

    [SkippableFact]
    public async Task Повторная_запись_матча_идемпотентна()
    {
        var m = Match(0, a: "once");
        await RecordAsync(m);
        await RecordAsync(m);
        Assert.Equal(1, (await ReadAsync("duel", "once")).Me!.Value);
    }

    [SkippableFact]
    public async Task Режимы_не_смешиваются_и_гость_не_видит_позицию()
    {
        await SaveSoloAsync("solo-only", 5, 0);
        Assert.Null((await ReadAsync("duel", "solo-only")).Me);
        var guestView = await Harness.RunAsync(
            sp => sp.GetRequiredService<ILeaderboardService>().GetAsync(_game, "solo", 10, default),
            new PlayerIdentity($"{_tag}-solo-only", "Гость", IsGuest: true));
        Assert.Null(guestView.Me);
    }
}
