namespace StickerParty.Domain.Prompts;

/// <summary>The prompt decks. Most modes use the general deck; a few have themed ones.</summary>
public enum PromptKind
{
    General,
    Poster,
    Fashion,
    Creature,
}

public interface IPromptSource
{
    /// <summary>The next prompt from the general deck.</summary>
    string Next();

    /// <summary>The next prompt from a themed deck. Sources without themed decks use the general one.</summary>
    string Next(PromptKind kind) => Next();
}

/// <summary>Deals prompts in a random order without repeats until a deck runs out.</summary>
public sealed class ShuffledPromptDeck : IPromptSource
{
    private readonly Random _random;
    private readonly IReadOnlyList<string> _general;
    private readonly Dictionary<PromptKind, Queue<string>> _queues = [];

    public ShuffledPromptDeck(Random random, IReadOnlyList<string>? prompts = null)
    {
        _random = random;
        _general = prompts is { Count: > 0 } ? prompts : BuiltInPrompts.All;
    }

    public string Next() => Next(PromptKind.General);

    public string Next(PromptKind kind)
    {
        if (!_queues.TryGetValue(kind, out var queue))
        {
            queue = new Queue<string>();
            _queues[kind] = queue;
        }

        if (queue.Count == 0)
        {
            var shuffled = (kind == PromptKind.General ? _general : BuiltInPrompts.For(kind)).ToArray();
            _random.Shuffle(shuffled);
            foreach (var prompt in shuffled)
            {
                queue.Enqueue(prompt);
            }
        }

        return queue.Dequeue();
    }
}

public static class BuiltInPrompts
{
    public static IReadOnlyList<string> For(PromptKind kind) => kind switch
    {
        PromptKind.Poster => Posters,
        PromptKind.Fashion => Fashion,
        PromptKind.Creature => Creatures,
        _ => All,
    };

    public static IReadOnlyList<string> All { get; } =
    [
        "Your Monday morning mood",
        "The worst possible wedding cake",
        "A superhero with a useless power",
        "What your pet does when you're not home",
        "The new school mascot",
        "An album cover for a band of vegetables",
        "Your group chat at 3 a.m.",
        "A dating profile for a ghost",
        "The world's most boring theme park",
        "What really happened to the last slice of pizza",
        "A motivational poster nobody asked for",
        "The weather forecast on Mars",
        "Your dream vacation gone wrong",
        "A new holiday everyone should celebrate",
        "The CEO of a cat company",
        "A breakfast that is way too extra",
        "When the Wi-Fi goes down",
        "The final boss of a cooking game",
        "A secret meeting of houseplants",
        "Your face when the teacher says 'group project'",
        "A movie poster for 'Attack of the Donuts'",
        "The most dramatic way to say hello",
        "What the moon does on its day off",
        "A frog's first day at a new job",
        "An awkward family photo",
        "The perfect excuse for being late",
        "A haunted coffee shop",
        "Your phone after 2% battery",
        "A royal portrait of a banana",
        "The loudest library ever",
        "Aliens trying to blend in at a party",
        "A cozy evening that gets out of hand",
        "Summer in one picture",
        "The tiniest disaster",
        "Rock band made of breakfast foods",
        "When you finally fix the bug",
    ];

    /// <summary>Poster Battle: posters, covers and ads.</summary>
    public static IReadOnlyList<string> Posters { get; } =
    [
        "The worst possible horror movie poster",
        "An ad for a cereal nobody can resist",
        "The poster for a very boring action movie",
        "The cover of a video game about doing taxes",
        "A travel ad for the Moon",
        "A 'lost cat' poster (the cat is totally fine)",
        "A romantic comedy about two houseplants",
        "An ad for a gadget that does nothing",
        "The poster for the school science fair",
        "A campaign poster for a cat running for mayor",
        "The sequel nobody asked for",
        "A summer blockbuster starring a banana",
        "The album cover for a grandma metal band",
        "An ad for a gym for ghosts",
        "A wanted poster for the office thief who eats everyone's lunch",
        "A nature documentary about a very lazy dog",
    ];

    /// <summary>Sticker Fashion: outfit themes.</summary>
    public static IReadOnlyList<string> Fashion { get; } =
    [
        "Dress like a billionaire",
        "The worst superhero outfit",
        "Ready for a job interview",
        "Apocalypse survivor",
        "Going to a royal wedding",
        "First day at the beach",
        "Rock star on tour",
        "Secret agent in disguise",
        "Dressed for a snowstorm",
        "Off to space camp",
        "The fanciest pirate",
        "Grandma's favourite outfit",
        "Winning the school talent show",
        "Ready for a very muddy festival",
        "A wizard who just woke up",
        "Dressed to impress on a first date",
    ];

    /// <summary>Exquisite Stickers: what the creatures are.</summary>
    public static IReadOnlyList<string> Creatures { get; } =
    [
        "A creature that lives in your fridge",
        "The monster under the bed",
        "A pet from outer space",
        "The new school mascot",
        "A dragon on holiday",
        "The guardian of the Wi-Fi",
        "A beast made of breakfast",
        "A very polite monster",
        "The ruler of the pond",
        "A robot on its day off",
        "A forest spirit with a secret",
        "The creature from the lost-and-found box",
        "A superhero's sidekick",
        "The world's fluffiest villain",
    ];
}
