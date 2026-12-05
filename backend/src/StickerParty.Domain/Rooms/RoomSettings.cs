namespace StickerParty.Domain.Rooms;

public enum GameMode
{
    Competitive,
    Telephone,
}

/// <summary>Host-controlled match settings. Locked while a match is running.</summary>
/// <param name="AllowCustomStickers">Whether players may use pictures they uploaded themselves.</param>
public sealed record RoomSettings(GameMode Mode, int Rounds, int CreationSeconds, int VotingSeconds, int MaxPlayers, bool AllowCustomStickers = true)
{
    public const int MinRounds = 1;
    public const int MaxRounds = 10;
    public const int MinCreationSeconds = 30;
    public const int MaxCreationSeconds = 300;
    public const int MinVotingSeconds = 15;
    public const int MaxVotingSeconds = 120;
    public const int MinPlayers = 2;
    public const int MaxPlayersLimit = 12;

    public static RoomSettings Default { get; } = new(GameMode.Competitive, Rounds: 3, CreationSeconds: 90, VotingSeconds: 30, MaxPlayers: 8);

    public IReadOnlyList<string> GetValidationErrors()
    {
        var errors = new List<string>();

        if (!Enum.IsDefined(Mode))
        {
            errors.Add("Unknown game mode.");
        }

        if (Rounds is < MinRounds or > MaxRounds)
        {
            errors.Add($"Rounds must be between {MinRounds} and {MaxRounds}.");
        }

        if (CreationSeconds is < MinCreationSeconds or > MaxCreationSeconds)
        {
            errors.Add($"Creation time must be between {MinCreationSeconds} and {MaxCreationSeconds} seconds.");
        }

        if (VotingSeconds is < MinVotingSeconds or > MaxVotingSeconds)
        {
            errors.Add($"Voting time must be between {MinVotingSeconds} and {MaxVotingSeconds} seconds.");
        }

        if (MaxPlayers is < MinPlayers or > MaxPlayersLimit)
        {
            errors.Add($"Max players must be between {MinPlayers} and {MaxPlayersLimit}.");
        }

        return errors;
    }

    internal void EnsureValid()
    {
        var errors = GetValidationErrors();
        if (errors.Count > 0)
        {
            throw new GameRuleException(ErrorCodes.InvalidSettings, string.Join(" ", errors));
        }
    }
}
