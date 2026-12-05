using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StickerParty.Infrastructure.Persistence;

/// <summary>
/// Used only by the <c>dotnet ef</c> tooling to create migrations. Migrations target PostgreSQL.
/// No database connection is opened when a migration is generated.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<StickerPartyDbContext>
{
    public StickerPartyDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__StickerParty")
            ?? "Host=localhost;Port=5433;Database=stickerparty;Username=stickerparty;Password=stickerparty";

        var options = new DbContextOptionsBuilder<StickerPartyDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new StickerPartyDbContext(options);
    }
}
