using StickerParty.Domain.Compositions;

namespace StickerParty.Domain.Abstractions;

/// <summary>A picture made for a day's Community Challenge.</summary>
/// <param name="LikedByViewer">Whether the player asking has liked it.</param>
public sealed record ChallengeEntry(
    Guid Id,
    DateOnly Day,
    Guid UserId,
    string Nickname,
    string Avatar,
    Composition Composition,
    DateTimeOffset CreatedAt,
    int Likes,
    bool LikedByViewer);

/// <summary>Port for the Community Challenge entries and likes. Implemented in the Infrastructure project.</summary>
public interface IChallengeStore
{
    /// <summary>A day's entries, most liked first (then oldest first).</summary>
    Task<IReadOnlyList<ChallengeEntry>> GetEntriesAsync(DateOnly day, Guid viewerId, int take, CancellationToken cancellationToken);

    Task<int> CountEntriesAsync(DateOnly day, CancellationToken cancellationToken);

    Task<ChallengeEntry?> FindEntryAsync(Guid entryId, Guid viewerId, CancellationToken cancellationToken);

    Task<ChallengeEntry?> FindEntryByAsync(DateOnly day, Guid userId, CancellationToken cancellationToken);

    /// <summary>Saves an entry. Returns false when the player already has one for that day.</summary>
    Task<bool> AddEntryAsync(Guid id, DateOnly day, Guid userId, string nickname, string avatar, Composition composition, DateTimeOffset createdAt, CancellationToken cancellationToken);

    /// <summary>Likes or un-likes an entry. Doing the same twice changes nothing.</summary>
    Task SetLikeAsync(Guid entryId, Guid userId, bool liked, DateTimeOffset now, CancellationToken cancellationToken);
}
