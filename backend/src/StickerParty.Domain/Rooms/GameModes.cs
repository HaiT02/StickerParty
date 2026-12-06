namespace StickerParty.Domain.Rooms;

public enum GameMode
{
    /// <summary>Everyone answers the same prompt, then votes.</summary>
    Competitive,

    /// <summary>Players take turns adding to one shared picture.</summary>
    Telephone,

    /// <summary>Everyone finishes the same half-made scene, then votes.</summary>
    CompleteThePicture,

    /// <summary>Everyone dresses up the same character for a theme, then votes.</summary>
    StickerFashion,

    /// <summary>Everyone copies a picture they only see for a few seconds, then votes for the best copy.</summary>
    KnockOff,

    /// <summary>Everyone makes a poster, cover or ad for the same theme, then votes.</summary>
    PosterBattle,

    /// <summary>Everyone gets a different secret prompt, then guesses the others' prompts.</summary>
    SecretPrompt,

    /// <summary>Players make the head, body and legs of creatures without seeing the other parts.</summary>
    ExquisiteStickers,

    /// <summary>Telephone where every turn takes something away and adds two new things.</summary>
    MissingPiece,

    /// <summary>Two players get opposite sides ("Cats vs Dogs"), the others vote for the winner of each duel.</summary>
    Versus,

    /// <summary>A story that alternates between pictures and short written continuations.</summary>
    Story,

    /// <summary>
    /// No timer and no votes: make whatever you want, alone or side by side with friends. Each picture
    /// is shown when everyone is done, and the host decides when to make another or stop.
    /// </summary>
    Solo,
}

/// <summary>How a mode runs. Modes that share a flow share most of their rules.</summary>
public enum MatchFlow
{
    /// <summary>Everyone creates at the same time, then votes or guesses, round after round.</summary>
    Rounds,

    /// <summary>One shared picture passes from player to player.</summary>
    Chain,

    /// <summary>Everyone creates one part of a creature at a time, then the creatures are revealed.</summary>
    Sections,
}

public static class GameModes
{
    public static MatchFlow FlowOf(GameMode mode) => mode switch
    {
        GameMode.Telephone or GameMode.MissingPiece or GameMode.Story => MatchFlow.Chain,
        GameMode.ExquisiteStickers => MatchFlow.Sections,
        _ => MatchFlow.Rounds,
    };

    /// <summary>Modes with points and a winner. The others are about the reveal.</summary>
    public static bool IsScored(GameMode mode) => FlowOf(mode) == MatchFlow.Rounds && mode != GameMode.Solo;

    /// <summary>Modes without timers: a picture is finished when its maker says so.</summary>
    public static bool IsUntimed(GameMode mode) => mode == GameMode.Solo;

    /// <summary>
    /// Modes that start from a prompt. Complete the Picture and Knock-Off start from a picture instead,
    /// so there is nothing for players to write.
    /// </summary>
    /// Solo only offers an idea, so there is nothing to write first either.
    public static bool UsesPrompts(GameMode mode) => mode is not (GameMode.CompleteThePicture or GameMode.KnockOff or GameMode.Solo);

    /// <summary>
    /// Fewest players a mode needs: a Versus duel needs someone else to judge it, and Solo can be
    /// played alone.
    /// </summary>
    public static int MinPlayers(GameMode mode) => mode switch
    {
        GameMode.Versus => 3,
        GameMode.Solo => 1,
        _ => RoomSettings.MinPlayers,
    };

    public static IReadOnlyList<GameMode> Scored { get; } = Enum.GetValues<GameMode>().Where(IsScored).ToArray();
}
