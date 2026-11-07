using System.Net.WebSockets;
using System.Threading.Channels;
using GameBox.Server.Shared.Observability;

namespace GameBox.Server.Features.Gateway.Services;

/// <summary>
/// Одно WebSocket-соединение. Отправка идёт через очередь и отдельную задачу-писателя,
/// поэтому цикл комнаты никогда не ждёт сеть. Медленный клиент (переполненная очередь) отключается.
/// </summary>
public sealed class ClientConnection(WebSocket socket, string ip, ILogger logger, GameBoxMetrics? metrics = null)
{
    private const int QueueLimit = 256;

    private readonly Channel<ReadOnlyMemory<byte>> _outbox = Channel.CreateBounded<ReadOnlyMemory<byte>>(
        new BoundedChannelOptions(QueueLimit) { SingleReader = true, FullMode = BoundedChannelFullMode.DropWrite });

    private readonly CancellationTokenSource _abort = new();
    private long _lastSeen = Environment.TickCount64;

    public Guid Id { get; } = Guid.NewGuid();
    public string Ip { get; } = ip;
    public WebSocket Socket { get; } = socket;
    public CancellationToken Aborted => _abort.Token;

    /// <summary>Сколько миллисекунд не было сообщений от клиента (heartbeat).</summary>
    public long SilentMs => Environment.TickCount64 - Interlocked.Read(ref _lastSeen);

    public void Touch() => Interlocked.Exchange(ref _lastSeen, Environment.TickCount64);

    public bool Send(ReadOnlyMemory<byte> message)
    {
        if (_abort.IsCancellationRequested) return false;
        if (_outbox.Writer.TryWrite(message)) return true;
        logger.LogWarning("Соединение {Id} ({Ip}) не успевает принимать сообщения, отключаем", Id, Ip);
        metrics?.ConnectionDropped("slow_client");
        Abort();
        return false;
    }

    public void Abort()
    {
        if (_abort.IsCancellationRequested) return;
        _outbox.Writer.TryComplete();
        _abort.Cancel();
    }

    public async Task RunWriterAsync(CancellationToken stopping)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(stopping, _abort.Token);
        try
        {
            await foreach (var message in _outbox.Reader.ReadAllAsync(linked.Token))
            {
                await Socket.SendAsync(message, WebSocketMessageType.Binary, endOfMessage: true, linked.Token);
                metrics?.BytesSent(message.Length);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception e) when (e is WebSocketException or IOException or ObjectDisposedException)
        {
            logger.LogDebug(e, "Запись в соединение {Id} прервана", Id);
        }
        finally
        {
            Abort();
        }
    }

    /// <summary>Закрыть соединение с кодом и причиной (без ожидания ответа дольше секунды).</summary>
    public async Task CloseAsync(WebSocketCloseStatus status, string reason)
    {
        Abort();
        if (Socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived)) return;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            await Socket.CloseOutputAsync(status, reason, timeout.Token);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException)
        {
        }
    }
}
