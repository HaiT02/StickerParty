using StickerParty.Domain.Matches;
using StickerParty.Domain.Rooms;
using StickerParty.Domain.Stickers;

namespace StickerParty.Domain.Abstractions;

/// <summary>
/// Port for persistent storage. Live room state stays in memory; this stores guests,
/// rooms and completed matches. Implemented in the Infrastructure project.
/// </summary>
public interface IGameArchive
{
    Task SaveGuestAsync(Guid userId, string nickname, string avatar, DateTimeOffset createdAt, CancellationToken cancellationToken);

    /// <summary>
    /// Makes sure the player in a valid token has a user row. A guest's row is made again from the
    /// token (the database may have been reset); an account cannot be, so false means it is gone.
    /// </summary>
    Task<bool> EnsureUserAsync(Guid userId, string nickname, string avatar, bool isAccount, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>Updates nickname and avatar. Returns false when the guest does not exist.</summary>
    Task<bool> UpdateGuestAsync(Guid userId, string nickname, string avatar, CancellationToken cancellationToken);

    Task SaveRoomAsync(Guid roomId, string code, Guid hostUserId, RoomSettings settings, DateTimeOffset createdAt, CancellationToken cancellationToken);

    Task SaveRoomPlayerAsync(Guid roomId, Guid userId, bool isHost, DateTimeOffset joinedAt, CancellationToken cancellationToken);

    Task UpdateRoomSettingsAsync(Guid roomId, RoomSettings settings, CancellationToken cancellationToken);

    Task SaveCompletedMatchAsync(CompletedMatch match, CancellationToken cancellationToken);

    Task<IReadOnlyList<MatchSummary>> GetRecentMatchesAsync(Guid roomId, int take, CancellationToken cancellationToken);
}

public interface IStickerLibrary
{
    Task<IReadOnlyList<StickerDefinition>> SearchAsync(string? search, string? category, CancellationToken cancellationToken);
}
