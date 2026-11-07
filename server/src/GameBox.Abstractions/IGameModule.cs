namespace GameBox.Abstractions;

/// <summary>
/// Игровой модуль: доверенный код, подключённый в процесс GameBoxServer.
/// С платформой общается только через <see cref="IRoomContext"/>; внутренностей платформы не видит.
/// Интерфейс намеренно сериализуемый (входы и выходы — данные), чтобы позже его можно было сделать сетевым.
/// </summary>
public interface IGameModule
{
    GameModuleInfo Info { get; }

    /// <summary>Создать игровую комнату (матч) для режима <paramref name="options"/>.Mode.</summary>
    IGameRoom CreateRoom(RoomOptions options, IRoomContext context);

    /// <summary>Повторный прогон лога ввода: серверная проверка результата (соло).</summary>
    VerifyResult Verify(VerifyRequest request);
}

/// <summary>Параметры создания комнаты.</summary>
/// <param name="Seed">Seed симуляции; выбирает платформа (клиент на него не влияет).</param>
public sealed record RoomOptions(string RoomId, string Mode, uint Seed);
