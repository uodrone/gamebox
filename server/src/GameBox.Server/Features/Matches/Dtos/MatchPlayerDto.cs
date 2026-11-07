namespace GameBox.Server.Features.Matches.Dtos;

/// <summary>Участник матча.</summary>
public sealed record MatchPlayerDto(int Seat, string PlayerId, string Nick, bool IsGuest);
