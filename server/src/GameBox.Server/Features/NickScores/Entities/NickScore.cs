namespace GameBox.Server.Features.NickScores.Entities;

/// <summary>
/// Лучший результат ника в игре и сезоне. Ник не принадлежит никому: улучшить рекорд может любой, кто введёт этот ник.
/// Скрытый ник (решение администратора) не показывается в таблице и не принимает новых результатов.
/// </summary>
public sealed class NickScore
{
    private NickScore()
    {
    }

    public NickScore(Guid id, string game, string season, string nickKey, string nick, long value, int round, DateTimeOffset achievedAt)
    {
        Id = id;
        Game = game;
        Season = season;
        NickKey = nickKey;
        Nick = nick;
        Value = value;
        Round = round;
        AchievedAt = achievedAt;
    }

    public Guid Id { get; private set; }

    public string Game { get; private set; } = "";

    public string Season { get; private set; } = "";

    /// <summary>Ник для сравнения: без регистра, ё = е.</summary>
    public string NickKey { get; private set; } = "";

    /// <summary>Ник в написании последнего рекорда.</summary>
    public string Nick { get; private set; } = "";

    public long Value { get; private set; }

    public int Round { get; private set; }

    public DateTimeOffset AchievedAt { get; private set; }

    public bool Hidden { get; private set; }

    public DateTimeOffset? HiddenAt { get; private set; }

    /// <summary>Новый результат засчитывается, только если он строго лучше; при равенстве выше тот, кто раньше.</summary>
    public bool TryImprove(string nick, long value, int round, DateTimeOffset at)
    {
        if (Hidden || value <= Value) return false;
        Nick = nick;
        Value = value;
        Round = round;
        AchievedAt = at;
        return true;
    }

    public void Hide(DateTimeOffset at)
    {
        if (Hidden) return;
        Hidden = true;
        HiddenAt = at;
    }

    public void Restore()
    {
        Hidden = false;
        HiddenAt = null;
    }

    /// <summary>Заранее запрещённый ник: скрытая запись без результата.</summary>
    public static NickScore Blocked(Guid id, string game, string season, string nickKey, string nick, DateTimeOffset at)
    {
        var entry = new NickScore(id, game, season, nickKey, nick, 0, 0, at);
        entry.Hide(at);
        return entry;
    }
}
