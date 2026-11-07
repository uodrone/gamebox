namespace GameBox.Server.Features.Auth.Dtos;

/// <summary>Гостевой вход.</summary>
/// <param name="Nick">Желаемый ник; если пустой или недопустимый — ник сгенерируется.</param>
public sealed record GuestLoginRequest(string? Nick);
