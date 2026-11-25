using GameBox.Server.Features.NickScores.Dtos;
using GameBox.Server.Features.NickScores.Entities;

namespace GameBox.Server.Features.NickScores.Mappers;

public static class NickScoreMapper
{
    public static NickBoardRowDto ToRow(NickScore entry, int rank) => new(rank, entry.Nick, entry.Value, entry.Round, entry.AchievedAt);

    public static HiddenNickDto ToHidden(NickScore entry) => new(entry.Nick, entry.Value, entry.HiddenAt);
}
