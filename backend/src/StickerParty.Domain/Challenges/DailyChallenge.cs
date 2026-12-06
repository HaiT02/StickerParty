using StickerParty.Domain.Prompts;

namespace StickerParty.Domain.Challenges;

/// <summary>
/// Community Challenge: one prompt a day (UTC) that anyone can make a picture for, without a room.
/// The prompt follows from the date alone, so every server and every player gets the same one.
/// </summary>
public static class DailyChallenge
{
    /// <summary>Most entries shown in a day's gallery.</summary>
    public const int GallerySize = 60;

    /// <summary>How many of yesterday's best pictures are shown.</summary>
    public const int PodiumSize = 3;

    private static readonly DateOnly Epoch = new(2026, 1, 1);

    // A fixed shuffle (fixed seed) of the general and poster prompts, so days do not follow the lists' order.
    private static readonly string[] Prompts = CreateOrder();

    public static DateOnly DayOf(DateTimeOffset now) => DateOnly.FromDateTime(now.UtcDateTime);

    public static string PromptFor(DateOnly day)
    {
        var index = (day.DayNumber - Epoch.DayNumber) % Prompts.Length;
        return Prompts[index < 0 ? index + Prompts.Length : index];
    }

    /// <summary>When the day's challenge closes and the next prompt starts (midnight UTC).</summary>
    public static DateTimeOffset EndsAt(DateOnly day) =>
        new(day.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);

    private static string[] CreateOrder()
    {
        var prompts = BuiltInPrompts.All.Concat(BuiltInPrompts.Posters).Distinct().ToArray();
        new Random(20261206).Shuffle(prompts);
        return prompts;
    }
}
