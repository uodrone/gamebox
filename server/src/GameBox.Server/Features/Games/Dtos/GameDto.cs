namespace GameBox.Server.Features.Games.Dtos;

/// <summary>Игра платформы.</summary>
/// <param name="Id">Идентификатор игры (часть URL и ключ таблиц).</param>
/// <param name="Version">Версия игры.</param>
/// <param name="Modes">Сетевые режимы.</param>
public sealed record GameDto(string Id, string Version, IReadOnlyList<GameModeDto> Modes);
