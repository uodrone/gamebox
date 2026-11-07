namespace GameBox.Server.Shared.Errors;

/// <summary>Конфликт состояния (комната заполнена или закрыта, дубликат, конкурентное изменение) → 409.</summary>
public sealed class ConflictException(string code, string message) : AppException(StatusCodes.Status409Conflict, code, message);
