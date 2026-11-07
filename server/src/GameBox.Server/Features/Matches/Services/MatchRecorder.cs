using System.Threading.Channels;
using GameBox.Server.Features.Matches.Dtos;

namespace GameBox.Server.Features.Matches.Services;

/// <summary>
/// Запись итогов матчей в БД вне цикла комнаты (ТЗ 4: в тике нет обращений к БД, результаты пишутся после матча).
/// Очередь в памяти + несколько попыток; каждая запись — в своём scope (свой DbContext и Unit of Work).
/// </summary>
public sealed class MatchRecorder(IServiceScopeFactory scopes, ILogger<MatchRecorder> logger) : BackgroundService
{
    private const int MaxAttempts = 5;

    private readonly Channel<MatchRecordDto> _queue = Channel.CreateBounded<MatchRecordDto>(
        new BoundedChannelOptions(10_000) { SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest });

    public void Enqueue(MatchRecordDto record)
    {
        if (!_queue.Writer.TryWrite(record)) logger.LogError("Очередь записи матчей переполнена, матч {Id} потерян", record.Id);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var record in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IMatchService>().RecordAsync(record, stoppingToken);
                    logger.LogInformation("Матч {Id} ({Game}/{Mode}, комната {Room}) записан, рейтинговый: {Ranked}",
                        record.Id, record.Game, record.Mode, record.RoomCode, record.Ranked);
                    break;
                }
                catch (Exception e) when (e is not OperationCanceledException && attempt < MaxAttempts)
                {
                    logger.LogWarning(e, "Не удалось записать матч {Id}, попытка {Attempt}", record.Id, attempt);
                    await Task.Delay(TimeSpan.FromSeconds(attempt * 2), stoppingToken);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    logger.LogError(e, "Матч {Id} не записан после {Attempts} попыток", record.Id, MaxAttempts);
                    break;
                }
            }
        }
    }
}
