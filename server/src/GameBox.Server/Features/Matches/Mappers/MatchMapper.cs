using GameBox.Server.Features.Matches.Dtos;
using GameBox.Server.Features.Matches.Entities;

namespace GameBox.Server.Features.Matches.Mappers;

public static class MatchMapper
{
    public static Match ToEntity(MatchRecordDto dto) =>
        new(dto.Id, dto.Game, dto.Mode, dto.RoomCode, dto.WinnerSeat, dto.Scores.ToArray(), dto.DurationTicks, dto.GameVersion,
            dto.Ranked, dto.FinishedAt, dto.Players.Select(p => new MatchPlayer(p.Seat, p.PlayerId, p.Nick, p.IsGuest)));
}
