namespace GameBox.Server.Features.Games.Dtos;

/// <summary>Сетевой режим игры.</summary>
/// <param name="Id">Идентификатор режима.</param>
/// <param name="Seats">Мест в комнате.</param>
/// <param name="Ranked">Влияет ли на таблицы лидеров.</param>
public sealed record GameModeDto(string Id, int Seats, bool Ranked);
