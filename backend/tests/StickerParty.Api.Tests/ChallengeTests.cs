using System.Net;
using System.Net.Http.Json;
using StickerParty.Api.Contracts;
using StickerParty.Api.Tests.Infrastructure;
using StickerParty.Domain.Challenges;
using StickerParty.Domain.Compositions;

namespace StickerParty.Api.Tests;

public sealed class ChallengeTests(StickerPartyFactory factory) : IClassFixture<StickerPartyFactory>
{
    private static readonly Uri Challenge = new("/api/challenge", UriKind.Relative);
    private static readonly Uri Entries = new("/api/challenge/entries", UriKind.Relative);

    [Fact]
    public async Task Todays_challenge_has_the_prompt_of_the_day()
    {
        var guest = await factory.CreateGuestAsync("Daily");
        using var client = factory.CreateClientFor(guest);

        var challenge = await client.GetFromJsonAsync<ChallengeResponse>(Challenge, StickerPartyFactory.Json);

        Assert.Equal(DailyChallenge.DayOf(DateTimeOffset.UtcNow), challenge!.Day);
        Assert.Equal(DailyChallenge.PromptFor(challenge.Day), challenge.Prompt);
        Assert.Null(challenge.YourEntry);
    }

    [Fact]
    public async Task A_pen_drawing_is_saved_and_shown_as_the_browser_sends_it()
    {
        var guest = await factory.CreateGuestAsync("Painter");
        using var client = factory.CreateClientFor(guest);
        // Exactly what the editor sends: a drawing layer with a pen stroke and an eraser stroke.
        const string body = """
            {"composition":{"items":[{"id":"layer-1","kind":"drawing","x":0.5,"y":0.5,"scale":1,"rotation":0,
              "strokes":[{"color":"#d63a2f","width":14,"points":[100,75,500,375]},
                         {"color":null,"width":25,"erase":true,"points":[300,225]}]}]}}
            """;

        var created = await client.PostAsync(Entries, new StringContent(body, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var json = await created.Content.ReadAsStringAsync();
        Assert.Contains("\"kind\":\"drawing\"", json, StringComparison.Ordinal);
        var entry = (await created.Content.ReadFromJsonAsync<ChallengeEntryDto>(StickerPartyFactory.Json))!;
        var strokes = entry.Composition.Items.Single().Strokes!;
        Assert.Equal("#D63A2F", strokes[0].Color);
        Assert.Equal([100, 75, 500, 375], strokes[0].Points);
        Assert.True(strokes[1].Erase);
    }

    [Fact]
    public async Task Players_make_one_picture_a_day_and_like_each_others()
    {
        var ana = await factory.CreateGuestAsync("Ana", "frog");
        var bo = await factory.CreateGuestAsync("Bo");
        using var anaClient = factory.CreateClientFor(ana);
        using var boClient = factory.CreateClientFor(bo);

        var created = await anaClient.PostAsJsonAsync(Entries, new ChallengeEntryRequest(Drawing()), StickerPartyFactory.Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var entry = (await created.Content.ReadFromJsonAsync<ChallengeEntryDto>(StickerPartyFactory.Json))!;
        Assert.Equal(("Ana", "frog", true), (entry.Nickname, entry.Avatar, entry.IsYours));

        var again = await anaClient.PostAsJsonAsync(Entries, new ChallengeEntryRequest(Drawing()), StickerPartyFactory.Json);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains("already_entered", await again.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var ownLike = await anaClient.PutAsync(Like(entry.Id), null);
        Assert.Equal(HttpStatusCode.BadRequest, ownLike.StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await boClient.PutAsync(Like(entry.Id), null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await boClient.PutAsync(Like(entry.Id), null)).StatusCode); // twice is still one like

        var boView = await boClient.GetFromJsonAsync<ChallengeResponse>(Challenge, StickerPartyFactory.Json);
        var seen = boView!.Entries.Single(e => e.Id == entry.Id);
        Assert.Equal((1, true, false), (seen.Likes, seen.LikedByYou, seen.IsYours));

        Assert.Equal(HttpStatusCode.NoContent, (await boClient.DeleteAsync(Like(entry.Id))).StatusCode);
        var anaView = await anaClient.GetFromJsonAsync<ChallengeResponse>(Challenge, StickerPartyFactory.Json);
        Assert.Equal(0, anaView!.YourEntry!.Likes);
    }

    [Fact]
    public async Task Empty_pictures_and_unknown_entries_are_refused()
    {
        var guest = await factory.CreateGuestAsync("Empty");
        using var client = factory.CreateClientFor(guest);

        var empty = await client.PostAsJsonAsync(Entries, new ChallengeEntryRequest(new Composition([])), StickerPartyFactory.Json);
        var unknown = await client.PutAsync(Like(Guid.NewGuid()), null);

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task The_challenge_needs_a_guest_token()
    {
        using var anonymous = factory.CreateClient();

        var response = await anonymous.GetAsync(Challenge);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static Uri Like(Guid entryId) => new($"/api/challenge/entries/{entryId}/like", UriKind.Relative);

    private static Composition Drawing() =>
        new([new CompositionItem { Id = "item-1", Kind = CompositionItemKind.Sticker, StickerId = "cat", X = 0.5, Y = 0.5 }]);
}
