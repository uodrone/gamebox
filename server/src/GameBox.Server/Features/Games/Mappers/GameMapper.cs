using GameBox.Abstractions;
using GameBox.Server.Features.Games.Dtos;

namespace GameBox.Server.Features.Games.Mappers;

public static class GameMapper
{
    public static GameDto ToDto(GameModuleInfo info) =>
        new(info.Id, info.Version, info.Modes.Select(m => new GameModeDto(m.Id, m.Seats, m.Ranked)).ToArray());
}
