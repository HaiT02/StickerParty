using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using StickerParty.Domain;
using StickerParty.Domain.Abstractions;

namespace StickerParty.Infrastructure.Persistence;

public sealed class CustomStickerStore(StickerPartyDbContext db) : ICustomStickerStore
{
    public async Task<Guid> SaveImageAsync(Guid ownerUserId, byte[] data, string contentType, DateTimeOffset createdAt, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(data);
        var hash = Convert.ToHexString(SHA256.HashData(data));

        var existing = await db.UploadedImages
            .Where(i => i.OwnerUserId == ownerUserId && i.Sha256 == hash)
            .Select(i => (Guid?)i.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (existing is { } id)
        {
            return id;
        }

        var image = new UploadedImageEntity
        {
            Id = Guid.NewGuid(),
            OwnerUserId = ownerUserId,
            ContentType = contentType,
            Data = data,
            Sha256 = hash,
            CreatedAt = createdAt.UtcDateTime,
        };
        db.UploadedImages.Add(image);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return image.Id;
        }
        catch (DbUpdateException)
        {
            // The same picture was uploaded twice at once; the unique index kept one of them.
            db.ChangeTracker.Clear();
            return await db.UploadedImages
                .Where(i => i.OwnerUserId == ownerUserId && i.Sha256 == hash)
                .Select(i => i.Id)
                .SingleAsync(cancellationToken);
        }
    }

    public async Task<StoredImage?> GetImageAsync(Guid imageId, CancellationToken cancellationToken) =>
        await db.UploadedImages
            .AsNoTracking()
            .Where(i => i.Id == imageId)
            .Select(i => new StoredImage(i.Id, i.ContentType, i.Data, i.Sha256))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlySet<Guid>> FindExistingImagesAsync(IReadOnlyCollection<Guid> imageIds, CancellationToken cancellationToken)
    {
        if (imageIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var found = await db.UploadedImages
            .Where(i => imageIds.Contains(i.Id))
            .Select(i => i.Id)
            .ToListAsync(cancellationToken);
        return found.ToHashSet();
    }

    public async Task<IReadOnlyList<SavedSticker>> GetLibraryAsync(Guid userId, CancellationToken cancellationToken)
    {
        var rows = await db.SavedStickers
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderBy(s => s.CreatedAt)
            .Select(s => new { s.Id, s.ImageId, s.Name, s.CreatedAt })
            .ToListAsync(cancellationToken);

        return rows
            .Select(s => new SavedSticker(s.Id, s.ImageId, s.Name, new DateTimeOffset(DateTime.SpecifyKind(s.CreatedAt, DateTimeKind.Utc))))
            .ToList();
    }

    public async Task<SavedSticker> AddToLibraryAsync(Guid userId, Guid imageId, string name, DateTimeOffset createdAt, CancellationToken cancellationToken)
    {
        var count = await db.SavedStickers.CountAsync(s => s.UserId == userId, cancellationToken);
        if (count >= ICustomStickerStore.MaxSavedPerAccount)
        {
            throw new GameRuleException(
                ErrorCodes.StickerLibraryFull,
                $"You can keep {ICustomStickerStore.MaxSavedPerAccount} custom stickers. Delete one to add another.");
        }

        var sticker = new SavedStickerEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ImageId = imageId,
            Name = name,
            CreatedAt = createdAt.UtcDateTime,
        };
        db.SavedStickers.Add(sticker);
        await db.SaveChangesAsync(cancellationToken);
        return new SavedSticker(sticker.Id, imageId, name, createdAt);
    }

    public async Task<bool> RemoveFromLibraryAsync(Guid userId, Guid stickerId, CancellationToken cancellationToken)
    {
        // Only the library entry is removed. The picture stays, because finished matches may show it.
        var removed = await db.SavedStickers
            .Where(s => s.Id == stickerId && s.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
        return removed > 0;
    }
}
