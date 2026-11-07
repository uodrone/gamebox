namespace GameBox.Identity.Features.Accounts.Dtos;

/// <summary>Новый ник, который видят другие игроки.</summary>
public sealed class ChangeNickRequest
{
    public string Nick { get; set; } = "";
}
