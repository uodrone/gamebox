namespace GameBox.Abstractions;

/// <summary>Параметры создания комнаты.</summary>
/// <param name="Seed">Seed симуляции; выбирает платформа (клиент на него не влияет).</param>
public sealed record RoomOptions(string RoomId, string Mode, uint Seed);
