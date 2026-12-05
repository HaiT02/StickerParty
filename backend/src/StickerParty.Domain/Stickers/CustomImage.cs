using System.Buffers.Binary;

namespace StickerParty.Domain.Stickers;

/// <summary>A checked image upload: its real format and size, read from the bytes themselves.</summary>
public sealed record ImageInfo(string ContentType, int Width, int Height);

/// <summary>
/// Rules for player-uploaded stickers. Only raster formats are accepted (no SVG, which can carry
/// scripts), the format is detected from the file's bytes instead of trusting its name or the
/// browser, and very large pictures are refused so they cannot slow down other players' browsers.
/// </summary>
public static class CustomImage
{
    /// <summary>Animated GIFs need some room; still pictures are shrunk by the browser before upload.</summary>
    public const int MaxBytes = 2 * 1024 * 1024;

    public const int MaxDimension = 2048;

    public const int MaxNameLength = 30;

    /// <summary>Sticker ids in compositions look like <c>custom:3f2b…</c> and point at an uploaded image.</summary>
    public const string StickerIdPrefix = "custom:";

    public static string StickerIdFor(Guid imageId) => StickerIdPrefix + imageId.ToString("N");

    public static bool TryParseStickerId(string? stickerId, out Guid imageId)
    {
        imageId = Guid.Empty;
        return stickerId is not null &&
            stickerId.StartsWith(StickerIdPrefix, StringComparison.Ordinal) &&
            Guid.TryParseExact(stickerId.AsSpan(StickerIdPrefix.Length), "N", out imageId);
    }

    /// <summary>Checks an upload and returns its format and size, or throws a <see cref="GameRuleException"/>.</summary>
    public static ImageInfo Inspect(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            throw Invalid("The file is empty.");
        }

        if (data.Length > MaxBytes)
        {
            throw Invalid($"Stickers can be at most {MaxBytes / (1024 * 1024)} MB.");
        }

        var info = ReadPng(data) ?? ReadGif(data) ?? ReadWebp(data) ?? ReadJpeg(data)
            ?? throw Invalid("Use a PNG, JPEG, GIF or WebP picture.");

        if (info.Width <= 0 || info.Height <= 0)
        {
            throw Invalid("The picture could not be read.");
        }

        if (info.Width > MaxDimension || info.Height > MaxDimension)
        {
            throw Invalid($"Pictures can be at most {MaxDimension} × {MaxDimension} pixels.");
        }

        return info;
    }

    /// <summary>Trims the name and falls back to "My sticker".</summary>
    public static string NormalizeName(string? name)
    {
        var collapsed = string.Join(' ', (name ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        collapsed = new string(collapsed.Where(c => !char.IsControl(c)).ToArray());
        if (collapsed.Length == 0)
        {
            return "My sticker";
        }

        return collapsed.Length > MaxNameLength ? collapsed[..MaxNameLength] : collapsed;
    }

    private static ImageInfo? ReadPng(ReadOnlySpan<byte> d)
    {
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (d.Length < 24 || !d[..8].SequenceEqual(signature))
        {
            return null;
        }

        // The IHDR chunk comes first: width and height are big-endian at bytes 16 and 20.
        return new ImageInfo("image/png", BinaryPrimitives.ReadInt32BigEndian(d[16..]), BinaryPrimitives.ReadInt32BigEndian(d[20..]));
    }

    private static ImageInfo? ReadGif(ReadOnlySpan<byte> d)
    {
        if (d.Length < 10 || !(d[..6].SequenceEqual("GIF87a"u8) || d[..6].SequenceEqual("GIF89a"u8)))
        {
            return null;
        }

        return new ImageInfo("image/gif", BinaryPrimitives.ReadUInt16LittleEndian(d[6..]), BinaryPrimitives.ReadUInt16LittleEndian(d[8..]));
    }

    private static ImageInfo? ReadWebp(ReadOnlySpan<byte> d)
    {
        if (d.Length < 30 || !d[..4].SequenceEqual("RIFF"u8) || !d[8..12].SequenceEqual("WEBP"u8))
        {
            return null;
        }

        var chunk = d[12..16];
        if (chunk.SequenceEqual("VP8X"u8))
        {
            // 24-bit little-endian "width minus one" and "height minus one".
            var width = 1 + (d[24] | (d[25] << 8) | (d[26] << 16));
            var height = 1 + (d[27] | (d[28] << 8) | (d[29] << 16));
            return new ImageInfo("image/webp", width, height);
        }

        if (chunk.SequenceEqual("VP8L"u8) && d[20] == 0x2F)
        {
            var bits = BinaryPrimitives.ReadUInt32LittleEndian(d[21..]);
            return new ImageInfo("image/webp", (int)(bits & 0x3FFF) + 1, (int)((bits >> 14) & 0x3FFF) + 1);
        }

        if (chunk.SequenceEqual("VP8 "u8) && d[23] == 0x9D && d[24] == 0x01 && d[25] == 0x2A)
        {
            return new ImageInfo(
                "image/webp",
                BinaryPrimitives.ReadUInt16LittleEndian(d[26..]) & 0x3FFF,
                BinaryPrimitives.ReadUInt16LittleEndian(d[28..]) & 0x3FFF);
        }

        return new ImageInfo("image/webp", 0, 0);
    }

    private static ImageInfo? ReadJpeg(ReadOnlySpan<byte> d)
    {
        if (d.Length < 4 || d[0] != 0xFF || d[1] != 0xD8)
        {
            return null;
        }

        // Walk the segments until a "start of frame" marker, which holds the size.
        var i = 2;
        while (i + 9 < d.Length)
        {
            if (d[i] != 0xFF)
            {
                return new ImageInfo("image/jpeg", 0, 0);
            }

            var marker = d[i + 1];
            if (marker == 0xFF)
            {
                i++;
                continue;
            }

            var length = BinaryPrimitives.ReadUInt16BigEndian(d[(i + 2)..]);
            var isStartOfFrame = marker is >= 0xC0 and <= 0xCF && marker is not (0xC4 or 0xC8 or 0xCC);
            if (isStartOfFrame)
            {
                return new ImageInfo("image/jpeg", BinaryPrimitives.ReadUInt16BigEndian(d[(i + 7)..]), BinaryPrimitives.ReadUInt16BigEndian(d[(i + 5)..]));
            }

            i += 2 + length;
        }

        return new ImageInfo("image/jpeg", 0, 0);
    }

    private static GameRuleException Invalid(string message) => new(ErrorCodes.InvalidImage, message);
}
