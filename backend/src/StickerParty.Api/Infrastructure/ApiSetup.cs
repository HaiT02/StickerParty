using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using StickerParty.Infrastructure.Persistence;

namespace StickerParty.Api.Infrastructure;

public static class JsonConfig
{
    /// <summary>Same JSON shape for REST and SignalR: camelCase and enums as strings.</summary>
    public static void Apply(JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
    }
}

public static class RateLimitPolicies
{
    public const string Strict = "strict";

    /// <summary>Picture uploads: a few per minute is plenty for real players.</summary>
    public const string Uploads = "uploads";

    /// <summary>GIF searches: enough to scroll and search freely, not enough to drain the GIPHY quota.</summary>
    public const string Gifs = "gifs";
}

public sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    [Range(1, 10_000)]
    public int PermitLimit { get; init; } = 20;

    [Range(1, 3600)]
    public int WindowSeconds { get; init; } = 60;

    [Range(1, 10_000)]
    public int UploadPermitLimit { get; init; } = 30;

    [Range(1, 10_000)]
    public int GifPermitLimit { get; init; } = 40;
}

public static class RateLimitingSetup
{
    /// <summary>Limits how fast one IP address can create guests and rooms.</summary>
    public static IServiceCollection AddStickerPartyRateLimiting(this IServiceCollection services)
    {
        services.AddOptions<RateLimitingOptions>()
            .BindConfiguration(RateLimitingOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(RateLimitPolicies.Strict, context =>
            {
                var options = context.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = options.PermitLimit,
                        Window = TimeSpan.FromSeconds(options.WindowSeconds),
                        QueueLimit = 0,
                    });
            });
            limiter.AddPolicy(RateLimitPolicies.Uploads, context =>
            {
                var options = context.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = options.UploadPermitLimit,
                        Window = TimeSpan.FromSeconds(options.WindowSeconds),
                        QueueLimit = 0,
                    });
            });
            limiter.AddPolicy(RateLimitPolicies.Gifs, context =>
            {
                var options = context.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
                return RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = options.GifPermitLimit,
                        Window = TimeSpan.FromSeconds(options.WindowSeconds),
                        QueueLimit = 0,
                    });
            });
        });

        return services;
    }
}

public sealed class DatabaseHealthCheck(StickerPartyDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        await db.Database.CanConnectAsync(cancellationToken)
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("Cannot reach the database.");
}

public static class SecurityHeaders
{
    /// <summary>Conservative headers for the API and the bundled single-page app.</summary>
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.XFrameOptions = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers.ContentSecurityPolicy =
                // GIFs from GIPHY are shown straight from its media servers.
                "default-src 'self'; img-src 'self' data: blob: https://*.giphy.com; style-src 'self' 'unsafe-inline'; " +
                "font-src 'self'; connect-src 'self' ws: wss:; frame-ancestors 'none'; base-uri 'self'";
            await next();
        });
}
