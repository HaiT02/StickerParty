namespace StickerParty.Domain.Rooms;

/// <summary>Fixed timings that are not host settings.</summary>
public static class GameTiming
{
    /// <summary>How long round results are shown before the next round starts.</summary>
    public static readonly TimeSpan RoundResults = TimeSpan.FromSeconds(12);

    /// <summary>Delay between each step of the Sticker Telephone reveal.</summary>
    public static readonly TimeSpan RevealStep = TimeSpan.FromSeconds(6);

    /// <summary>How long a disconnected host keeps the host role before it moves on.</summary>
    public static readonly TimeSpan HostReconnectGrace = TimeSpan.FromSeconds(20);

    /// <summary>Players disconnected this long are removed while the room is in the lobby.</summary>
    public static readonly TimeSpan LobbyDisconnectTimeout = TimeSpan.FromSeconds(60);

    /// <summary>A room with nobody connected for this long is closed.</summary>
    public static readonly TimeSpan AbandonedRoomTimeout = TimeSpan.FromMinutes(10);

    /// <summary>Upper bound for the number of turns in one Sticker Telephone chain.</summary>
    public const int MaxTelephoneTurns = 24;

    /// <summary>Delay between each creature of the Exquisite Stickers reveal.</summary>
    public static readonly TimeSpan CreatureRevealStep = TimeSpan.FromSeconds(8);

    /// <summary>Wrong prompts mixed in with the real ones in Secret Prompt, so guessing is not too easy.</summary>
    public const int SecretPromptDecoys = 2;

    /// <summary>Missing Piece: how many things each turn must take away and add.</summary>
    public const int MissingPieceRemove = 1;

    public const int MissingPieceAdd = 2;

    /// <summary>Story Mode: the longest a writing turn lasts (writing is quicker than making a picture).</summary>
    public const int StoryWritingSeconds = 45;

    /// <summary>Story Mode: how long each written part may be.</summary>
    public const int MaxStoryTextLength = 120;

    /// <summary>The "3, 2, 1" every player sees when a match starts. The first timer starts after it.</summary>
    public static readonly TimeSpan StartCountdown = TimeSpan.FromSeconds(3);

    /// <summary>Solo: the most pictures in one match. The match ends after the last one.</summary>
    public const int MaxSoloPictures = 20;

    /// <summary>How long players get to write their own prompts before the first round.</summary>
    public const int PromptWritingSeconds = 45;

    /// <summary>How long Knock-Off shows the picture to copy: 15 seconds, or a third of a short round.</summary>
    public static TimeSpan KnockOffPeek(int creationSeconds) =>
        TimeSpan.FromSeconds(Math.Min(15, creationSeconds / 3));
}
