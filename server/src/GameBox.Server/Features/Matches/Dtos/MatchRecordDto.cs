namespace GameBox.Server.Features.Matches.Dtos;

/// <summary>Итог завершённого матча из комнаты (для записи в БД вне тика).</summary>
public sealed record MatchRecordDto(
    Guid Id,
    string Game,
    string Mode,
    string RoomCode,
    int? WinnerSeat,
    IReadOnlyList<int> Scores,
    int DurationTicks,
    string GameVersion,
    IReadOnlyList<MatchPlayerDto> Players,
    DateTimeOffset FinishedAt)
{
    /// <summary>Рейтинговый, если все участники с аккаунтом (матчи с гостями на таблицы не влияют).</summary>
    public bool Ranked => Players.Count > 0 && Players.All(p => !p.IsGuest);
}
