using StickerParty.Api.Gifs;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Compositions;
using StickerParty.Domain.Stickers;

namespace StickerParty.Api.Realtime;

/// <summary>Cleans a composition sent by a player before it reaches the game rules.</summary>
public static class CompositionInput
{
    /// <summary>
    /// Keeps only valid items with known stickers. Custom stickers point at uploaded pictures,
    /// which are all looked up in one query; GIFs must have come from a search on this server.
    /// </summary>
    public static async Task<Composition> SanitizeAsync(
        Composition? composition,
        ICustomStickerStore customStickers,
        IGifSearch gifs,
        CancellationToken cancellationToken)
    {
        var customIds = (composition?.Items ?? [])
            .Select(item => CustomImage.TryParseStickerId(item?.StickerId, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Take(Composition.MaxItems)
            .ToList();
        var existing = await customStickers.FindExistingImagesAsync(customIds, cancellationToken);

        return Composition.Sanitize(
            composition,
            stickerId => StickerCatalog.Contains(stickerId) ||
                (CustomImage.TryParseStickerId(stickerId, out var imageId) && existing.Contains(imageId)) ||
                (GiphySticker.TryParseStickerId(stickerId, out var giphyId) && gifs.IsKnown(giphyId)));
    }
}
