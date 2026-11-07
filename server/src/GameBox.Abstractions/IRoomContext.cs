namespace GameBox.Abstractions;

/// <summary>Возможности платформы, доступные модулю внутри комнаты.</summary>
public interface IRoomContext
{
    string RoomId { get; }

    /// <summary>Отправить игровое сообщение всем игрокам комнаты.</summary>
    void Broadcast(string type, object payload);

    /// <summary>Отправить игровое сообщение одному месту.</summary>
    void Send(int seat, string type, object payload);

    /// <summary>Записать событие в структурированный лог платформы.</summary>
    void Log(string message, params object?[] args);
}
