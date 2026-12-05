namespace StickerParty.Domain.Stickers;

/// <summary>
/// Metadata for a built-in sticker. Drawn stickers point to an SVG under /stickers,
/// emoji stickers are rendered as text.
/// </summary>
public sealed record StickerDefinition(string Id, string Name, string Category, string? AssetPath, string? Emoji, string Keywords);

/// <summary>The built-in sticker collection (reliable fallback that needs no external API).</summary>
public static class StickerCatalog
{
    public static IReadOnlyList<StickerDefinition> BuiltIn { get; } =
    [
        Svg("star", "Star", "Party", "gold shine favourite"),
        Svg("heart", "Heart", "Party", "love like cute"),
        Svg("crown", "Crown", "Party", "king queen royal winner"),
        Svg("sunglasses", "Sunglasses", "Party", "cool deal with it"),
        Svg("rocket", "Rocket", "Party", "space launch fast"),
        Svg("trophy", "Trophy", "Party", "win cup champion"),
        Svg("music", "Music notes", "Party", "song sing dance"),
        Svg("sun", "Happy sun", "Nature", "summer weather smile"),
        Svg("cloud", "Cloud", "Nature", "weather sky rain"),
        Svg("rainbow", "Rainbow", "Nature", "colour sky pride"),
        Svg("lightning", "Lightning", "Nature", "zap power storm"),
        Svg("flower", "Flower", "Nature", "plant spring daisy"),
        Svg("cactus", "Cactus", "Nature", "plant desert spiky"),
        Svg("fire", "Fire", "Nature", "hot flame lit"),
        Svg("cat", "Cat", "Animals", "kitty pet meow"),
        Svg("frog", "Frog", "Animals", "toad green ribbit"),
        Svg("ghost", "Ghost", "Faces", "boo spooky halloween"),
        Svg("alien", "Alien", "Faces", "ufo space martian"),
        Svg("smiley", "Smiley", "Faces", "happy smile face"),
        Svg("eyes", "Googly eyes", "Faces", "look stare watch"),
        Svg("pizza", "Pizza", "Food", "slice cheese italian"),
        Svg("donut", "Donut", "Food", "doughnut sweet sprinkles"),
        Svg("ice-cream", "Ice cream", "Food", "cone sweet summer"),
        Svg("coffee", "Coffee", "Food", "cup mug morning"),
        Svg("banana", "Banana", "Food", "fruit yellow"),
        Svg("speech", "Speech bubble", "Words", "say talk comic"),
        Svg("wow", "WOW!", "Words", "amazing burst comic"),
        Svg("lol", "LOL", "Words", "laugh funny"),
        Svg("omg", "OMG", "Words", "shock surprise"),
        Svg("arrow", "Doodle arrow", "Words", "point this here"),

        Emoji("emoji-joy", "Tears of joy", "\U0001F602", "laugh lol funny"),
        Emoji("emoji-cool", "Cool face", "\U0001F60E", "sunglasses cool"),
        Emoji("emoji-party", "Party face", "\U0001F973", "celebrate birthday"),
        Emoji("emoji-scream", "Scream", "\U0001F631", "shock scared"),
        Emoji("emoji-thinking", "Thinking", "\U0001F914", "hmm think"),
        Emoji("emoji-love", "Heart eyes", "\U0001F60D", "love crush"),
        Emoji("emoji-upside", "Upside down", "\U0001F643", "silly sarcasm"),
        Emoji("emoji-sleep", "Sleeping", "\U0001F634", "tired zzz"),
        Emoji("emoji-mindblown", "Mind blown", "\U0001F92F", "wow explode"),
        Emoji("emoji-eyes", "Eyes", "\U0001F440", "look see"),
        Emoji("emoji-thumbsup", "Thumbs up", "\U0001F44D", "ok yes good"),
        Emoji("emoji-100", "Hundred points", "\U0001F4AF", "perfect score"),
        Emoji("emoji-tada", "Party popper", "\U0001F389", "celebrate confetti"),
        Emoji("emoji-unicorn", "Unicorn", "\U0001F984", "magic fantasy"),
        Emoji("emoji-skull", "Skull", "\U0001F480", "dead lol spooky"),
        Emoji("emoji-clown", "Clown", "\U0001F921", "silly circus"),
        Emoji("emoji-dog", "Dog", "\U0001F436", "puppy pet woof"),
        Emoji("emoji-duck", "Duck", "\U0001F986", "bird quack"),
        Emoji("emoji-taco", "Taco", "\U0001F32E", "food mexican"),
        Emoji("emoji-cake", "Cake", "\U0001F382", "birthday sweet"),
    ];

    private static readonly Dictionary<string, StickerDefinition> ById =
        BuiltIn.ToDictionary(s => s.Id, StringComparer.Ordinal);

    public static bool Contains(string stickerId) => ById.ContainsKey(stickerId);

    public static StickerDefinition? Find(string stickerId) => ById.GetValueOrDefault(stickerId);

    private static StickerDefinition Svg(string id, string name, string category, string keywords) =>
        new(id, name, category, $"/stickers/{id}.svg", null, keywords);

    private static StickerDefinition Emoji(string id, string name, string emoji, string keywords) =>
        new(id, name, "Emoji", null, emoji, keywords);
}
