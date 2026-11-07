using System.Diagnostics.Metrics;
using GameBox.Server.Features.Rooms.Runtime;

namespace GameBox.Server.Shared.Observability;

/// <summary>
/// Метрики игрового сервера (ТЗ 13): комнаты, соединения и ошибки подключения, RTT игроков, длительность тика,
/// трафик WebSocket, проверка соло-результатов. Публикуются на /metrics в формате Prometheus.
/// </summary>
public sealed class GameBoxMetrics
{
    public const string MeterName = "GameBox.Server";

    private long _connections;
    private readonly Counter<long> _rejected;
    private readonly Counter<long> _dropped;
    private readonly Histogram<double> _rtt;
    private readonly Histogram<double> _tick;
    private readonly Counter<long> _bytes;
    private readonly Counter<long> _matches;
    private readonly Counter<long> _solo;
    private Func<IReadOnlyCollection<Room>> _rooms = () => [];

    public GameBoxMetrics(IMeterFactory meters)
    {
        var meter = meters.Create(MeterName);
        // наблюдаемые значения публикуются сразу с нулём, а не после первого события
        meter.CreateObservableGauge("gamebox.connections.active", () => Interlocked.Read(ref _connections), "{connection}", "Открытые игровые WebSocket-соединения");
        _rejected = meter.CreateCounter<long>("gamebox.connections.rejected", "{connection}", "Отклонённые подключения к /ws по причинам");
        _dropped = meter.CreateCounter<long>("gamebox.connections.dropped", "{connection}", "Соединения, закрытые сервером из-за ошибки или нарушения лимитов");
        _rtt = meter.CreateHistogram<double>("gamebox.client.rtt", "ms", "Задержка до игрока по heartbeat (сообщает клиент)",
            advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [10, 25, 50, 75, 100, 150, 200, 300, 500, 1000] });
        _tick = meter.CreateHistogram<double>("gamebox.room.tick.duration", "ms", "Время обработки одного шага цикла комнаты",
            advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [0.05, 0.1, 0.25, 0.5, 1, 2, 4, 8, 16] });
        _bytes = meter.CreateCounter<long>("gamebox.ws.bytes", "By", "Трафик игровых WebSocket-соединений");
        _matches = meter.CreateCounter<long>("gamebox.matches.finished", "{match}", "Завершённые сетевые матчи");
        _solo = meter.CreateCounter<long>("gamebox.solo.verifications", "{run}", "Проверки соло-результатов повтором лога");
        meter.CreateObservableGauge("gamebox.rooms.active", ObserveRooms, "{room}", "Активные комнаты по состоянию");
    }

    /// <summary>Источник комнат для замера; задаёт реестр комнат (метрики создаются раньше него).</summary>
    public void TrackRooms(Func<IReadOnlyCollection<Room>> rooms) => _rooms = rooms;

    public void ConnectionOpened() => Interlocked.Increment(ref _connections);

    public void ConnectionClosed() => Interlocked.Decrement(ref _connections);

    /// <summary>Причины: origin, ticket, room_gone, ip_limit, not_websocket.</summary>
    public void ConnectionRejected(string reason) => _rejected.Add(1, new KeyValuePair<string, object?>("reason", reason));

    /// <summary>Причины: message_too_big, rate_limited, slow_client, io_error.</summary>
    public void ConnectionDropped(string reason) => _dropped.Add(1, new KeyValuePair<string, object?>("reason", reason));

    /// <summary>RTT, измеренный клиентом; явный мусор (меньше нуля или больше 10 с) отбрасывается.</summary>
    public void ClientRtt(double ms)
    {
        if (ms is >= 0 and <= 10_000) _rtt.Record(ms);
    }

    public void TickDuration(string game, double ms) => _tick.Record(ms, new KeyValuePair<string, object?>("game", game));

    public void BytesSent(int bytes) => _bytes.Add(bytes, new KeyValuePair<string, object?>("direction", "out"));

    public void BytesReceived(int bytes) => _bytes.Add(bytes, new KeyValuePair<string, object?>("direction", "in"));

    public void MatchFinished(string game, string mode) =>
        _matches.Add(1, new KeyValuePair<string, object?>("game", game), new KeyValuePair<string, object?>("mode", mode));

    public void SoloVerified(string game, bool accepted) =>
        _solo.Add(1, new KeyValuePair<string, object?>("game", game), new KeyValuePair<string, object?>("accepted", accepted));

    /// <summary>По каждому состоянию — число комнат, включая нули (иначе пустой ряд пропадает из графиков).</summary>
    private IEnumerable<Measurement<int>> ObserveRooms()
    {
        var rooms = _rooms();
        return Enum.GetValues<RoomStatus>().Where(s => s != RoomStatus.Closed)
            .Select(s => new Measurement<int>(rooms.Count(r => r.Status == s), new KeyValuePair<string, object?>("status", s.ToString().ToLowerInvariant())));
    }
}
