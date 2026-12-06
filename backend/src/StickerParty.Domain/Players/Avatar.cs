using StickerParty.Domain.Stickers;

namespace StickerParty.Domain.Players;

/// <summary>A character a player can pick, with a short description of what it looks like.</summary>
public sealed record AvatarDefinition(string Id, string Name, string Description, string AssetPath);

/// <summary>
/// The characters a guest picks on the start screen. Most are shoulders-up portraits drawn for
/// this purpose (people, animals, robots and creatures) and served from /avatars. The first
/// characters were bundled sticker art; they stay valid so saved profiles and accounts keep working.
/// </summary>
public static class Avatar
{
    public const int MaxLength = 32;

    /// <summary>The original characters, which reuse the sticker drawings under /stickers.</summary>
    public static IReadOnlyList<string> StickerCharacters { get; } =
    [
        "cat", "frog", "alien", "ghost", "smiley", "sunglasses", "donut", "pizza",
        "rocket", "cactus", "banana", "ice-cream", "sun", "cloud", "star", "flower",
    ];

    public static IReadOnlyList<AvatarDefinition> Characters { get; } =
    [
        Portrait("gap-tooth-kid", "Gap-Tooth Kid", "A kid with a ginger bob, freckles, a paper crown and a gap in their grin."),
        Portrait("dj-sloth", "DJ Sloth", "A sleepy sloth in big headphones and a gold chain."),
        Portrait("starry-hijab", "Starry Hijab", "A lavender hijab dotted with stars, and giant round glasses."),
        Portrait("toaster-bot", "Toaster Bot", "A robot toaster with two slices of toast popping out of its head."),
        Portrait("afro-pick", "Afro Pick", "A big cloud of coily hair with a comb parked in it, and gold hoops."),
        Portrait("pocket-dragon", "Pocket Dragon", "A small green dragon with stubby wings, puffing smoke rings."),
        Portrait("knitting-nana", "Knitting Nana", "A silver bun with knitting needles, cat-eye glasses on a chain and pearls."),
        Portrait("bow-tie-beard", "Bow-Tie Beard", "An orange turban, a full beard and a polka-dot bow tie."),
        Portrait("octo-painter", "Octo Painter", "An octopus in a red beret, waving a paintbrush."),
        Portrait("speedy-wheels", "Speedy Wheels", "A wheelchair racer in a sweatband, with streamers on the push handles."),
        Portrait("bubblegum-braids", "Bubblegum Braids", "Box braids with bright beads, blowing a big bubblegum bubble."),
        Portrait("one-eye-wonder", "One-Eye Wonder", "A pink monster with one big eye, three wiggly hairs and a bow."),
        Portrait("shiny-grandpa", "Shiny Grandpa", "Bald and shiny with a star sticker on top, a white moustache and a hearing aid."),
        Portrait("bookish-fox", "Bookish Fox", "A fox with reading glasses on its snout and a stripy scarf."),
        Portrait("big-specs", "Big Specs", "A bowl cut, enormous glasses, a pencil behind the ear and a pocket full of pens."),
        Portrait("sunflower-smile", "Sunflower Smile", "Vitiligo patches, short curls and a sunflower tucked behind the ear."),
        Portrait("telly-bot", "Telly Bot", "A retro TV robot with rabbit-ear antennas and pixel heart eyes."),
        Portrait("paper-pirate", "Paper Pirate", "A folded newspaper hat, an eye patch, a gold tooth and a stripy shirt."),
        Portrait("tiny-tot", "Tiny Tot", "A baby with a single curl, a pacifier and a duck on the bib."),
        Portrait("chilly-penguin", "Chilly Penguin", "A penguin in pink earmuffs and a stripy scarf."),
        Portrait("rainbow-mohawk", "Rainbow Mohawk", "A rainbow mohawk, freckles, a nose ring and a cheeky wink."),
        Portrait("paint-splash", "Paint Splash", "Locs piled up high with a paintbrush, paint on the cheek and a cochlear implant."),
        Portrait("mushroom-sprite", "Mushroom Sprite", "A little sprite under a spotty mushroom cap, with a snail riding on top."),
        Portrait("sleepy-hoodie", "Sleepy Hoodie", "A yawning teen in a pink hoodie with cat ears."),
        Portrait("beard-garden", "Beard Garden", "A green beanie and a giant ginger beard with daisies and a ladybird in it."),
        Portrait("snowy-yeti", "Snowy Yeti", "A fluffy yeti catching snowflakes on its tongue."),
        Portrait("space-buns", "Space Buns", "Two space buns with sparkles and a plaster on the nose."),
        .. StickerCharacters.Select(FromSticker),
    ];

    public static IReadOnlyList<string> All { get; } = Characters.Select(c => c.Id).ToList();

    private static readonly Dictionary<string, AvatarDefinition> ById =
        Characters.ToDictionary(c => c.Id, StringComparer.Ordinal);

    public static bool IsKnown(string? id) => id is not null && ById.ContainsKey(id);

    public static AvatarDefinition? Find(string id) => ById.GetValueOrDefault(id);

    /// <summary>A stable avatar for a player who has not picked one (for example an old token).</summary>
    public static string DefaultFor(Guid userId)
    {
        var bucket = (uint)userId.GetHashCode() % (uint)All.Count;
        return All[(int)bucket];
    }

    /// <summary>Returns the chosen avatar, a default when none was given, or throws for an unknown one.</summary>
    public static string Normalize(string? id, Guid userId)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return DefaultFor(userId);
        }

        var trimmed = id.Trim();
        return IsKnown(trimmed)
            ? trimmed
            : throw new GameRuleException(ErrorCodes.InvalidAvatar, "That character does not exist. Pick another one.");
    }

    private static AvatarDefinition Portrait(string id, string name, string description) =>
        new(id, name, description, $"/avatars/{id}.svg");

    private static AvatarDefinition FromSticker(string id)
    {
        var sticker = StickerCatalog.Find(id)
            ?? throw new InvalidOperationException($"Avatar '{id}' needs a drawn sticker.");
        return new(id, sticker.Name, $"The {sticker.Name.ToLowerInvariant()} sticker.", sticker.AssetPath!);
    }
}
