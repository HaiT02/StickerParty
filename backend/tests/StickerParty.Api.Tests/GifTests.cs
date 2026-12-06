using System.Net;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StickerParty.Api.Gifs;
using StickerParty.Api.Realtime;
using StickerParty.Api.Tests.Infrastructure;
using StickerParty.Domain;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Compositions;

namespace StickerParty.Api.Tests;

public sealed class GifTests(StickerPartyFactory factory) : IClassFixture<StickerPartyFactory>
{
    private const string OneSticker = """
        {
          "data": [
            {
              "id": "DH1Au7j1gCGxGOkvUm",
              "title": "Cat Sticker",
              "images": {
                "fixed_width": { "url": "https://media3.giphy.com/media/x/200w.gif", "webp": "https://media3.giphy.com/media/x/200w.webp", "width": "200", "height": "150" },
                "fixed_width_small": { "url": "https://media3.giphy.com/media/x/100w.gif", "webp": "https://media3.giphy.com/media/x/100w.webp", "width": "100", "height": "75" }
              }
            },
            {
              "id": "evil",
              "title": "Not from GIPHY",
              "images": {
                "fixed_width": { "url": "https://example.com/a.gif", "width": "200", "height": "200" },
                "fixed_width_small": { "url": "https://example.com/a.gif", "width": "100", "height": "100" }
              }
            }
          ],
          "pagination": { "total_count": 30, "count": 2, "offset": 0 }
        }
        """;

    [Fact]
    public async Task Search_keeps_only_giphy_media_and_pages_on()
    {
        var giphy = new FakeGiphy(OneSticker);
        var search = Search(giphy);

        var page = await search.SearchAsync(GifKind.Stickers, "  happy   cat ", 0, CancellationToken.None);

        var gif = Assert.Single(page.Results);
        Assert.Equal(("giphy:DH1Au7j1gCGxGOkvUm", "Cat Sticker", "https://media3.giphy.com/media/x/100w.webp", 200, 150), (gif.StickerId, gif.Title, gif.PreviewUrl, gif.Width, gif.Height));
        Assert.Equal(2, page.NextOffset);
        var request = Assert.Single(giphy.Requests);
        Assert.StartsWith("https://api.giphy.com/v1/stickers/search?", request, StringComparison.Ordinal);
        Assert.Contains("q=happy%20cat", request, StringComparison.Ordinal);
        Assert.Contains("rating=g", request, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Results_are_cached_and_only_gifs_that_were_shown_can_be_used()
    {
        var giphy = new FakeGiphy(OneSticker);
        var search = Search(giphy);
        Assert.False(search.IsKnown("DH1Au7j1gCGxGOkvUm"));

        await search.SearchAsync(GifKind.Gifs, null, 0, CancellationToken.None);
        await search.SearchAsync(GifKind.Gifs, string.Empty, 0, CancellationToken.None);

        Assert.Single(giphy.Requests);
        Assert.Contains("/gifs/trending?", giphy.Requests[0], StringComparison.Ordinal);
        Assert.True(search.IsKnown("DH1Au7j1gCGxGOkvUm"));

        using var scope = factory.Services.CreateScope();
        var customStickers = scope.ServiceProvider.GetRequiredService<ICustomStickerStore>();
        var shown = await CompositionInput.SanitizeAsync(Gif("giphy:DH1Au7j1gCGxGOkvUm"), customStickers, search, CancellationToken.None);
        Assert.Equal("giphy:DH1Au7j1gCGxGOkvUm", Assert.Single(shown.Items).StickerId);

        var unknown = await Assert.ThrowsAsync<GameRuleException>(() =>
            CompositionInput.SanitizeAsync(Gif("giphy:SomethingElse123"), customStickers, search, CancellationToken.None));
        Assert.Equal(ErrorCodes.InvalidComposition, unknown.Code);
    }

    [Fact]
    public async Task A_giphy_error_is_reported_without_the_key()
    {
        var search = Search(new FakeGiphy("{}", HttpStatusCode.TooManyRequests));

        var error = await Assert.ThrowsAsync<GameRuleException>(() => search.SearchAsync(GifKind.Stickers, "cat", 0, CancellationToken.None));

        Assert.Equal(ErrorCodes.GifsUnavailable, error.Code);
        Assert.DoesNotContain("secret-key", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_a_key_the_endpoint_says_gifs_are_off()
    {
        var guest = await factory.CreateGuestAsync("Gif");
        using var client = factory.CreateClientFor(guest);

        var response = await client.GetAsync(new Uri("/api/gifs?search=cat", UriKind.Relative));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("gifs_unavailable", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private static Composition Gif(string stickerId) =>
        new([new CompositionItem { Id = "a", Kind = CompositionItemKind.Sticker, StickerId = stickerId, X = 0.5, Y = 0.5 }]);

    private static GiphyGifSearch Search(FakeGiphy giphy) =>
        new(
            new HttpClient(giphy) { BaseAddress = new Uri("https://api.giphy.com/v1/") },
            new MemoryCache(new MemoryCacheOptions()),
            Options.Create(new GiphyOptions { ApiKey = "secret-key" }),
            NullLogger<GiphyGifSearch>.Instance);

    private sealed class FakeGiphy(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }
}
