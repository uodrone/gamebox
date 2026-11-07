using System.Text.Json;
using GameBox.Server.Features.Gateway.Services;

namespace GameBox.Server.Features.Rooms.Runtime;

/// <summary>Команды в очередь комнаты.</summary>
public abstract record RoomCommand
{
    public sealed record Attach(int Seat, ClientConnection Connection) : RoomCommand;
    public sealed record Detach(ClientConnection Connection) : RoomCommand;
    public sealed record Ready(int Seat, ClientConnection Connection, bool Value) : RoomCommand;
    public sealed record Input(int Seat, ClientConnection Connection, JsonElement Payload) : RoomCommand;
    public sealed record Leave(int Seat, ClientConnection Connection) : RoomCommand;
}
