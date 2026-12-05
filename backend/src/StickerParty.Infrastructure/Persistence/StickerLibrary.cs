using Microsoft.EntityFrameworkCore;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Stickers;

namespace StickerParty.Infrastructure.Persistence;

public sealed class StickerLibrary(StickerPartyDbContext db) : IStickerLibrary
{
    public async Task<IReadOnlyList<StickerDefinition>> SearchAsync(string? search, string? category, CancellationToken cancellationToken)
    {
        // The sticker table is small, so filtering in memory keeps the search
        // case-insensitive and identical on PostgreSQL and SQLite.
        var stickers = await db.StickerAssets
            .AsNoTracking()
            .OrderBy(s => s.Category)
            .ThenBy(s => s.Name)
            .ToListAsync(cancellationToken);

        var term = search?.Trim();

        return stickers
            .Where(s => string.IsNullOrWhiteSpace(category) || string.Equals(s.Category, category, StringComparison.OrdinalIgnoreCase))
            .Where(s => string.IsNullOrEmpty(term) ||
                        s.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        s.Keywords.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        s.Category.Contains(term, StringComparison.OrdinalIgnoreCase))
            .Select(s => new StickerDefinition(s.Id, s.Name, s.Category, s.AssetPath, s.Emoji, s.Keywords))
            .ToList();
    }
}
