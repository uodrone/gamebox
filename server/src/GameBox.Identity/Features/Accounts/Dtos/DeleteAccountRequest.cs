namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Удаление аккаунта по запросу пользователя (ТЗ 5): пароль, а для аккаунта без пароля — адрес почты.</summary>
public sealed class DeleteAccountRequest
{
    public string Confirmation { get; set; } = "";
}
