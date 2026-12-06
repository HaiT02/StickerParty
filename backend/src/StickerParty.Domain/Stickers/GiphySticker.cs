using System.Text.RegularExpressions;

namespace StickerParty.Domain.Stickers;

/// <summary>
/// Animated stickers and GIFs from GIPHY. A composition only stores the GIPHY id
/// (<c>giphy:abc123</c>); browsers load the picture straight from GIPHY's media servers.
/// </summary>
public static partial class GiphySticker
{
    public const string StickerIdPrefix = "giphy:";

    public static string StickerIdFor(string giphyId) => StickerIdPrefix + giphyId;

    public static bool IsValidId(string? giphyId) => giphyId is not null && IdPattern().IsMatch(giphyId);

    public static bool TryParseStickerId(string? stickerId, out string giphyId)
    {
        giphyId = string.Empty;
        if (stickerId is null || !stickerId.StartsWith(StickerIdPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        var id = stickerId[StickerIdPrefix.Length..];
        if (!IsValidId(id))
        {
            return false;
        }

        giphyId = id;
        return true;
    }

    [GeneratedRegex("^[A-Za-z0-9]{6,40}$")]
    private static partial Regex IdPattern();
}
