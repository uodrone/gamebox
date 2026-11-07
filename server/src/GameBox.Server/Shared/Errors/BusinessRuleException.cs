namespace GameBox.Server.Shared.Errors;

/// <summary>Нарушено бизнес-правило → 422.</summary>
public sealed class BusinessRuleException(string code, string message) : AppException(StatusCodes.Status422UnprocessableEntity, code, message);
