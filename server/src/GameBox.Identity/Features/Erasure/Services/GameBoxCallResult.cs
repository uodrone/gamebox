namespace GameBox.Identity.Features.Erasure.Services;

/// <summary>Итог служебного вызова: успех или причина для журнала и повтора.</summary>
public sealed record GameBoxCallResult(bool Succeeded, string? Error)
{
    public static readonly GameBoxCallResult Success = new(true, null);

    public static GameBoxCallResult Fail(string error) => new(false, error);
}
