namespace StickerParty.Domain.Rooms;

public static class RoomCode
{
    public const int Length = 5;

    // No 0/O or 1/I so codes are easy to read aloud and type.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Generate(Random random)
    {
        ArgumentNullException.ThrowIfNull(random);
        return string.Create(Length, random, static (span, rng) =>
        {
            for (var i = 0; i < span.Length; i++)
            {
                span[i] = Alphabet[rng.Next(Alphabet.Length)];
            }
        });
    }

    /// <summary>Upper-cases and trims user input and checks the format.</summary>
    public static bool TryNormalize(string? input, out string code)
    {
        code = input?.Trim().ToUpperInvariant() ?? string.Empty;
        return code.Length == Length && code.All(c => Alphabet.Contains(c, StringComparison.Ordinal));
    }
}
