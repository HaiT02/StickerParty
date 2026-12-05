using System.Globalization;
using System.Text.RegularExpressions;

namespace StickerParty.Domain.Compositions;

public enum CompositionItemKind
{
    Sticker,
    Text,
}

/// <summary>
/// One sticker or text element on the canvas. Position is the centre of the item
/// as a fraction (0–1) of the canvas, so compositions look the same at any size.
/// </summary>
public sealed record CompositionItem
{
    public string Id { get; init; } = string.Empty;

    public CompositionItemKind Kind { get; init; }

    public string? StickerId { get; init; }

    public string? Text { get; init; }

    public string? Color { get; init; }

    public double X { get; init; } = 0.5;

    public double Y { get; init; } = 0.5;

    public double Scale { get; init; } = 1;

    /// <summary>Rotation in degrees, normalised to (-180, 180].</summary>
    public double Rotation { get; init; }
}

public sealed partial record Composition(IReadOnlyList<CompositionItem> Items)
{
    public const int MaxItems = 40;
    public const int MaxTextLength = 60;
    public const int MaxIdLength = 40;
    public const double MinScale = 0.25;
    public const double MaxScale = 4;
    public const string DefaultTextColor = "#2B2B2B";

    public static Composition Empty { get; } = new(Array.Empty<CompositionItem>());

    public bool IsEmpty => Items.Count == 0;

    /// <summary>
    /// Validates untrusted client input and returns a cleaned copy: numbers are clamped,
    /// rotation normalised, unknown stickers and oversized text are rejected.
    /// </summary>
    public static Composition Sanitize(Composition? input, Func<string, bool> stickerExists)
    {
        ArgumentNullException.ThrowIfNull(stickerExists);

        if (input?.Items is null || input.Items.Count == 0)
        {
            return Empty;
        }

        if (input.Items.Count > MaxItems)
        {
            throw Invalid($"A composition can contain at most {MaxItems} items.");
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var items = new List<CompositionItem>(input.Items.Count);

        foreach (var item in input.Items)
        {
            if (item is null || string.IsNullOrWhiteSpace(item.Id) || item.Id.Length > MaxIdLength || !ids.Add(item.Id))
            {
                throw Invalid("Every item needs a unique id.");
            }

            var clean = item with
            {
                X = ClampOr(item.X, 0, 1, 0.5),
                Y = ClampOr(item.Y, 0, 1, 0.5),
                Scale = ClampOr(item.Scale, MinScale, MaxScale, 1),
                Rotation = NormalizeAngle(item.Rotation),
            };

            items.Add(item.Kind switch
            {
                CompositionItemKind.Sticker => SanitizeSticker(clean, stickerExists),
                CompositionItemKind.Text => SanitizeText(clean),
                _ => throw Invalid("Unknown item type."),
            });
        }

        return new Composition(items);
    }

    private static CompositionItem SanitizeSticker(CompositionItem item, Func<string, bool> stickerExists)
    {
        if (string.IsNullOrWhiteSpace(item.StickerId) || !stickerExists(item.StickerId))
        {
            throw Invalid("The composition uses a sticker that does not exist.");
        }

        return item with { Text = null, Color = null };
    }

    private static CompositionItem SanitizeText(CompositionItem item)
    {
        var text = item.Text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            throw Invalid("Text items cannot be empty.");
        }

        if (text.Length > MaxTextLength)
        {
            throw Invalid($"Text can be at most {MaxTextLength} characters long.");
        }

        if (text.Any(c => char.GetUnicodeCategory(c) == UnicodeCategory.Control))
        {
            throw Invalid("Text contains characters that are not allowed.");
        }

        var color = item.Color is not null && HexColor().IsMatch(item.Color)
            ? item.Color.ToUpperInvariant()
            : DefaultTextColor;

        return item with { StickerId = null, Text = text, Color = color };
    }

    private static double ClampOr(double value, double min, double max, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;

    private static double NormalizeAngle(double degrees)
    {
        if (!double.IsFinite(degrees))
        {
            return 0;
        }

        var normalized = degrees % 360;
        if (normalized > 180)
        {
            normalized -= 360;
        }
        else if (normalized <= -180)
        {
            normalized += 360;
        }

        return normalized;
    }

    private static GameRuleException Invalid(string message) => new(ErrorCodes.InvalidComposition, message);

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColor();
}
