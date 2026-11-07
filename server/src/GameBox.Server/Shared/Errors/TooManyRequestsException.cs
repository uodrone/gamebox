namespace GameBox.Server.Shared.Errors;

/// <summary>Превышен лимит (например, открытых комнат на игрока) → 429.</summary>
public sealed class TooManyRequestsException(string code, string message) : AppException(StatusCodes.Status429TooManyRequests, code, message);
