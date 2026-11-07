namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Завершение регистрации после входа через внешнего провайдера (Google): ник и согласие.</summary>
public sealed class ExternalRegisterRequest
{
    public string Nick { get; set; } = "";

    public bool Consent { get; set; }
}
