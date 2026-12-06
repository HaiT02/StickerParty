using StickerParty.Domain.Players;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StickerParty.Api.Contracts;
using StickerParty.Api.Tests.Infrastructure;
using StickerParty.Domain.Rooms;

namespace StickerParty.Api.Tests;

public sealed class RestApiTests(StickerPartyFactory factory) : IClassFixture<StickerPartyFactory>
{
    [Fact]
    public async Task Creating_a_guest_returns_a_token()
    {
        var guest = await factory.CreateGuestAsync("  Alex  ");

        Assert.Equal("Alex", guest.Nickname);
        Assert.False(string.IsNullOrWhiteSpace(guest.Token));
        Assert.True(guest.ExpiresAt > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task A_guest_keeps_the_chosen_character_or_gets_a_default()
    {
        var picked = await factory.CreateGuestAsync("Robin", "rocket");
        var unpicked = await factory.CreateGuestAsync("Kim");

        Assert.Equal("rocket", picked.Avatar);
        Assert.Contains(unpicked.Avatar, Avatar.All);
    }

    [Fact]
    public async Task Unknown_character_returns_problem_details_with_code()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/guests", new CreateGuestRequest("Robin", "dragon"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("invalid_avatar", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Avatar_list_matches_the_domain_and_every_picture_is_served()
    {
        using var client = factory.CreateClient();

        var avatars = await client.GetFromJsonAsync<List<AvatarResponse>>("/api/avatars", StickerPartyFactory.Json);

        Assert.Equal(Avatar.All, avatars!.Select(a => a.Id));
        foreach (var avatar in avatars!)
        {
            Assert.False(string.IsNullOrWhiteSpace(avatar.Name));
            Assert.False(string.IsNullOrWhiteSpace(avatar.Description));
            var image = await client.GetAsync(avatar.AssetPath);
            Assert.Equal(HttpStatusCode.OK, image.StatusCode);
            Assert.Equal("image/svg+xml", image.Content.Headers.ContentType?.MediaType);
        }
    }

    [Theory]
    [InlineData("speedy-wheels")]
    [InlineData("toaster-bot")]
    [InlineData("cat")]
    public async Task New_portraits_and_the_original_sticker_characters_can_both_be_picked(string avatar)
    {
        var guest = await factory.CreateGuestAsync("Robin", avatar);

        Assert.Equal(avatar, guest.Avatar);
    }

    [Fact]
    public async Task Invalid_nickname_returns_problem_details_with_code()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/guests", new CreateGuestRequest("ThisNicknameIsWayTooLong"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("invalid_nickname", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Renaming_a_guest_returns_a_new_token_with_the_new_name()
    {
        var guest = await factory.CreateGuestAsync("Old");
        using var client = factory.CreateClientFor(guest);

        var response = await client.PutAsJsonAsync("/api/guests/me", new CreateGuestRequest("New"));

        response.EnsureSuccessStatusCode();
        var renamed = await response.Content.ReadFromJsonAsync<GuestResponse>(StickerPartyFactory.Json);
        Assert.Equal("New", renamed!.Nickname);
        Assert.Equal(guest.UserId, renamed.UserId);
    }

    [Fact]
    public async Task Creating_a_room_requires_a_guest_token()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsync(new Uri("/api/rooms", UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Created_room_can_be_looked_up_and_joined()
    {
        var host = await factory.CreateGuestAsync("Host");
        var code = await factory.CreateRoomAsync(host);
        var sam = await factory.CreateGuestAsync("Sam");

        var join = await factory.JoinRoomAsync(sam, code.ToLowerInvariant());
        join.EnsureSuccessStatusCode();

        using var client = factory.CreateClient();
        var summary = await client.GetFromJsonAsync<RoomSummaryResponse>($"/api/rooms/{code}", StickerPartyFactory.Json);
        Assert.Equal(2, summary!.PlayerCount);
        Assert.Equal(RoomPhase.Lobby, summary.Phase);
        Assert.True(summary.IsJoinable);
    }

    [Theory]
    [InlineData("ABC", HttpStatusCode.BadRequest)]
    [InlineData("ZZZZZ", HttpStatusCode.NotFound)]
    public async Task Looking_up_bad_or_unknown_codes_fails(string code, HttpStatusCode expected)
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri($"/api/rooms/{code}", UriKind.Relative));

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Joining_a_full_room_returns_conflict()
    {
        var host = await factory.CreateGuestAsync("Host");
        var code = await factory.CreateRoomAsync(host);
        for (var i = 1; i < RoomSettings.Default.MaxPlayers; i++)
        {
            (await factory.JoinRoomAsync(await factory.CreateGuestAsync($"P{i}"), code)).EnsureSuccessStatusCode();
        }

        var response = await factory.JoinRoomAsync(await factory.CreateGuestAsync("Late"), code);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Sticker_search_filters_by_keyword_and_category()
    {
        using var client = factory.CreateClient();

        var cats = await client.GetFromJsonAsync<List<StickerResponse>>("/api/stickers?search=meow", StickerPartyFactory.Json);
        var food = await client.GetFromJsonAsync<List<StickerResponse>>("/api/stickers?category=food", StickerPartyFactory.Json);

        Assert.Contains(cats!, s => s.Id == "cat");
        Assert.NotEmpty(food!);
        Assert.All(food!, s => Assert.Equal("Food", s.Category));
    }

    [Fact]
    public async Task Sticker_images_and_health_endpoint_are_served()
    {
        using var client = factory.CreateClient();

        var sticker = await client.GetAsync(new Uri("/stickers/cat.svg", UriKind.Relative));
        var health = await client.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, sticker.StatusCode);
        Assert.Equal("image/svg+xml", sticker.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
    }
}
