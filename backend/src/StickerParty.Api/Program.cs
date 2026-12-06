using Microsoft.AspNetCore.SignalR;
using StickerParty.Api.Auth;
using StickerParty.Api.Errors;
using StickerParty.Api.Gifs;
using StickerParty.Api.Infrastructure;
using StickerParty.Api.Realtime;
using StickerParty.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------- services

builder.Services.AddProblemDetails();
builder.Services
    .AddControllers(options => options.Filters.Add<GameRuleExceptionFilter>())
    .AddJsonOptions(options => JsonConfig.Apply(options.JsonSerializerOptions));

builder.Services
    .AddSignalR(options =>
    {
        options.AddFilter<GameRuleHubFilter>();
        options.EnableDetailedErrors = builder.Environment.IsDevelopment();

        // A picture with a detailed pen drawing is bigger than the 32 KB default.
        options.MaximumReceiveMessageSize = 128 * 1024;
    })
    .AddJsonProtocol(options => JsonConfig.Apply(options.PayloadSerializerOptions));

builder.Services.AddGuestAuthentication();
builder.Services.AddStickerPartyRateLimiting();
builder.Services.AddInfrastructure();
builder.Services.AddGifs();
builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<RoomRegistry>();
builder.Services.AddSingleton<RoomService>();
builder.Services.AddHostedService<GameLoopService>();

// ---------------------------------------------------------------- pipeline

var app = builder.Build();

await app.Services.InitializeDatabaseAsync();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseSecurityHeaders();

// Serves the built React app and the sticker assets from wwwroot.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<GameHub>("/hubs/game");
app.MapHealthChecks("/health");
app.MapFallbackToFile("index.html");

await app.RunAsync();

/// <summary>Exposed so integration tests can use <c>WebApplicationFactory&lt;Program&gt;</c>.</summary>
public partial class Program;
