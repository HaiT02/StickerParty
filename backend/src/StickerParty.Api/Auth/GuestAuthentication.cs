using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StickerParty.Api.Contracts;
using StickerParty.Domain.Abstractions;

namespace StickerParty.Api.Auth;

/// <summary>Claim names used in guest tokens.</summary>
public static class GuestClaims
{
    public const string UserId = "sub";
    public const string Nickname = "name";
    public const string Avatar = "avatar";

    /// <summary>Only present for players who are logged in to an account.</summary>
    public const string Username = "username";
}

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required]
    public string Issuer { get; init; } = "sticker-party";

    [Required]
    public string Audience { get; init; } = "sticker-party";

    /// <summary>HMAC key. Must be at least 32 characters. Never commit a production key.</summary>
    [Required]
    [MinLength(32)]
    public string SigningKey { get; init; } = string.Empty;

    [Range(1, 720)]
    public int LifetimeHours { get; init; } = 168;

    public SymmetricSecurityKey CreateSigningKey() => new(Encoding.UTF8.GetBytes(SigningKey));
}

/// <summary>Issues signed JWTs for players, both guests and logged-in accounts.</summary>
public sealed class GuestTokenService(IOptions<JwtOptions> options, TimeProvider time)
{
    private readonly JsonWebTokenHandler _handler = new();

    public GuestResponse Issue(Guid userId, string nickname, string avatar, string? username = null)
    {
        var jwt = options.Value;
        var now = time.GetUtcNow();
        var expiresAt = now.AddHours(jwt.LifetimeHours);

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Subject = new ClaimsIdentity(Claims(userId, nickname, avatar, username)),
            SigningCredentials = new SigningCredentials(jwt.CreateSigningKey(), SecurityAlgorithms.HmacSha256),
        });

        return new GuestResponse(userId, nickname, avatar, token, expiresAt, username);
    }

    private static IEnumerable<Claim> Claims(Guid userId, string nickname, string avatar, string? username)
    {
        yield return new Claim(GuestClaims.UserId, userId.ToString());
        yield return new Claim(GuestClaims.Nickname, nickname);
        yield return new Claim(GuestClaims.Avatar, avatar);
        if (username is not null)
        {
            yield return new Claim(GuestClaims.Username, username);
        }
    }
}

/// <summary>Lets SignalR address users by the guest id in the token.</summary>
public sealed class SubjectUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection) =>
        connection.User?.FindFirst(GuestClaims.UserId)?.Value;
}

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirst(GuestClaims.UserId)?.Value;
        return Guid.TryParse(value, out var id)
            ? id
            : throw new InvalidOperationException("The authenticated user has no valid id claim.");
    }

    /// <summary>The account's user name, or null for guests.</summary>
    public static string? GetUsername(this ClaimsPrincipal principal) => principal.FindFirst(GuestClaims.Username)?.Value;

    public static string GetNickname(this ClaimsPrincipal principal) =>
        principal.FindFirst(GuestClaims.Nickname)?.Value ?? "Player";

    /// <summary>The avatar in the token, or a stable default for tokens issued before avatars existed.</summary>
    public static string GetAvatar(this ClaimsPrincipal principal)
    {
        var avatar = principal.FindFirst(GuestClaims.Avatar)?.Value;
        return StickerParty.Domain.Players.Avatar.IsKnown(avatar) ? avatar! : StickerParty.Domain.Players.Avatar.DefaultFor(principal.GetUserId());
    }
}

/// <summary>
/// A token stays valid after its user row is gone, for example when a development database is
/// reset. Then everything the player saves would break on the missing user, so a guest's row is
/// made again from the token, and an account that no longer exists is turned away.
/// </summary>
internal static class KnownUser
{
    private static readonly TimeSpan RememberFor = TimeSpan.FromMinutes(30);

    public static async Task CheckAsync(TokenValidatedContext context)
    {
        if (context.Principal is not { } user)
        {
            return;
        }

        var services = context.HttpContext.RequestServices;
        var cache = services.GetRequiredService<IMemoryCache>();
        var userId = user.GetUserId();
        var key = $"known-user:{userId}";
        if (cache.TryGetValue(key, out _))
        {
            return;
        }

        var archive = services.GetRequiredService<IGameArchive>();
        var time = services.GetRequiredService<TimeProvider>();
        var exists = await archive.EnsureUserAsync(
            userId, user.GetNickname(), user.GetAvatar(), user.GetUsername() is not null, time.GetUtcNow(), context.HttpContext.RequestAborted);
        if (exists)
        {
            cache.Set(key, true, RememberFor);
        }
        else
        {
            context.Fail("This account no longer exists.");
        }
    }
}

public static class GuestAuthenticationExtensions
{
    public static IServiceCollection AddGuestAuthentication(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddMemoryCache();
        services.AddSingleton<GuestTokenService>();
        services.AddSingleton<AccountPasswords>();
        services.AddSingleton<IUserIdProvider, SubjectUserIdProvider>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = jwt.CreateSigningKey(),
                    NameClaimType = GuestClaims.Nickname,
                    ClockSkew = TimeSpan.FromMinutes(1),
                };

                // Browsers cannot send headers on WebSocket requests, so SignalR passes
                // the token in the query string. Only accept that for the hub endpoint.
                bearer.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(accessToken) && context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = KnownUser.CheckAsync,
                };
            });

        services.AddAuthorization();
        return services;
    }
}
