namespace StickerParty.Domain.Abstractions;

public sealed record StoredImage(Guid Id, string ContentType, byte[] Data, string Sha256);

public sealed record SavedSticker(Guid Id, Guid ImageId, string Name, DateTimeOffset CreatedAt);

/// <summary>Port for uploaded pictures and the custom sticker libraries of accounts.</summary>
public interface ICustomStickerStore
{
    /// <summary>Most custom stickers one account can keep.</summary>
    const int MaxSavedPerAccount = 60;

    /// <summary>Stores a checked picture and returns its id. Uploading the same picture again returns the same id.</summary>
    Task<Guid> SaveImageAsync(Guid ownerUserId, byte[] data, string contentType, DateTimeOffset createdAt, CancellationToken cancellationToken);

    Task<StoredImage?> GetImageAsync(Guid imageId, CancellationToken cancellationToken);

    /// <summary>Which of the given picture ids exist.</summary>
    Task<IReadOnlySet<Guid>> FindExistingImagesAsync(IReadOnlyCollection<Guid> imageIds, CancellationToken cancellationToken);

    Task<IReadOnlyList<SavedSticker>> GetLibraryAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Adds a picture to the account's library. Throws when the library is full.</summary>
    Task<SavedSticker> AddToLibraryAsync(Guid userId, Guid imageId, string name, DateTimeOffset createdAt, CancellationToken cancellationToken);

    /// <summary>Removes a sticker from the library. Returns false when it does not exist or belongs to someone else.</summary>
    Task<bool> RemoveFromLibraryAsync(Guid userId, Guid stickerId, CancellationToken cancellationToken);
}
