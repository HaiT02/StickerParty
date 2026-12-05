namespace StickerParty.Domain.Prompts;

public interface IPromptSource
{
    string Next();
}

/// <summary>Deals prompts in a random order without repeats until the deck runs out.</summary>
public sealed class ShuffledPromptDeck : IPromptSource
{
    private readonly Random _random;
    private readonly IReadOnlyList<string> _prompts;
    private readonly Queue<string> _queue = new();

    public ShuffledPromptDeck(Random random, IReadOnlyList<string>? prompts = null)
    {
        _random = random;
        _prompts = prompts is { Count: > 0 } ? prompts : BuiltInPrompts.All;
    }

    public string Next()
    {
        if (_queue.Count == 0)
        {
            var shuffled = _prompts.ToArray();
            _random.Shuffle(shuffled);
            foreach (var prompt in shuffled)
            {
                _queue.Enqueue(prompt);
            }
        }

        return _queue.Dequeue();
    }
}

public static class BuiltInPrompts
{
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
}
