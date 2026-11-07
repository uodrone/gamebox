namespace GameBox.Server.Features.Rooms.Runtime;

/// <summary>Состояние комнаты.</summary>
public enum RoomStatus
{
    /// <summary>Есть свободные места.</summary>
    Waiting,
    /// <summary>Места заняты, ждём готовности.</summary>
    Lobby,
    Countdown,
    Running,
    Finished,
    Closed,
}
