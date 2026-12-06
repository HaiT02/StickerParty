using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StickerParty.Domain.Abstractions;
using StickerParty.Infrastructure.Persistence;

namespace StickerParty.Infrastructure;

public enum DatabaseProvider
{
    Postgres,
    Sqlite,
}

public static class DependencyInjection
{
    public const string ConnectionStringName = "StickerParty";

    /// <summary>
    /// Registers EF Core and the persistence services. PostgreSQL is the main database;
    /// SQLite is supported for automated tests and quick local runs without PostgreSQL.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        // Configuration is read when the context is first created (not at registration),
        // so tests and hosting environments can override it.
        services.AddDbContext<StickerPartyDbContext>((serviceProvider, options) =>
        {
            var configuration = serviceProvider.GetRequiredService<IConfiguration>();
            var provider = configuration.GetValue("Database:Provider", DatabaseProvider.Postgres);
            var connectionString = configuration.GetConnectionString(ConnectionStringName);

            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException(
                    $"Connection string '{ConnectionStringName}' is missing. See README.md for how to configure the database.");
            }

            if (provider == DatabaseProvider.Sqlite)
            {
                options.UseSqlite(connectionString);
            }
            else
            {
                options.UseNpgsql(connectionString, npgsql => npgsql.EnableRetryOnFailure(maxRetryCount: 3));
            }
        });

        services.AddScoped<IGameArchive, GameArchive>();
        services.AddScoped<IStickerLibrary, StickerLibrary>();
        services.AddScoped<IAccountStore, AccountStore>();
        services.AddScoped<ICustomStickerStore, CustomStickerStore>();
        services.AddScoped<IChallengeStore, ChallengeStore>();

        return services;
    }

    /// <summary>Applies migrations (PostgreSQL) or creates the schema (SQLite) at startup.</summary>
    public static async Task InitializeDatabaseAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<StickerPartyDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DependencyInjection));

        if (db.Database.IsNpgsql())
        {
            logger.LogInformation("Applying database migrations");
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }
    }
}
