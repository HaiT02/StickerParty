using System.Globalization;
using System.Text.RegularExpressions;

namespace StickerParty.Domain.Compositions;

public enum CompositionItemKind
{
    Sticker,
    Text,

    /// <summary>A layer of pen strokes that covers the whole canvas.</summary>
    Drawing,
}

/// <summary>
/// One pen or eraser stroke. Points are x, y pairs on a canvas that is
/// <see cref="Composition.DrawingWidth"/> × <see cref="Composition.DrawingHeight"/> units.
/// </summary>
public sealed record Stroke
{
    /// <summary>Ink colour; ignored for the eraser.</summary>
    public string? Color { get; init; }

    /// <summary>Line width in canvas units.</summary>
    public int Width { get; init; } = 12;

    /// <summary>An eraser stroke removes the ink drawn before it in the same layer.</summary>
    public bool Erase { get; init; }

    /// <summary>x0, y0, x1, y1, … in canvas units.</summary>
    public IReadOnlyList<int> Points { get; init; } = [];

    /// <summary>
    /// Set by the browser, so strokes drawn by two people on the same picture at once can be merged
    /// (see <see cref="CompositionEdit"/>). Older drawings have none.
    /// </summary>
    public string? Id { get; init; }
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

    /// <summary>The pen strokes of a drawing layer, oldest first.</summary>
    public IReadOnlyList<Stroke>? Strokes { get; init; }

    /// <summary>True when the other item shows the same thing (position, size and turn aside).</summary>
    public bool SameContentAs(CompositionItem other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (Kind != other.Kind || StickerId != other.StickerId || Text != other.Text)
        {
            return false;
        }

        var mine = Strokes ?? [];
        var theirs = other.Strokes ?? [];
        return mine.Count == theirs.Count && mine.Zip(theirs).All(pair =>
            pair.First.Color == pair.Second.Color &&
            pair.First.Width == pair.Second.Width &&
            pair.First.Erase == pair.Second.Erase &&
            pair.First.Points.SequenceEqual(pair.Second.Points));
    }
}

public sealed partial record Composition(IReadOnlyList<CompositionItem> Items)
{
    public const int MaxItems = 40;
    public const int MaxTextLength = 60;
    public const int MaxIdLength = 40;
    public const double MinScale = 0.25;
    public const double MaxScale = 4;
    public const string DefaultTextColor = "#2B2B2B";

    /// <summary>The pen canvas, 4:3 like the stage.</summary>
    public const int DrawingWidth = 1000;
    public const int DrawingHeight = 750;
    public const int MinStrokeWidth = 2;
    public const int MaxStrokeWidth = 120;

    /// <summary>Pen strokes in one picture, over all drawing layers.</summary>
    public const int MaxStrokes = 400;

    /// <summary>Points in one picture, over all strokes. Keeps a picture well inside one hub message.</summary>
    public const int MaxDrawingPoints = 6000;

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
        var budget = new DrawingBudget();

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
                CompositionItemKind.Drawing => SanitizeDrawing(clean, budget),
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

        return item with { Text = null, Color = null, Strokes = null };
    }

    private sealed class DrawingBudget
    {
        public int Strokes { get; set; }

        public int Points { get; set; }
    }

    private static CompositionItem SanitizeDrawing(CompositionItem item, DrawingBudget budget)
    {
        if (item.Strokes is not { Count: > 0 } strokes)
        {
            throw Invalid("A drawing needs at least one stroke.");
        }

        budget.Strokes += strokes.Count;
        if (budget.Strokes > MaxStrokes)
        {
            throw Invalid($"A picture can have at most {MaxStrokes} pen strokes.");
        }

        var clean = new List<Stroke>(strokes.Count);
        foreach (var stroke in strokes)
        {
            if (stroke?.Points is not { Count: >= 2 } points || points.Count % 2 != 0)
            {
                throw Invalid("Every pen stroke needs whole points.");
            }

            budget.Points += points.Count / 2;
            if (budget.Points > MaxDrawingPoints)
            {
                throw Invalid("The drawing is too detailed. Erase some of it or use stickers instead.");
            }

            var cleanPoints = new int[points.Count];
            for (var i = 0; i < points.Count; i++)
            {
                cleanPoints[i] = Math.Clamp(points[i], 0, i % 2 == 0 ? DrawingWidth : DrawingHeight);
            }

            clean.Add(new Stroke
            {
                Erase = stroke.Erase,
                Color = stroke.Erase ? null : CleanColor(stroke.Color),
                Width = Math.Clamp(stroke.Width, MinStrokeWidth, MaxStrokeWidth),
                Points = cleanPoints,
                Id = string.IsNullOrWhiteSpace(stroke.Id) || stroke.Id.Length > MaxIdLength ? null : stroke.Id,
            });
        }

        // A layer always covers the whole canvas.
        return item with { StickerId = null, Text = null, Color = null, X = 0.5, Y = 0.5, Scale = 1, Rotation = 0, Strokes = clean };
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

        return item with { StickerId = null, Text = text, Color = CleanColor(item.Color), Strokes = null };
    }

    private static string CleanColor(string? color) =>
        color is not null && HexColor().IsMatch(color) ? color.ToUpperInvariant() : DefaultTextColor;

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
