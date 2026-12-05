namespace StickerParty.Domain.Players;

/// <summary>
/// The character a guest picks on the start screen. Avatars are a subset of the bundled
/// sticker artwork, so they share the same look and need no extra assets.
/// </summary>
public static class Avatar
{
    public const int MaxLength = 32;

    public static IReadOnlyList<string> All { get; } =
    [
        "cat", "frog", "alien", "ghost", "smiley", "sunglasses", "donut", "pizza",
        "rocket", "cactus", "banana", "ice-cream", "sun", "cloud", "star", "flower",
    ];

    public static bool IsKnown(string? id) => id is not null && All.Contains(id, StringComparer.Ordinal);

    /// <summary>A stable avatar for a player who has not picked one (for example an old token).</summary>
    public static string DefaultFor(Guid userId)
    {
        var bucket = (uint)userId.GetHashCode() % (uint)All.Count;
        return All[(int)bucket];
    }

    /// <summary>Returns the chosen avatar, a default when none was given, or throws for an unknown one.</summary>
    public static string Normalize(string? id, Guid userId)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return DefaultFor(userId);
        }

        var trimmed = id.Trim();
        return IsKnown(trimmed)
            ? trimmed
            : throw new GameRuleException(ErrorCodes.InvalidAvatar, "That character does not exist. Pick another one.");
    }
}
