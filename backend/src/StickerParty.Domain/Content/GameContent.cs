using StickerParty.Domain.Compositions;
using StickerParty.Domain.Stickers;

namespace StickerParty.Domain.Content;

/// <summary>A half-made picture for Complete the Picture: players finish it.</summary>
public sealed record Scene(string Prompt, Composition Base);

/// <summary>Random game material that is not a prompt: scenes, characters, pictures to copy and sticker packs.</summary>
public interface IGameContent
{
    Scene NextScene();

    /// <summary>The character everyone dresses up in Sticker Fashion, as a picture.</summary>
    Composition NextModel();

    /// <summary>A random picture made of built-in stickers, for Knock-Off.</summary>
    Composition NextReference();

    /// <summary>A random set of built-in sticker ids.</summary>
    IReadOnlyList<string> StickerPack(int size);

    /// <summary>Returns the items in a random order.</summary>
    IReadOnlyList<T> Shuffle<T>(IEnumerable<T> items);
}

public sealed class RandomGameContent(Random random) : IGameContent
{
    private readonly Queue<Scene> _scenes = new();
    private readonly Queue<string> _models = new();

    public Scene NextScene() => Deal(_scenes, BuiltInScenes.All);

    public Composition NextModel()
    {
        var stickerId = Deal(_models, BuiltInScenes.Models);
        return new Composition(
        [
            new CompositionItem { Id = "model", Kind = CompositionItemKind.Sticker, StickerId = stickerId, X = 0.5, Y = 0.56, Scale = 2.3 },
        ]);
    }

    public Composition NextReference()
    {
        var stickers = StickerCatalog.BuiltIn.Where(s => s.AssetPath is not null).Select(s => s.Id).ToArray();
        var count = random.Next(4, 7);
        var picked = Shuffle(stickers).Take(count).ToList();

        // Spread the stickers over a grid so they do not all pile up in the middle.
        var cells = Shuffle(Enumerable.Range(0, 9)).Take(count).ToList();
        var items = picked
            .Select((stickerId, i) => new CompositionItem
            {
                Id = $"ref-{i + 1}",
                Kind = CompositionItemKind.Sticker,
                StickerId = stickerId,
                X = 0.2 + (cells[i] % 3 * 0.3) + Jitter(0.06),
                Y = 0.2 + (cells[i] / 3 * 0.3) + Jitter(0.05),
                Scale = Math.Round(0.8 + (random.NextDouble() * 0.9), 2),
                Rotation = Math.Round(Jitter(30)),
            })
            .ToList();
        return new Composition(items);
    }

    public IReadOnlyList<string> StickerPack(int size) =>
        Shuffle(StickerCatalog.BuiltIn.Select(s => s.Id)).Take(size).ToList();

    public IReadOnlyList<T> Shuffle<T>(IEnumerable<T> items)
    {
        var array = items.ToArray();
        random.Shuffle(array);
        return array;
    }

    private double Jitter(double amount) => ((random.NextDouble() * 2) - 1) * amount;

    private T Deal<T>(Queue<T> queue, IReadOnlyList<T> all)
    {
        if (queue.Count == 0)
        {
            foreach (var item in Shuffle(all))
            {
                queue.Enqueue(item);
            }
        }

        return queue.Dequeue();
    }
}

/// <summary>The hand-made starting pictures, built from the built-in stickers.</summary>
public static class BuiltInScenes
{
    /// <summary>Characters for Sticker Fashion.</summary>
    public static IReadOnlyList<string> Models { get; } =
        ["cat", "frog", "alien", "ghost", "smiley", "banana", "emoji-dog", "emoji-duck", "emoji-unicorn"];

    public static IReadOnlyList<Scene> All { get; } =
    [
        new("Who is having this picnic?", Picture(
            ("sun", 0.12, 0.16, 1.2, 0),
            ("pizza", 0.32, 0.82, 0.9, -10),
            ("banana", 0.55, 0.85, 0.8, 20),
            ("coffee", 0.78, 0.8, 0.8, 0))),
        new("What is coming out of this rocket?", Picture(
            ("rocket", 0.3, 0.55, 2.2, 35),
            ("cloud", 0.15, 0.88, 1.2, 0),
            ("star", 0.88, 0.15, 0.6, 0))),
        new("Who is playing tonight's big show?", Picture(
            ("music", 0.15, 0.18, 1, -15),
            ("star", 0.85, 0.14, 0.8, 10),
            ("lightning", 0.9, 0.5, 0.9, 15),
            ("music", 0.1, 0.6, 0.8, 10))),
        new("What is this ghost so scared of?", Picture(
            ("ghost", 0.2, 0.55, 1.6, -10),
            ("omg", 0.22, 0.18, 0.9, -8))),
        new("Who will wear this crown?", Picture(
            ("crown", 0.5, 0.16, 1.3, 0),
            ("trophy", 0.88, 0.8, 0.8, 0))),
        new("Who lives in this desert?", Picture(
            ("sun", 0.85, 0.15, 1.1, 0),
            ("cactus", 0.12, 0.72, 1.4, 0),
            ("cactus", 0.9, 0.8, 0.9, 0))),
        new("Throw the best birthday party", Picture(
            ("emoji-cake", 0.5, 0.78, 1.3, 0),
            ("emoji-tada", 0.12, 0.15, 0.9, -15),
            ("emoji-tada", 0.88, 0.15, 0.9, 15))),
        new("Whose googly eyes are these?", Picture(
            ("eyes", 0.5, 0.35, 1.5, 0))),
        new("Who is stuck in the storm?", Picture(
            ("cloud", 0.5, 0.15, 2, 0),
            ("lightning", 0.42, 0.42, 1, 10))),
        new("The alien just landed. What happens next?", Picture(
            ("alien", 0.75, 0.68, 1.2, 0),
            ("rocket", 0.2, 0.25, 1.3, -35))),
        new("What made this cat so famous?", Picture(
            ("cat", 0.5, 0.6, 1.6, 0),
            ("sunglasses", 0.5, 0.48, 0.9, 0))),
        new("Finish the world's tallest ice cream", Picture(
            ("ice-cream", 0.5, 0.75, 1.3, 0))),
    ];

    private static Composition Picture(params (string StickerId, double X, double Y, double Scale, double Rotation)[] stickers) =>
        new(stickers
            .Select((s, i) => new CompositionItem
            {
                Id = $"scene-{i + 1}",
                Kind = CompositionItemKind.Sticker,
                StickerId = s.StickerId,
                X = s.X,
                Y = s.Y,
                Scale = s.Scale,
                Rotation = s.Rotation,
            })
            .ToList());
}
