using GameBox.Identity.Features.Erasure.Repositories;
using GameBox.Identity.Shared.Options;
using GameBox.Identity.Shared.Persistence;
using Microsoft.Extensions.Options;

namespace GameBox.Identity.Features.Erasure.Services;

/// <summary>
/// Фоновая доставка заданий на стирание в GameBox. Задание остаётся в базе до подтверждения сервером игр,
/// поэтому перезапуск Identity или недоступность GameBox ничего не теряют.
/// </summary>
public sealed class ErasureDispatcher(
    IServiceScopeFactory scopes,
    IOptions<IdentityServiceOptions> options,
    ILogger<ErasureDispatcher> logger) : BackgroundService
{
    public const int BatchSize = 20;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (string.IsNullOrEmpty(options.Value.GameBoxInternalUrl))
        {
            logger.LogWarning("Identity:GameBoxInternalUrl не задан: задания на удаление данных копятся и не доставляются в GameBox");
            return;
        }
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.Value.ErasureIntervalSeconds)));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await DeliverDueAsync(scope.ServiceProvider, stoppingToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Сбой доставки заданий на удаление данных");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Один проход: доставить всё, чему пора. Возвращает число подтверждённых заданий.</summary>
    public static async Task<int> DeliverDueAsync(IServiceProvider services, CancellationToken ct)
    {
        var repository = services.GetRequiredService<IPendingErasureRepository>();
        var client = services.GetRequiredService<IGameBoxClient>();
        var tokens = services.GetRequiredService<ServiceTokenIssuer>();
        var time = services.GetRequiredService<TimeProvider>();
        var logger = services.GetRequiredService<ILogger<ErasureDispatcher>>();

        var due = await repository.GetDueForUpdateAsync(time.GetUtcNow(), BatchSize, ct);
        if (due.Count == 0) return 0;
        var token = tokens.Issue();
        var delivered = 0;
        foreach (var erasure in due)
        {
            var result = token is null ? GameBoxCallResult.Fail("нет ключа подписи или issuer") : await client.ErasePlayerAsync(erasure.PlayerId, token, ct);
            if (result.Succeeded)
            {
                erasure.MarkDelivered(time.GetUtcNow());
                delivered++;
                logger.LogInformation("Данные игрока {PlayerId} удалены в GameBox", erasure.PlayerId);
            }
            else
            {
                erasure.MarkFailed(result.Error ?? "ошибка", time.GetUtcNow());
                logger.LogWarning("Удаление данных игрока {PlayerId} в GameBox не удалось ({Error}), попытка {Attempt}, следующая в {Next:O}",
                    erasure.PlayerId, result.Error, erasure.Attempts, erasure.NextAttemptAt);
            }
        }
        await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync(ct);
        return delivered;
    }
}
