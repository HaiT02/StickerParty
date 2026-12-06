using StickerParty.Domain.Compositions;
using StickerParty.Domain.Players;
using StickerParty.Domain.Stickers;

namespace StickerParty.Domain.Rooms;

/// <summary>Host-controlled match settings. Locked while a match is running.</summary>
/// <param name="AllowCustomStickers">
/// Whether players may use pictures and GIFs they uploaded themselves, and GIFs from GIPHY.
/// </param>
/// <param name="AllowText">Whether players may add text to their pictures.</param>
/// <param name="MaxStickers">Most stickers a player may add per picture, or 0 for no limit.</param>
/// <param name="StickerPackSize">
/// When above 0, every round (or turn) deals everyone the same random pack of this many built-in
/// stickers, and only those can be used.
/// </param>
/// <param name="FasterEachRound">Each round (or lap) gets less time than the one before.</param>
/// <param name="CustomPrompts">
/// Prompts the host wrote. They are dealt (in random order) before the built-in ones, in every mode
/// that has prompts. In Versus, "Cats vs Dogs" lines become the two sides.
/// </param>
/// <param name="PlayersWritePrompts">
/// The match starts with everyone writing a prompt. Those are dealt first, then the host's own
/// prompts, then the built-in ones.
/// </param>
public sealed record RoomSettings(
    GameMode Mode,
    int Rounds,
    int CreationSeconds,
    int VotingSeconds,
    int MaxPlayers,
    bool AllowCustomStickers = true,
    bool AllowText = true,
    int MaxStickers = 0,
    int StickerPackSize = 0,
    bool FasterEachRound = false,
    IReadOnlyList<string>? CustomPrompts = null,
    bool PlayersWritePrompts = false)
{
    public const int MinRounds = 1;
    public const int MaxRounds = 10;
    public const int MinCreationSeconds = 30;
    public const int MaxCreationSeconds = 300;
    public const int MinVotingSeconds = 15;
    public const int MaxVotingSeconds = 120;
    public const int MinPlayers = 2;
    public const int MaxPlayersLimit = 12;
    public const int MinStickerPackSize = 4;
    public const int MaxStickerPackSize = 30;
    public const int MaxCustomPrompts = 40;
    public const int MaxPromptLength = 100;

    /// <summary>The shortest a round gets when it speeds up.</summary>
    public const int MinFasterSeconds = 20;

    /// <summary>How much of the previous round's time the next round gets when it speeds up.</summary>
    public const double FasterFactor = 0.8;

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

        if (MaxStickers is < 0 or > Composition.MaxItems)
        {
            errors.Add($"The sticker limit must be between 1 and {Composition.MaxItems}, or 0 for no limit.");
        }

        if (StickerPackSize != 0 && (StickerPackSize < MinStickerPackSize || StickerPackSize > Math.Min(MaxStickerPackSize, StickerCatalog.BuiltIn.Count)))
        {
            errors.Add($"A sticker pack must have between {MinStickerPackSize} and {MaxStickerPackSize} stickers, or 0 for all stickers.");
        }

        var prompts = CustomPrompts ?? [];
        if (prompts.Count > MaxCustomPrompts)
        {
            errors.Add($"You can write at most {MaxCustomPrompts} prompts.");
        }

        if (prompts.Any(p => PromptError(p) is not null))
        {
            errors.Add(prompts.Select(PromptError).First(e => e is not null)!);
        }

        if (Mode == GameMode.MissingPiece && MaxStickers is > 0 and < GameTiming.MissingPieceAdd)
        {
            errors.Add($"Missing Piece needs a sticker limit of at least {GameTiming.MissingPieceAdd}.");
        }

        return errors;
    }

    /// <summary>Why a prompt (the host's or a player's) cannot be used, or null when it is fine.</summary>
    public static string? PromptError(string? prompt) =>
        string.IsNullOrWhiteSpace(prompt) || prompt.Length > MaxPromptLength || prompt.Any(char.IsControl)
            ? $"Each prompt must be 1–{MaxPromptLength} characters on one line."
            : !NameFilter.IsAllowedText(prompt)
                ? "Keep it friendly: one of the prompts has a word that is not allowed."
                : null;

    /// <summary>Trims a prompt and collapses the spaces in it.</summary>
    public static string TidyPrompt(string? prompt) =>
        string.Join(' ', (prompt ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Tidies the host's prompts: trimmed, single spaces, no blanks and no repeats.</summary>
    public static IReadOnlyList<string> NormalizePrompts(IEnumerable<string?>? prompts) =>
        (prompts ?? [])
            .Select(TidyPrompt)
            .Where(p => p.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Creation time for a round or lap (1-based), shorter each time when <see cref="FasterEachRound"/> is on.</summary>
    public int CreationSecondsFor(int roundNumber)
    {
        if (!FasterEachRound || roundNumber <= 1)
        {
            return CreationSeconds;
        }

        var seconds = CreationSeconds * Math.Pow(FasterFactor, roundNumber - 1);
        return Math.Max(Math.Min(MinFasterSeconds, CreationSeconds), (int)Math.Round(seconds));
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
