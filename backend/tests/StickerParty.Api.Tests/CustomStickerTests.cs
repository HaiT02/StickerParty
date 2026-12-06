using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using StickerParty.Api.Auth;
using StickerParty.Api.Contracts;
using StickerParty.Api.Tests.Infrastructure;
using StickerParty.Domain.Compositions;
using StickerParty.Domain.Rooms;

namespace StickerParty.Api.Tests;

public sealed class CustomStickerTests(StickerPartyFactory factory) : IClassFixture<StickerPartyFactory>
{
    // A real 1 × 1 PNG.
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");

    [Fact]
    public async Task A_guest_can_upload_a_picture_that_everyone_can_load()
    {
        var guest = await factory.CreateGuestAsync("Uploader");
        using var client = factory.CreateClientFor(guest);

        var response = await client.PostAsync(new Uri("/api/images", UriKind.Relative), Picture(Png, "cat.png"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var upload = await response.Content.ReadFromJsonAsync<ImageUploadResponse>(StickerPartyFactory.Json);
        Assert.Equal($"custom:{upload!.ImageId:N}", upload.StickerId);

        using var anonymous = factory.CreateClient();
        var image = await anonymous.GetAsync(new Uri(upload.Url, UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, image.StatusCode);
        Assert.Equal("image/png", image.Content.Headers.ContentType!.MediaType);
        Assert.Equal(Png, await image.Content.ReadAsByteArrayAsync());
        Assert.Contains("sandbox", image.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Uploading_the_same_picture_twice_stores_it_once()
    {
        var guest = await factory.CreateGuestAsync("Twice");
        using var client = factory.CreateClientFor(guest);

        var first = await UploadAsync(client);
        var second = await UploadAsync(client);

        Assert.Equal(first.ImageId, second.ImageId);
    }

    [Fact]
    public async Task The_format_comes_from_the_bytes_not_the_file_name()
    {
        var guest = await factory.CreateGuestAsync("Sneaky");
        using var client = factory.CreateClientFor(guest);
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\"><script>alert(1)</script></svg>"u8.ToArray();

        var response = await client.PostAsync(new Uri("/api/images", UriKind.Relative), Picture(svg, "innocent.png", "image/png"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("invalid_image", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_guest_whose_user_row_is_gone_can_still_upload()
    {
        // A token from before the database was reset is still validly signed, but its user row is missing.
        var tokens = factory.Services.GetRequiredService<GuestTokenService>();
        var guest = tokens.Issue(Guid.NewGuid(), "Lost", "frog");
        using var client = factory.CreateClientFor(guest);

        var upload = await UploadAsync(client);
        var again = await UploadAsync(client);

        Assert.Equal(upload.ImageId, again.ImageId);
    }

    [Fact]
    public async Task An_account_that_no_longer_exists_is_not_let_in()
    {
        var tokens = factory.Services.GetRequiredService<GuestTokenService>();
        var gone = tokens.Issue(Guid.NewGuid(), "Gone", "frog", "gone_account");
        using var client = factory.CreateClientFor(gone);

        var response = await client.PostAsync(new Uri("/api/images", UriKind.Relative), Picture(Png, "cat.png"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Uploading_needs_a_player_token()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsync(new Uri("/api/images", UriKind.Relative), Picture(Png, "cat.png"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Guests_cannot_save_to_an_account_library()
    {
        var guest = await factory.CreateGuestAsync("NoAccount");
        using var client = factory.CreateClientFor(guest);

        var response = await client.GetAsync(new Uri("/api/accounts/me/stickers", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("account_required", problem.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task An_account_keeps_its_stickers_on_every_device()
    {
        var username = $"lib_{Guid.NewGuid():N}"[..16];
        using var anonymous = factory.CreateClient();
        var created = await anonymous.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(username, "long enough password"));
        var account = (await created.Content.ReadFromJsonAsync<GuestResponse>(StickerPartyFactory.Json))!;
        using var phone = factory.CreateClientFor(account);

        var form = Picture(Png, "grumpy.png");
        form.Add(new StringContent("Grumpy cat"), "name");
        var saved = await phone.PostAsync(new Uri("/api/accounts/me/stickers", UriKind.Relative), form);
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        var sticker = (await saved.Content.ReadFromJsonAsync<SavedStickerResponse>(StickerPartyFactory.Json))!;

        // Log in again, as if on another device.
        var login = await anonymous.PostAsJsonAsync("/api/accounts/login", new LoginRequest(username, "long enough password"));
        var session = (await login.Content.ReadFromJsonAsync<GuestResponse>(StickerPartyFactory.Json))!;
        using var laptop = factory.CreateClientFor(session);
        var library = await laptop.GetFromJsonAsync<List<SavedStickerResponse>>("/api/accounts/me/stickers", StickerPartyFactory.Json);
        Assert.Equal("Grumpy cat", Assert.Single(library!).Name);

        var deleted = await laptop.DeleteAsync(new Uri($"/api/accounts/me/stickers/{sticker.Id}", UriKind.Relative));
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Empty((await laptop.GetFromJsonAsync<List<SavedStickerResponse>>("/api/accounts/me/stickers", StickerPartyFactory.Json))!);
    }

    [Fact]
    public async Task Uploaded_stickers_can_be_used_in_a_game_but_unknown_ones_cannot()
    {
        var hostGuest = await factory.CreateGuestAsync("Host");
        var code = await factory.CreateRoomAsync(hostGuest);
        var samGuest = await factory.CreateGuestAsync("Sam");
        (await factory.JoinRoomAsync(samGuest, code)).EnsureSuccessStatusCode();
        await using var host = await PlayerClient.ConnectAsync(factory, hostGuest);
        await using var sam = await PlayerClient.ConnectAsync(factory, samGuest);
        await host.JoinRoomAsync(code);
        await sam.JoinRoomAsync(code);
        using var hostHttp = factory.CreateClientFor(hostGuest);
        var upload = await UploadAsync(hostHttp);

        await host.Connection.InvokeAsync("StartMatch");
        await host.WaitForAsync(s => s.Phase == RoomPhase.Creating);

        var unknown = await Assert.ThrowsAsync<HubException>(() =>
            host.Connection.InvokeAsync("SubmitComposition", Drawing($"custom:{Guid.NewGuid():N}")));
        Assert.Contains("sticker", unknown.Message, StringComparison.Ordinal);

        await host.Connection.InvokeAsync("SubmitComposition", Drawing(upload.StickerId));
        await sam.Connection.InvokeAsync("SubmitComposition", Drawing("cat"));
        var voting = await sam.WaitForAsync(s => s.Phase == RoomPhase.Voting);
        Assert.Contains(voting.Competitive!.Submissions, s => s.Composition.Items.Any(i => i.StickerId == upload.StickerId));
    }

    private static async Task<ImageUploadResponse> UploadAsync(HttpClient client)
    {
        var response = await client.PostAsync(new Uri("/api/images", UriKind.Relative), Picture(Png, "cat.png"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ImageUploadResponse>(StickerPartyFactory.Json))!;
    }

    private static MultipartFormDataContent Picture(byte[] data, string fileName, string contentType = "image/png")
    {
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    private static Composition Drawing(string stickerId) =>
        new([new CompositionItem { Id = "item-1", Kind = CompositionItemKind.Sticker, StickerId = stickerId, X = 0.5, Y = 0.5 }]);
}
