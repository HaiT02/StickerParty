using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using StickerParty.Api.Contracts;
using StickerParty.Api.Infrastructure;

namespace StickerParty.Api.Tests.Infrastructure;

/// <summary>
/// Runs the real application in memory with a throw-away SQLite database,
/// so the tests need no PostgreSQL server.
/// </summary>
public sealed class StickerPartyFactory : WebApplicationFactory<Program>
{
    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"stickerparty-tests-{Guid.NewGuid():N}.db");

    public static JsonSerializerOptions Json { get; } = CreateJsonOptions();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Database:Provider", "Sqlite");
        builder.UseSetting("ConnectionStrings:StickerParty", $"Data Source={_databasePath}");
        builder.UseSetting("Jwt:SigningKey", "integration-test-signing-key-0123456789abcdef");
        builder.UseSetting("RateLimiting:PermitLimit", "10000");
        builder.UseSetting("RateLimiting:UploadPermitLimit", "10000");
        builder.UseSetting("RateLimiting:GifPermitLimit", "10000");
        builder.UseSetting("Giphy:ApiKey", string.Empty);
    }

    public async Task<GuestResponse> CreateGuestAsync(string nickname, string? avatar = null)
    {
        using var client = CreateClient();
        var response = await client.PostAsJsonAsync("/api/guests", new CreateGuestRequest(nickname, avatar));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<GuestResponse>(Json))!;
    }

    public HttpClient CreateClientFor(GuestResponse guest)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", guest.Token);
        return client;
    }

    public async Task<string> CreateRoomAsync(GuestResponse host)
    {
        using var client = CreateClientFor(host);
        var response = await client.PostAsync(new Uri("/api/rooms", UriKind.Relative), null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RoomSummaryResponse>(Json))!.Code;
    }

    public async Task<HttpResponseMessage> JoinRoomAsync(GuestResponse guest, string code)
    {
        using var client = CreateClientFor(guest);
        return await client.PostAsync(new Uri($"/api/rooms/{code}/players", UriKind.Relative), null);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        if (File.Exists(_databasePath))
        {
            File.Delete(_databasePath);
        }
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        JsonConfig.Apply(options);
        return options;
    }
}
