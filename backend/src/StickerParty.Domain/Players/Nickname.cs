using System.Globalization;

namespace StickerParty.Domain.Players;

public static class Nickname
{
    public const int MaxLength = 20;

    /// <summary>
    /// Trims and collapses whitespace and rejects empty, too long or
    /// invisible/control characters (which could be used to impersonate others).
    /// </summary>
    public static string Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            throw new GameRuleException(ErrorCodes.InvalidNickname, "Please enter a nickname.");
        }

        var collapsed = string.Join(' ', input.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        if (collapsed.Any(IsDisallowed))
        {
            throw new GameRuleException(ErrorCodes.InvalidNickname, "The nickname contains characters that are not allowed.");
        }

        if (collapsed.Length > MaxLength)
        {
            throw new GameRuleException(ErrorCodes.InvalidNickname, $"The nickname can be at most {MaxLength} characters long.");
        }

        if (!NameFilter.IsAllowed(collapsed))
        {
            throw new GameRuleException(ErrorCodes.InvalidNickname, "That nickname is not allowed. Pick something friendlier.");
        }

        return collapsed;
    }

    private static bool IsDisallowed(char c) =>
        char.GetUnicodeCategory(c) is UnicodeCategory.Control or UnicodeCategory.Format;
}
