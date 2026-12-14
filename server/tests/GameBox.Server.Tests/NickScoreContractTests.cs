using GameBox.Abstractions;
using GameBox.Server.Features.NickScores.Dtos;
using GameBox.Server.Features.NickScores.Services;
using GameBox.Server.Shared.Errors;
using GameBox.Server.Shared.Replay;
using GameBox.Server.Shared.Security;
using Microsoft.Extensions.DependencyInjection;

namespace GameBox.Server.Tests;

/// <summary>
/// Правила рекордов по нику, одинаковые для любой базы. Повтор партии подменён: «сервер насчитал» ровно заявленный счёт,
/// чтобы проверять таблицу, а не симуляцию (её проверяют SoloVerifyTests и NickScoreFlowTests).
/// </summary>
public abstract class NickScoreContractTests
{
    private const string Game = "snowcraft";

    /// <summary>Свой сезон на каждый тест: тесты на общей базе PostgreSQL не видят записи друг друга.</summary>
    protected static string NewSeason() => $"t{Guid.NewGuid():N}"[..20];

    protected static void UseFakeReplay(IServiceCollection services) => services.AddScoped<ISoloReplayVerifier, AcceptClaimedScore>();

    protected abstract PersistenceHarness Harness { get; }

    /// <summary>Гость-браузер по умолчанию: все результаты теста — из одного браузера, если не указан другой.</summary>
    private static readonly PlayerIdentity Browser = new("guest:browser-a", "Гость", IsGuest: true);
    private static readonly PlayerIdentity OtherBrowser = new("guest:browser-b", "Гость", IsGuest: true);

    private Task<NickScoreResultDto> SubmitAsync(string nick, int score, PlayerIdentity? player = null) =>
        Harness.RunAsync(sp => sp.GetRequiredService<INickScoreService>()
            .SubmitAsync(new NickScoreRequest(nick, new SoloRun(Game, 7, 1000, [], score, 1)), default), player ?? Browser);

    private Task<NickBoardDto> BoardAsync() =>
        Harness.RunAsync(sp => sp.GetRequiredService<INickScoreService>().GetBoardAsync(Game, 100, default));

    private Task HideAsync(string nick) => Harness.RunAsync(sp => sp.GetRequiredService<INickScoreService>().HideAsync(Game, nick, default));

    private Task RestoreAsync(string nick) => Harness.RunAsync(sp => sp.GetRequiredService<INickScoreService>().RestoreAsync(Game, nick, default));

    [SkippableFact]
    public async Task Лучший_результат_ника_сохраняется_а_худший_нет()
    {
        var first = await SubmitAsync("Снежок", 50);
        Assert.True(first.Stored);
        Assert.True(first.Improved);
        Assert.Equal(1, first.Rank);

        var worse = await SubmitAsync("Снежок", 30);
        Assert.True(worse.Stored);
        Assert.False(worse.Improved);
        Assert.Equal(50, worse.Best);

        var better = await SubmitAsync("Снежок", 70);
        Assert.True(better.Improved);
        Assert.Equal(70, better.Best);

        var board = await BoardAsync();
        Assert.Equal(1, board.Total);
        Assert.Equal(70, board.Top.Single().Value);
    }

    [SkippableFact]
    public async Task Ник_закреплён_за_браузером_который_первым_записал_результат()
    {
        var mine = await SubmitAsync("Снегурочка", 40);
        Assert.True(mine.Stored);

        // другой браузер с тем же ником (в любом регистре) не может ни улучшить рекорд, ни перехватить ник
        var foreign = await SubmitAsync("СНЕГУРОЧКА", 90, OtherBrowser);
        Assert.True(foreign.Accepted);
        Assert.False(foreign.Stored);
        Assert.Equal(NickScoreService.NickTaken, foreign.Reason);

        var board = await BoardAsync();
        Assert.Equal(40, board.Top.Single().Value);

        // владелец продолжает улучшать свой рекорд
        var better = await SubmitAsync("Снегурочка", 60);
        Assert.True(better.Improved);
        Assert.Equal(60, better.Best);
    }

    [SkippableFact]
    public async Task Администратор_освобождает_ник_скрыв_и_вернув_его()
    {
        Assert.True((await SubmitAsync("Потерянный", 10)).Stored);
        await HideAsync("Потерянный");
        await RestoreAsync("Потерянный");

        // после возврата ник ничей: его закрепляет первый записавший, рекорд сохраняется
        var claimed = await SubmitAsync("Потерянный", 20, OtherBrowser);
        Assert.True(claimed.Stored);
        Assert.Equal(20, claimed.Best);
        Assert.Equal(NickScoreService.NickTaken, (await SubmitAsync("Потерянный", 30)).Reason);
    }

    [SkippableFact]
    public async Task Ник_сравнивается_без_учёта_регистра_и_ё()
    {
        await SubmitAsync("Ёлка", 10);
        var r = await SubmitAsync("  ЕЛКА ", 20);
        Assert.Equal("ЕЛКА", r.Nick);
        var board = await BoardAsync();
        Assert.Equal(1, board.Total);
        Assert.Equal("ЕЛКА", board.Top.Single().Nick);
    }

    [SkippableFact]
    public async Task При_равенстве_выше_тот_кто_набрал_раньше()
    {
        await SubmitAsync("Первый", 40);
        await Task.Delay(20);
        var second = await SubmitAsync("Второй", 40);
        Assert.Equal(2, second.Rank);
        var board = await BoardAsync();
        Assert.Equal(["Первый", "Второй"], board.Top.Select(r => r.Nick));
        Assert.Equal([1, 2], board.Top.Select(r => r.Rank));
    }

    [SkippableFact]
    public async Task Скрытый_ник_пропадает_из_таблицы_и_не_принимает_результаты()
    {
        await SubmitAsync("Хороший", 10);
        await SubmitAsync("Спорный", 20);
        await HideAsync("спорный");

        var board = await BoardAsync();
        Assert.Equal(["Хороший"], board.Top.Select(r => r.Nick));
        Assert.Equal(1, board.Total);

        var blocked = await SubmitAsync("Спорный", 99);
        Assert.True(blocked.Accepted);
        Assert.False(blocked.Stored);
        Assert.Equal(NickScoreService.NickBlocked, blocked.Reason);

        await RestoreAsync("Спорный");
        board = await BoardAsync();
        Assert.Equal(["Спорный", "Хороший"], board.Top.Select(r => r.Nick));
        Assert.Equal(20, board.Top[0].Value);
    }

    [SkippableFact]
    public async Task Ник_можно_запретить_заранее()
    {
        await HideAsync("Будущий");
        var hidden = await Harness.RunAsync(sp => sp.GetRequiredService<INickScoreService>().GetHiddenAsync(Game, default));
        Assert.Contains(hidden, h => h.Nick == "Будущий" && h.Value == 0);
        var r = await SubmitAsync("будущий", 15);
        Assert.Equal(NickScoreService.NickBlocked, r.Reason);
        Assert.Equal(0, (await BoardAsync()).Total);
    }

    [SkippableFact]
    public async Task Нулевой_результат_не_попадает_в_таблицу()
    {
        var r = await SubmitAsync("Новичок", 0);
        Assert.True(r.Stored);
        Assert.False(r.Improved);
        Assert.Null(r.Rank);
        Assert.Equal(0, (await BoardAsync()).Total);
    }

    [SkippableFact]
    public async Task Недопустимый_ник_отклоняется_до_повтора_партии()
    {
        var e = await Assert.ThrowsAsync<BusinessRuleException>(() => SubmitAsync("xyй", 10));
        Assert.Equal(NickScoreService.BadNick, e.Code);
    }

    [SkippableFact]
    public async Task Восстановить_неизвестный_ник_нельзя()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => RestoreAsync("Никого"));
    }

    /// <summary>«Сервер насчитал» заявленный счёт.</summary>
    private sealed class AcceptClaimedScore : ISoloReplayVerifier
    {
        public Task<VerifyResult> VerifyAsync(SoloRun run, CancellationToken ct) =>
            Task.FromResult(new VerifyResult(true, run.Score, 3, "lost", null));
    }
}
