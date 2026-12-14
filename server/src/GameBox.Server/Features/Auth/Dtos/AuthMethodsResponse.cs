namespace GameBox.Server.Features.Auth.Dtos;

/// <summary>Доступные способы входа. В отдельной версии игры — только гостевой.</summary>
/// <param name="Guest">Гостевой вход.</param>
public sealed record AuthMethodsResponse(bool Guest);
