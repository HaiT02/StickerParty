using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StickerParty.Api.Contracts;
using StickerParty.Api.Tests.Infrastructure;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Compositions;
using StickerParty.Domain.Matches;
using StickerParty.Domain.Rooms;
using StickerParty.Domain.Scoring;
using StickerParty.Infrastructure.Persistence;

namespace StickerParty.Api.Tests;

public sealed class AccountTests(StickerPartyFactory factory) : IClassFixture<StickerPartyFactory>
{
    private const string GoodPassword = "correct horse battery";

    private static string UniqueName(string prefix) => $"{prefix}_{Guid.NewGuid():N}"[..20];

    [Fact]
    public async Task Creating_an_account_returns_a_token_with_the_user_name()
    {
        var name = UniqueName("robin");
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(name, GoodPassword, "Robin", "rocket"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<GuestResponse>(StickerPartyFactory.Json);
        Assert.Equal(name, session!.Username);
        Assert.Equal("Robin", session.Nickname);
        Assert.Equal("rocket", session.Avatar);
    }

    [Fact]
    public async Task The_password_is_stored_as_a_hash()
    {
        var name = UniqueName("hash");
        await CreateAccountAsync(name);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StickerPartyDbContext>();
        var user = await db.Users.SingleAsync(u => u.Username == name);

        Assert.NotNull(user.PasswordHash);
        Assert.DoesNotContain(GoodPassword, user.PasswordHash!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task User_names_are_unique_regardless_of_case()
    {
        var name = UniqueName("kim");
        await CreateAccountAsync(name);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(name.ToUpperInvariant(), GoodPassword));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "username_taken");
    }

    [Theory]
    [InlineData("ab", GoodPassword, "invalid_username")]
    [InlineData("has space", GoodPassword, "invalid_username")]
    [InlineData("valid_name", "short", "invalid_password")]
    public async Task Invalid_user_names_and_passwords_are_rejected(string username, string password, string code)
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(username, password));

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, code);
    }

    [Fact]
    public async Task Logging_in_returns_the_same_player_on_another_device()
    {
        var name = UniqueName("sam");
        var created = await CreateAccountAsync(name);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/accounts/login", new LoginRequest(name.ToUpperInvariant(), GoodPassword));

        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<GuestResponse>(StickerPartyFactory.Json);
        Assert.Equal(created.UserId, session!.UserId);
        Assert.Equal(name, session.Username);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_user_give_the_same_answer()
    {
        var name = UniqueName("alex");
        await CreateAccountAsync(name);
        using var client = factory.CreateClient();

        var wrongPassword = await client.PostAsJsonAsync("/api/accounts/login", new LoginRequest(name, "not the password"));
        var unknownUser = await client.PostAsJsonAsync("/api/accounts/login", new LoginRequest(UniqueName("nobody"), GoodPassword));

        var first = await AssertProblemAsync(wrongPassword, HttpStatusCode.Unauthorized, "invalid_credentials");
        var second = await AssertProblemAsync(unknownUser, HttpStatusCode.Unauthorized, "invalid_credentials");
        Assert.Equal(first, second);
    }

    [Fact]
    public async Task A_guest_who_creates_an_account_keeps_their_id_name_and_character()
    {
        var guest = await factory.CreateGuestAsync("Charlie", "donut");
        using var client = factory.CreateClientFor(guest);

        var response = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(UniqueName("charlie"), GoodPassword));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<GuestResponse>(StickerPartyFactory.Json);
        Assert.Equal(guest.UserId, session!.UserId);
        Assert.Equal("Charlie", session.Nickname);
        Assert.Equal("donut", session.Avatar);
    }

    [Fact]
    public async Task An_account_cannot_create_a_second_account()
    {
        var account = await CreateAccountAsync(UniqueName("once"));
        using var client = factory.CreateClientFor(account);

        var response = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(UniqueName("twice"), GoodPassword));

        await AssertProblemAsync(response, HttpStatusCode.Conflict, "already_has_account");
    }

    [Fact]
    public async Task Renaming_keeps_the_account_in_the_new_token()
    {
        var name = UniqueName("rename");
        var account = await CreateAccountAsync(name);
        using var client = factory.CreateClientFor(account);

        var response = await client.PutAsJsonAsync("/api/guests/me", new CreateGuestRequest("New name"));

        var renamed = await response.Content.ReadFromJsonAsync<GuestResponse>(StickerPartyFactory.Json);
        Assert.Equal(name, renamed!.Username);
        Assert.Equal("New name", renamed.Nickname);
    }

    [Fact]
    public async Task Me_returns_stats_from_finished_matches()
    {
        var account = await CreateAccountAsync(UniqueName("stats"));
        var friend = await factory.CreateGuestAsync("Friend");
        var code = await factory.CreateRoomAsync(account);
        await SaveMatchAsync(code, new Standing(account.UserId, account.Nickname, 300, 1), new Standing(friend.UserId, "Friend", 100, 2));
        await SaveMatchAsync(code, new Standing(account.UserId, account.Nickname, 0, 2), new Standing(friend.UserId, "Friend", 200, 1));
        using var client = factory.CreateClientFor(account);

        var me = await client.GetFromJsonAsync<AccountResponse>("/api/accounts/me", StickerPartyFactory.Json);

        Assert.Equal(account.Username, me!.Username);
        Assert.Equal(new PlayerStatsDto(MatchesPlayed: 2, Wins: 1, TotalPoints: 300), me.Stats);
    }

    [Fact]
    public async Task Me_is_not_found_for_guests()
    {
        var guest = await factory.CreateGuestAsync("Guesty");
        using var client = factory.CreateClientFor(guest);

        var response = await client.GetAsync(new Uri("/api/accounts/me", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<GuestResponse> CreateAccountAsync(string username)
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/accounts", new CreateAccountRequest(username, GoodPassword, "Player"));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GuestResponse>(StickerPartyFactory.Json))!;
    }

    private async Task SaveMatchAsync(string roomCode, params Standing[] standings)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StickerPartyDbContext>();
        var roomId = (await db.GameRooms.SingleAsync(r => r.Code == roomCode)).Id;
        var archive = scope.ServiceProvider.GetRequiredService<IGameArchive>();
        var now = DateTimeOffset.UtcNow;

        await archive.SaveCompletedMatchAsync(
            new CompletedMatch(Guid.NewGuid(), roomId, roomCode, GameMode.Competitive, 1, now.AddMinutes(-5), now,
                [new CompletedRound(1, "A prompt")], Array.Empty<CompletedSubmission>(), Array.Empty<Vote>(), standings),
            CancellationToken.None);
    }

    private static async Task<string> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        using var problem = JsonDocument.Parse(body);
        Assert.Equal(code, problem.RootElement.GetProperty("code").GetString());
        return problem.RootElement.GetProperty("title").GetString()!;
    }
}
