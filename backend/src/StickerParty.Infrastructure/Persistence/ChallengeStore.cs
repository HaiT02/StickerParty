using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Compositions;

namespace StickerParty.Infrastructure.Persistence;

public sealed class ChallengeStore(StickerPartyDbContext db) : IChallengeStore
{
    public async Task<IReadOnlyList<ChallengeEntry>> GetEntriesAsync(DateOnly day, Guid viewerId, int take, CancellationToken cancellationToken)
    {
        var rows = await Query(viewerId)
            .Where(r => r.Entry.Day == day)
            .OrderByDescending(r => r.Likes)
            .ThenBy(r => r.Entry.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);
        return rows.Select(ToEntry).ToList();
    }

    public Task<int> CountEntriesAsync(DateOnly day, CancellationToken cancellationToken) =>
        db.ChallengeEntries.CountAsync(e => e.Day == day, cancellationToken);

    public async Task<ChallengeEntry?> FindEntryAsync(Guid entryId, Guid viewerId, CancellationToken cancellationToken)
    {
        var row = await Query(viewerId).SingleOrDefaultAsync(r => r.Entry.Id == entryId, cancellationToken);
        return row is null ? null : ToEntry(row);
    }

    public async Task<ChallengeEntry?> FindEntryByAsync(DateOnly day, Guid userId, CancellationToken cancellationToken)
    {
        var row = await Query(userId).SingleOrDefaultAsync(r => r.Entry.Day == day && r.Entry.UserId == userId, cancellationToken);
        return row is null ? null : ToEntry(row);
    }

    public async Task<bool> AddEntryAsync(Guid id, DateOnly day, Guid userId, string nickname, string avatar, Composition composition, DateTimeOffset createdAt, CancellationToken cancellationToken)
    {
        if (await db.ChallengeEntries.AnyAsync(e => e.Day == day && e.UserId == userId, cancellationToken))
        {
            return false;
        }

        db.ChallengeEntries.Add(new ChallengeEntryEntity
        {
            Id = id,
            Day = day,
            UserId = userId,
            Nickname = nickname,
            Avatar = avatar,
            CompositionJson = JsonSerializer.Serialize(composition, JsonDefaults.Options),
            CreatedAt = createdAt.UtcDateTime,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // Two entries sent at once: the unique index kept the first.
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task SetLikeAsync(Guid entryId, Guid userId, bool liked, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var existing = await db.ChallengeLikes.FindAsync([entryId, userId], cancellationToken);
        if (liked == existing is not null)
        {
            return;
        }

        if (liked)
        {
            db.ChallengeLikes.Add(new ChallengeLikeEntity { EntryId = entryId, UserId = userId, CreatedAt = now.UtcDateTime });
        }
        else
        {
            db.ChallengeLikes.Remove(existing!);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (liked)
        {
            // Liked twice at once; one like is enough.
            db.ChangeTracker.Clear();
        }
    }

    private IQueryable<EntryRow> Query(Guid viewerId) =>
        db.ChallengeEntries
            .AsNoTracking()
            .Select(e => new EntryRow { Entry = e, Likes = e.Likes.Count, LikedByViewer = e.Likes.Any(l => l.UserId == viewerId) });

    private static ChallengeEntry ToEntry(EntryRow row) =>
        new(
            row.Entry.Id,
            row.Entry.Day,
            row.Entry.UserId,
            row.Entry.Nickname,
            row.Entry.Avatar,
            JsonSerializer.Deserialize<Composition>(row.Entry.CompositionJson, JsonDefaults.Options) ?? Composition.Empty,
            new DateTimeOffset(DateTime.SpecifyKind(row.Entry.CreatedAt, DateTimeKind.Utc)),
            row.Likes,
            row.LikedByViewer);

    // A class with settable members (not a positional record) so EF Core can sort and filter on it.
    private sealed class EntryRow
    {
        public required ChallengeEntryEntity Entry { get; init; }

        public int Likes { get; init; }

        public bool LikedByViewer { get; init; }
    }
}
