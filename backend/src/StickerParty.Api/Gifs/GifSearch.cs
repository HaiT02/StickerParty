using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using StickerParty.Domain;
using StickerParty.Domain.Stickers;

namespace StickerParty.Api.Gifs;

public sealed class GiphyOptions
{
    public const string SectionName = "Giphy";

    /// <summary>
    /// The GIPHY API key. Keep it out of the repository: user secrets in development, an
    /// environment variable (<c>Giphy__ApiKey</c>) in production. Without one, GIFs are turned off.
    /// </summary>
    public string? ApiKey { get; init; }

    /// <summary>Only GIFs rated for everyone (G) by default.</summary>
    public string Rating { get; init; } = "g";

    public string Language { get; init; } = "en";

    /// <summary>Search results are kept this long, so popular searches do not use up the API quota.</summary>
    [Range(1, 1440)]
    public int CacheMinutes { get; init; } = 30;
}

public enum GifKind
{
    /// <summary>Animated stickers with see-through backgrounds.</summary>
    Stickers,

    /// <summary>Ordinary GIFs.</summary>
    Gifs,
}

/// <param name="StickerId">What to put in a composition: <c>giphy:&lt;id&gt;</c>.</param>
/// <param name="PreviewUrl">A small animated preview on GIPHY's media servers.</param>
public sealed record GifResult(string StickerId, string Title, string PreviewUrl, int Width, int Height);

/// <param name="NextOffset">Where the next page starts, or null at the end.</param>
public sealed record GifPage(IReadOnlyList<GifResult> Results, int? NextOffset);

public interface IGifSearch
{
    bool IsEnabled { get; }

    Task<GifPage> SearchAsync(GifKind kind, string? query, int offset, CancellationToken cancellationToken);

    /// <summary>
    /// Whether a search here has shown this GIF lately. Only those can be placed in a picture, so a
    /// player cannot slip in a GIF that the rating filter would have left out.
    /// </summary>
    bool IsKnown(string giphyId);
}

/// <summary>
/// Searches GIPHY on the server, so the API key never reaches the browser. Results are cached and
/// the GIFs they contain are remembered for a while (see <see cref="IsKnown"/>).
/// </summary>
public sealed class GiphyGifSearch(HttpClient http, IMemoryCache cache, IOptions<GiphyOptions> options, ILogger<GiphyGifSearch> logger)
    : IGifSearch
{
    public const int PageSize = 24;
    public const int MaxQueryLength = 50;

    /// <summary>GIPHY does not page further than this.</summary>
    public const int MaxOffset = 4999;

    private const int MaxTitleLength = 60;
    private static readonly TimeSpan KnownFor = TimeSpan.FromHours(12);

    public bool IsEnabled => !string.IsNullOrWhiteSpace(options.Value.ApiKey);

    public bool IsKnown(string giphyId) => cache.TryGetValue(KnownKey(giphyId), out _);

    public async Task<GifPage> SearchAsync(GifKind kind, string? query, int offset, CancellationToken cancellationToken)
    {
        if (!IsEnabled)
        {
            throw Unavailable("GIFs are not set up on this server.");
        }

        var settings = options.Value;
        var q = string.Join(' ', (query ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        q = q.Length > MaxQueryLength ? q[..MaxQueryLength] : q;
        offset = Math.Clamp(offset, 0, MaxOffset);

        var cacheKey = $"gifs:{kind}:{q.ToLowerInvariant()}:{offset}";
        if (cache.TryGetValue(cacheKey, out GifPage? cached) && cached is not null)
        {
            Remember(cached);
            return cached;
        }

        var path = kind == GifKind.Stickers ? "stickers" : "gifs";
        var common = $"api_key={Uri.EscapeDataString(settings.ApiKey!)}&limit={PageSize}&offset={offset}&rating={Uri.EscapeDataString(settings.Rating)}";
        var url = q.Length == 0
            ? $"{path}/trending?{common}"
            : $"{path}/search?{common}&q={Uri.EscapeDataString(q)}&lang={Uri.EscapeDataString(settings.Language)}";

        GiphyResponse? response;
        try
        {
            using var reply = await http.GetAsync(new Uri(url, UriKind.Relative), cancellationToken);
            if (!reply.IsSuccessStatusCode)
            {
                // Never log the URL: it holds the API key.
                logger.LogWarning("GIPHY answered {Status} to a {Kind} search.", (int)reply.StatusCode, kind);
                throw Unavailable("GIFs are not available right now. Try again in a little while.");
            }

            response = await reply.Content.ReadFromJsonAsync<GiphyResponse>(cancellationToken);
        }
        catch (Exception e) when (e is HttpRequestException or JsonException ||
            (e is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("GIPHY could not be reached: {Error}", e.GetType().Name);
            throw Unavailable("GIFs are not available right now. Try again in a little while.");
        }

        var results = (response?.Data ?? []).Select(ToResult).OfType<GifResult>().ToList();
        var pagination = response?.Pagination;
        var next = pagination is { Count: > 0 } && pagination.Offset + pagination.Count < Math.Min(pagination.TotalCount, MaxOffset + 1)
            ? pagination.Offset + pagination.Count
            : (int?)null;

        var page = new GifPage(results, next);
        cache.Set(cacheKey, page, TimeSpan.FromMinutes(settings.CacheMinutes));
        Remember(page);
        return page;
    }

    private void Remember(GifPage page)
    {
        foreach (var gif in page.Results)
        {
            if (GiphySticker.TryParseStickerId(gif.StickerId, out var id))
            {
                cache.Set(KnownKey(id), true, KnownFor);
            }
        }
    }

    private static string KnownKey(string giphyId) => $"gif-id:{giphyId}";

    private static GifResult? ToResult(GiphyGif gif)
    {
        var preview = gif.Images?.FixedWidthSmall;
        var size = gif.Images?.FixedWidth ?? preview;
        var previewUrl = preview?.Webp ?? preview?.Url;
        if (!GiphySticker.IsValidId(gif.Id) || !IsGiphyMedia(previewUrl) ||
            !int.TryParse(size?.Width, out var width) || !int.TryParse(size?.Height, out var height) || width <= 0 || height <= 0)
        {
            return null;
        }

        var title = string.IsNullOrWhiteSpace(gif.Title) ? "GIF" : gif.Title.Trim();
        return new GifResult(
            GiphySticker.StickerIdFor(gif.Id!),
            title.Length > MaxTitleLength ? title[..MaxTitleLength] : title,
            previewUrl!,
            width,
            height);
    }

    /// <summary>Previews must come from GIPHY's own media servers over HTTPS.</summary>
    private static bool IsGiphyMedia(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.Scheme == Uri.UriSchemeHttps &&
        (uri.Host == "giphy.com" || uri.Host.EndsWith(".giphy.com", StringComparison.OrdinalIgnoreCase));

    private static GameRuleException Unavailable(string message) => new(ErrorCodes.GifsUnavailable, message);

    private sealed record GiphyResponse(List<GiphyGif>? Data, GiphyPagination? Pagination);

    private sealed record GiphyGif(string? Id, string? Title, GiphyImages? Images);

    private sealed record GiphyImages(
        [property: JsonPropertyName("fixed_width_small")] GiphyRendition? FixedWidthSmall,
        [property: JsonPropertyName("fixed_width")] GiphyRendition? FixedWidth);

    private sealed record GiphyRendition(string? Url, string? Webp, string? Width, string? Height);

    private sealed record GiphyPagination(
        [property: JsonPropertyName("total_count")] int TotalCount,
        int Count,
        int Offset);
}

public static class GifSetup
{
    public static IServiceCollection AddGifs(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddOptions<GiphyOptions>()
            .BindConfiguration(GiphyOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHttpClient<IGifSearch, GiphyGifSearch>(client =>
            {
                client.BaseAddress = new Uri("https://api.giphy.com/v1/");
                client.Timeout = TimeSpan.FromSeconds(8);
            })
            // The request URLs hold the API key, so they must not end up in the logs.
            .RemoveAllLoggers();
        return services;
    }
}
