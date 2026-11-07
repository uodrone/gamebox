namespace GameBox.Server.Shared.Errors;

/// <summary>Ресурс не найден → 404.</summary>
public sealed class NotFoundException(string code, string message) : AppException(StatusCodes.Status404NotFound, code, message);
