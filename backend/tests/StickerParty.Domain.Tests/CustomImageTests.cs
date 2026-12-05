using StickerParty.Domain.Stickers;

namespace StickerParty.Domain.Tests;

public sealed class CustomImageTests
{
    [Fact]
    public void Png_size_is_read_from_the_header() =>
        Assert.Equal(new ImageInfo("image/png", 300, 200), CustomImage.Inspect(TestImages.Png(300, 200)));

    [Fact]
    public void Gif_size_is_read_from_the_header() =>
        Assert.Equal(new ImageInfo("image/gif", 64, 48), CustomImage.Inspect(TestImages.Gif(64, 48)));

    [Fact]
    public void Jpeg_size_is_read_from_the_frame_header() =>
        Assert.Equal(new ImageInfo("image/jpeg", 640, 480), CustomImage.Inspect(TestImages.Jpeg(640, 480)));

    [Fact]
    public void Webp_size_is_read_from_the_header() =>
        Assert.Equal(new ImageInfo("image/webp", 512, 256), CustomImage.Inspect(TestImages.Webp(512, 256)));

    [Fact]
    public void Svg_and_other_files_are_rejected()
    {
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray();

        var error = Assert.Throws<GameRuleException>(() => CustomImage.Inspect(svg));

        Assert.Equal(ErrorCodes.InvalidImage, error.Code);
    }

    [Fact]
    public void Huge_pictures_are_rejected_even_when_the_file_is_small()
    {
        var error = Assert.Throws<GameRuleException>(() => CustomImage.Inspect(TestImages.Png(30_000, 30_000)));
        Assert.Contains("2048", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Files_over_the_size_limit_are_rejected()
    {
        var big = new byte[CustomImage.MaxBytes + 1];
        TestImages.Png(10, 10).CopyTo(big, 0);

        Assert.Throws<GameRuleException>(() => CustomImage.Inspect(big));
    }

    [Fact]
    public void Sticker_ids_round_trip()
    {
        var imageId = Guid.NewGuid();
        var stickerId = CustomImage.StickerIdFor(imageId);

        Assert.True(CustomImage.TryParseStickerId(stickerId, out var parsed));
        Assert.Equal(imageId, parsed);
        Assert.False(CustomImage.TryParseStickerId("cat", out _));
        Assert.False(CustomImage.TryParseStickerId("custom:not-a-guid", out _));
    }

    [Theory]
    [InlineData(null, "My sticker")]
    [InlineData("   ", "My sticker")]
    [InlineData("  Grumpy   cat ", "Grumpy cat")]
    [InlineData("A name that is much longer than thirty characters", "A name that is much longer tha")]
    public void Names_are_tidied(string? input, string expected) =>
        Assert.Equal(expected, CustomImage.NormalizeName(input));
}

/// <summary>Minimal image headers: enough for format and size detection.</summary>
public static class TestImages
{
    public static byte[] Png(int width, int height)
    {
        var data = new byte[33];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(data, 0);
        WriteBigEndian(data, 16, width);
        WriteBigEndian(data, 20, height);
        return data;
    }

    public static byte[] Gif(int width, int height)
    {
        var data = new byte[13];
        "GIF89a"u8.ToArray().CopyTo(data, 0);
        data[6] = (byte)width;
        data[7] = (byte)(width >> 8);
        data[8] = (byte)height;
        data[9] = (byte)(height >> 8);
        return data;
    }

    public static byte[] Jpeg(int width, int height) =>
    [
        0xFF, 0xD8,
        0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00, // a small APP0 segment to skip
        0xFF, 0xC0, 0x00, 0x11, 0x08,
        (byte)(height >> 8), (byte)height, (byte)(width >> 8), (byte)width,
        0x03, 0, 0, 0, 0, 0, 0, 0, 0, 0,
    ];

    public static byte[] Webp(int width, int height)
    {
        var data = new byte[30];
        "RIFF"u8.ToArray().CopyTo(data, 0);
        "WEBPVP8X"u8.ToArray().CopyTo(data, 8);
        data[16] = 10;
        var w = width - 1;
        var h = height - 1;
        data[24] = (byte)w;
        data[25] = (byte)(w >> 8);
        data[26] = (byte)(w >> 16);
        data[27] = (byte)h;
        data[28] = (byte)(h >> 8);
        data[29] = (byte)(h >> 16);
        return data;
    }

    private static void WriteBigEndian(byte[] data, int offset, int value)
    {
        data[offset] = (byte)(value >> 24);
        data[offset + 1] = (byte)(value >> 16);
        data[offset + 2] = (byte)(value >> 8);
        data[offset + 3] = (byte)value;
    }
}
