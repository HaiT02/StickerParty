using Microsoft.EntityFrameworkCore;
using StickerParty.Domain;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Players;
using StickerParty.Domain.Rooms;

namespace StickerParty.Infrastructure.Persistence;

public sealed class AccountStore(StickerPartyDbContext db) : IAccountStore
{
    public async Task<AccountRecord?> FindByUsernameAsync(string username, CancellationToken cancellationToken)
    {
        var key = Username.ToKey(username);
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.NormalizedUsername == key, cancellationToken);
        return ToRecord(user);
    }

    public async Task<AccountRecord?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        return ToRecord(user);
    }

    public async Task CreateAsync(Guid userId, string username, string passwordHash, string nickname, string avatar, DateTimeOffset createdAt, CancellationToken cancellationToken)
    {
        await EnsureUsernameFreeAsync(username, cancellationToken);

        db.Users.Add(new UserEntity
        {
            Id = userId,
            Nickname = nickname,
            Avatar = avatar,
            CreatedAt = createdAt.UtcDateTime,
            Username = username,
            NormalizedUsername = Username.ToKey(username),
            PasswordHash = passwordHash,
        });
        await SaveAsync(username, cancellationToken);
    }

    public async Task<bool> UpgradeGuestAsync(Guid userId, string username, string passwordHash, string nickname, string avatar, CancellationToken cancellationToken)
    {
        var user = await db.Users.FindAsync([userId], cancellationToken);
        if (user is null)
        {
            return false;
        }

        if (user.Username is not null)
        {
            throw new GameRuleException(ErrorCodes.AlreadyHasAccount, "You already have an account. Log out first to create another one.");
        }

        await EnsureUsernameFreeAsync(username, cancellationToken);

        user.Username = username;
        user.NormalizedUsername = Username.ToKey(username);
        user.PasswordHash = passwordHash;
        user.Nickname = nickname;
        user.Avatar = avatar;
        await SaveAsync(username, cancellationToken);
        return true;
    }

    public async Task UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken cancellationToken)
    {
        await db.Users
            .Where(u => u.Id == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.PasswordHash, passwordHash), cancellationToken);
    }

    public async Task<PlayerStats> GetStatsAsync(Guid userId, CancellationToken cancellationToken)
    {
        var scored = GameModes.Scored.Select(m => m.ToString()).ToHashSet(StringComparer.Ordinal);
        var rows = await db.MatchParticipants
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .Join(db.Matches, p => p.MatchId, m => m.Id, (p, m) => new { p.Placement, p.FinalScore, m.Mode })
            .ToListAsync(cancellationToken);

        // Telephone-like modes are played together, so only scored modes have winners and points.
        return new PlayerStats(
            MatchesPlayed: rows.Count,
            Wins: rows.Count(r => scored.Contains(r.Mode) && r.Placement == 1),
            TotalPoints: rows.Where(r => scored.Contains(r.Mode)).Sum(r => r.FinalScore));
    }

    private async Task EnsureUsernameFreeAsync(string username, CancellationToken cancellationToken)
    {
        var key = Username.ToKey(username);
        if (await db.Users.AnyAsync(u => u.NormalizedUsername == key, cancellationToken))
        {
            throw UsernameTaken();
        }
    }

    private async Task SaveAsync(string username, CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two sign-ups can race for the same name; the unique index stops the second one.
            db.ChangeTracker.Clear();
            var key = Username.ToKey(username);
            if (await db.Users.AnyAsync(u => u.NormalizedUsername == key, cancellationToken))
            {
                throw UsernameTaken();
            }

            throw;
        }
    }

    private static GameRuleException UsernameTaken() =>
        new(ErrorCodes.UsernameTaken, "That user name is taken. Try another one.");

    private static AccountRecord? ToRecord(UserEntity? user) =>
        user is { Username: not null, PasswordHash: not null }
            ? new AccountRecord(
                user.Id,
                user.Username,
                user.PasswordHash,
                user.Nickname,
                user.Avatar,
                new DateTimeOffset(DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc)))
            : null;
}
