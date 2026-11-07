namespace GameBox.Server.Shared.Errors;

/// <summary>Действие запрещено этому игроку → 403.</summary>
public sealed class ForbiddenException(string code, string message) : AppException(StatusCodes.Status403Forbidden, code, message);
