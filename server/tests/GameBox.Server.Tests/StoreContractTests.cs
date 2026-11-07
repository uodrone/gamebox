using GameBox.Games.SnowCraft.Tests;
using GameBox.Server.Persistence;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace GameBox.Server.Tests;

/// <summary>Правила таблиц лидеров, одинаковые для любого хранилища.</summary>
public abstract class StoreContractTests
{
    protected abstract IGameBoxStore Store { get; }

    private static readonly DateTimeOffset T0 = new(2026, 11, 7, 12, 0, 0, TimeSpan.Zero);
    private readonly string _game = $"g{Guid.NewGuid():N}"[..12]; // своя «игра» на тест — тесты не мешают друг другу

    private SoloRecord Solo(string player, int score, int minutes) =>
        new(_game, "solo", "s1", player, $"Ник-{player}", 7, 1000, 2, score, [[1, 0, 0, 0, 900, 470], [30, 0, 2, 0, 0, 0]], T0.AddMinutes(minutes));

    private MatchRecord Match(int? winner, bool guest = false, string a = "a", string b = "b") =>
        new(Guid.NewGuid(), _game, "duel", "s1", "abcdefghjk", winner, [winner == 0 ? 2 : 1, winner == 1 ? 2 : 1], 9000, "2.0.0",
            [new MatchPlayer(0, a, $"Ник-{a}", false), new MatchPlayer(1, b, $"Ник-{b}", guest)], T0);

    [SkippableFact]
    public async Task Лучший_результат_сохраняется_а_худший_нет()
    {
        var first = await Store.SaveSoloAsync(Solo("p1", 50, 0), default);
        Assert.True(first.Improved);
        var worse = await Store.SaveSoloAsync(Solo("p1", 30, 1), default);
        Assert.False(worse.Improved);
        Assert.Equal(50, worse.Best);
        var better = await Store.SaveSoloAsync(Solo("p1", 70, 2), default);
        Assert.True(better.Improved);
        var page = await Store.GetLeaderboardAsync(new(_game, "solo", "s1", 10, "p1"), default);
        Assert.Equal(70, page.Me!.Value);
        Assert.Equal(1, page.Total);
    }

    [SkippableFact]
    public async Task При_равенстве_выше_тот_кто_набрал_раньше()
    {
        await Store.SaveSoloAsync(Solo("late", 40, 10), default);
        await Store.SaveSoloAsync(Solo("early", 40, 5), default);
        await Store.SaveSoloAsync(Solo("top", 90, 20), default);
        await Store.SaveSoloAsync(Solo("low", 10, 0), default);
        var page = await Store.GetLeaderboardAsync(new(_game, "solo", "s1", 3, "low"), default);
        Assert.Equal(["top", "early", "late"], page.Top.Select(r => r.PlayerId));
        Assert.Equal([1, 2, 3], page.Top.Select(r => r.Rank));
        Assert.Equal(4, page.Me!.Rank); // позиция текущего игрока вне топа
        Assert.Equal(4, page.Total);
    }

    [SkippableFact]
    public async Task Повтор_того_же_значения_не_сдвигает_дату()
    {
        await Store.SaveSoloAsync(Solo("x", 40, 0), default);
        await Store.SaveSoloAsync(Solo("y", 40, 5), default);
        await Store.SaveSoloAsync(Solo("x", 40, 10), default); // тот же счёт позже — x остаётся первым
        var page = await Store.GetLeaderboardAsync(new(_game, "solo", "s1", 10, null), default);
        Assert.Equal("x", page.Top[0].PlayerId);
        Assert.Null(page.Me);
    }

    [SkippableFact]
    public async Task Победы_в_дуэли_копятся_ничьи_и_матчи_с_гостями_не_считаются()
    {
        await Store.SaveMatchAsync(Match(0), default);
        await Store.SaveMatchAsync(Match(0), default);
        await Store.SaveMatchAsync(Match(1), default);
        await Store.SaveMatchAsync(Match(null), default);
        await Store.SaveMatchAsync(Match(0, guest: true), default);
        var page = await Store.GetLeaderboardAsync(new(_game, "duel", "s1", 10, "b"), default);
        Assert.Equal(2, page.Top.Single(r => r.PlayerId == "a").Value);
        Assert.Equal(1, page.Me!.Value);
        Assert.Equal(2, page.Me.Rank);
    }

    [SkippableFact]
    public async Task Повторная_запись_матча_идемпотентна()
    {
        var m = Match(0);
        await Store.SaveMatchAsync(m, default);
        await Store.SaveMatchAsync(m, default);
        var page = await Store.GetLeaderboardAsync(new(_game, "duel", "s1", 10, "a"), default);
        Assert.Equal(1, page.Me!.Value);
    }

    [SkippableFact]
    public async Task Сезоны_и_режимы_не_смешиваются()
    {
        await Store.SaveSoloAsync(Solo("p", 10, 0), default);
        Assert.Empty((await Store.GetLeaderboardAsync(new(_game, "solo", "s2", 10, null), default)).Top);
        Assert.Empty((await Store.GetLeaderboardAsync(new(_game, "duel", "s1", 10, null), default)).Top);
    }
}

public sealed class InMemoryStoreTests : StoreContractTests
{
    protected override IGameBoxStore Store { get; } = new InMemoryStore();
}

/// <summary>
/// Тот же контракт на настоящем PostgreSQL. Запускается, если задана переменная GAMEBOX_TEST_PG
/// (например: Host=localhost;Port=55432;Username=postgres;Password=test). Каждый прогон — в своей временной базе.
/// </summary>
public sealed class PostgresStoreTests : StoreContractTests, IClassFixture<PostgresStoreTests.Database>
{
    public sealed class Database : IDisposable
    {
        public string? ConnectionString { get; }
        private readonly string? _admin;
        private readonly string _name = $"gamebox_test_{Guid.NewGuid():N}";

        public Database()
        {
            _admin = Environment.GetEnvironmentVariable("GAMEBOX_TEST_PG");
            if (string.IsNullOrWhiteSpace(_admin)) return;
            ConnectionString = new NpgsqlConnectionStringBuilder(_admin) { Database = _name }.ConnectionString;
            DatabaseMigrator.Migrate(ConnectionString, NullLogger.Instance, createDatabase: true);
        }

        public void Dispose()
        {
            if (ConnectionString is null) return;
            NpgsqlConnection.ClearAllPools();
            using var conn = new NpgsqlConnection(new NpgsqlConnectionStringBuilder(_admin) { Database = "postgres" }.ConnectionString);
            conn.Open();
            using var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_name}\" WITH (FORCE)", conn);
            cmd.ExecuteNonQuery();
        }
    }

    private readonly IGameBoxStore? _store;

    private readonly Database _db;

    public PostgresStoreTests(Database db)
    {
        _db = db;
        if (db.ConnectionString is not null) _store = new PostgresStore(NpgsqlDataSource.Create(db.ConnectionString));
    }

    protected override IGameBoxStore Store
    {
        get
        {
            Skip.If(_db.ConnectionString is null, "GAMEBOX_TEST_PG не задана: тесты PostgreSQL пропущены");
            return _store!;
        }
    }
}

public sealed class InputLogCodecTests
{
    [Fact]
    public void Лог_из_векторов_восстанавливается_без_потерь_и_сжимается()
    {
        foreach (var v in VectorFile.All.Where(v => v.Log.Count > 0))
        {
            var rows = v.Log.Select(r => r.ToArray()).ToList();
            var packed = InputLogCodec.Encode(rows);
            var back = InputLogCodec.Decode(packed);
            Assert.Equal(rows.Count, back.Count);
            for (var i = 0; i < rows.Count; i++) Assert.Equal(rows[i], back[i]);
            var json = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(rows).Length;
            Assert.True(packed.Length * 4 < json, $"{v.Name}: {packed.Length} байт против {json} в JSON");
        }
    }

    [Fact]
    public void Повреждённые_данные_дают_понятную_ошибку()
    {
        Assert.ThrowsAny<Exception>(() => InputLogCodec.Decode([1, 2, 3]));
    }
}
