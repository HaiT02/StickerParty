using StickerParty.Domain.Compositions;
using StickerParty.Domain.Rooms;

namespace StickerParty.Domain.Matches;

public sealed record Submission(Guid Id, Guid AuthorId, Composition Composition, DateTimeOffset SubmittedAt);

public sealed record Vote(Guid VoterId, Guid SubmissionId, DateTimeOffset CreatedAt);

/// <summary>A Secret Prompt guess: which prompt <see cref="GuesserId"/> thinks a creation shows.</summary>
public sealed record Guess(Guid GuesserId, Guid SubmissionId, int Option, DateTimeOffset CreatedAt);

/// <summary>
/// One round of a round-based mode: everyone creates at the same time, then votes (or, in Secret
/// Prompt, guesses). The optional parts are what the modes add: a starting picture, a picture to
/// copy, a sticker pack, or a different secret prompt per player.
/// </summary>
public sealed class CompetitiveRound
{
    private readonly Dictionary<Guid, Submission> _submissionsByAuthor = [];
    private readonly Dictionary<Guid, Vote> _votesByVoter = [];
    private readonly Dictionary<(Guid Guesser, Guid Submission), Guess> _guesses = [];

    internal CompetitiveRound(int number, string prompt)
    {
        Number = number;
        Prompt = prompt;
    }

    public int Number { get; }

    /// <summary>The prompt everyone sees. In Secret Prompt it only names the round.</summary>
    public string Prompt { get; }

    /// <summary>Locked stickers everyone builds on (Complete the Picture, Sticker Fashion).</summary>
    public Composition Base { get; init; } = Composition.Empty;

    /// <summary>The picture to copy in Knock-Off.</summary>
    public Composition? Reference { get; init; }

    /// <summary>When the Knock-Off picture disappears.</summary>
    public DateTimeOffset? ReferenceVisibleUntil { get; init; }

    public bool IsReferenceHidden { get; internal set; }

    /// <summary>The only built-in stickers allowed this round, or null for all of them.</summary>
    public IReadOnlyList<string>? StickerPack { get; init; }

    /// <summary>Secret Prompt: each player's own prompt.</summary>
    public IReadOnlyDictionary<Guid, string>? SecretPrompts { get; init; }

    /// <summary>Secret Prompt: every prompt to choose from when guessing (the real ones plus a few decoys).</summary>
    public IReadOnlyList<string>? PromptOptions { get; init; }

    public bool IsSecret => SecretPrompts is not null;

    public IReadOnlyCollection<Guess> Guesses => _guesses.Values;

    /// <summary>The prompt a player works on.</summary>
    public string PromptFor(Guid playerId) =>
        SecretPrompts?.GetValueOrDefault(playerId) ?? Prompt;

    /// <summary>A creation as everyone sees it: the locked starting stickers with the player's own on top.</summary>
    public Composition Display(Composition composition) =>
        Base.IsEmpty ? composition : new Composition([.. Base.Items, .. composition.Items]);

    /// <summary>Secret Prompt: the option index of the prompt the creation really shows.</summary>
    public int CorrectOptionFor(Submission submission) =>
        PromptOptions is { } options ? options.ToList().IndexOf(PromptFor(submission.AuthorId)) : -1;

    public Guess? GuessBy(Guid guesserId, Guid submissionId) => _guesses.GetValueOrDefault((guesserId, submissionId));

    public int CorrectGuessesFor(Submission submission) =>
        _guesses.Values.Count(g => g.SubmissionId == submission.Id && g.Option == CorrectOptionFor(submission));

    /// <summary>True when the player has guessed every creation that is not theirs.</summary>
    public bool HasGuessedAll(Guid playerId) =>
        Submissions.Where(s => s.AuthorId != playerId).All(s => _guesses.ContainsKey((playerId, s.Id)));

    internal void AddGuess(Guess guess) => _guesses.Add((guess.GuesserId, guess.SubmissionId), guess);

    public IReadOnlyCollection<Submission> Submissions => _submissionsByAuthor.Values;

    public IReadOnlyCollection<Vote> Votes => _votesByVoter.Values;

    public IReadOnlyDictionary<Guid, int> PointsAwarded { get; private set; } = new Dictionary<Guid, int>();

    public bool HasSubmitted(Guid playerId) => _submissionsByAuthor.ContainsKey(playerId);

    public bool HasVoted(Guid playerId) => _votesByVoter.ContainsKey(playerId);

    public Submission? SubmissionBy(Guid playerId) => _submissionsByAuthor.GetValueOrDefault(playerId);

    public Submission? FindSubmission(Guid submissionId) =>
        _submissionsByAuthor.Values.FirstOrDefault(s => s.Id == submissionId);

    public Vote? VoteBy(Guid playerId) => _votesByVoter.GetValueOrDefault(playerId);

    public int VotesFor(Guid submissionId) => _votesByVoter.Values.Count(v => v.SubmissionId == submissionId);

    internal void AddSubmission(Submission submission) => _submissionsByAuthor.Add(submission.AuthorId, submission);

    internal void AddVote(Vote vote) => _votesByVoter.Add(vote.VoterId, vote);

    internal void SetPoints(IReadOnlyDictionary<Guid, int> points) => PointsAwarded = points;
}

/// <summary>One step in a Sticker Telephone chain.</summary>
public sealed record ChainLink(Guid Id, int TurnNumber, Guid PlayerId, Composition Composition, bool Skipped, DateTimeOffset CreatedAt);

/// <summary>Sticker Telephone: players take turns continuing one shared composition.</summary>
public sealed class TelephoneChain
{
    private readonly List<ChainLink> _links = [];

    internal TelephoneChain(string prompt, IReadOnlyList<Guid> turnOrder, int totalTurns)
    {
        Prompt = prompt;
        TurnOrder = turnOrder;
        TotalTurns = totalTurns;
    }

    public string Prompt { get; }

    public IReadOnlyList<Guid> TurnOrder { get; }

    public int TotalTurns { get; }

    /// <summary>Zero-based index of the current turn.</summary>
    public int TurnIndex { get; internal set; }

    public Guid ActivePlayerId => TurnOrder[TurnIndex % TurnOrder.Count];

    public IReadOnlyList<ChainLink> Links => _links;

    /// <summary>How many links are visible during the reveal.</summary>
    public int RevealedCount { get; internal set; }

    /// <summary>The only built-in stickers allowed this turn, or null for all of them.</summary>
    public IReadOnlyList<string>? StickerPack { get; internal set; }

    /// <summary>1-based lap around the table for the current turn.</summary>
    public int Lap => (TurnIndex / TurnOrder.Count) + 1;

    /// <summary>The composition the next player continues from.</summary>
    public Composition LatestComposition => _links.Count == 0 ? Composition.Empty : _links[^1].Composition;

    internal void AddLink(ChainLink link) => _links.Add(link);
}

public sealed class Match
{
    private readonly List<CompetitiveRound> _rounds = [];

    internal Match(Guid id, RoomSettings settings, DateTimeOffset startedAt)
    {
        Id = id;
        Settings = settings;
        StartedAt = startedAt;
    }

    public Guid Id { get; }

    /// <summary>Copy of the room settings at start; the match is not affected by later changes.</summary>
    public RoomSettings Settings { get; }

    public GameMode Mode => Settings.Mode;

    public DateTimeOffset StartedAt { get; }

    public DateTimeOffset? EndedAt { get; internal set; }

    public IReadOnlyList<CompetitiveRound> Rounds => _rounds;

    public CompetitiveRound? CurrentRound => _rounds.Count == 0 ? null : _rounds[^1];

    public TelephoneChain? Chain { get; internal set; }

    public ExquisiteGame? Exquisite { get; internal set; }

    internal void AddRound(CompetitiveRound round) => _rounds.Add(round);
}

/// <summary>One part of an Exquisite Stickers creature.</summary>
public sealed record CreaturePart(Guid Id, int Section, Guid PlayerId, Composition Composition, bool Skipped, DateTimeOffset CreatedAt);

public sealed class Creature
{
    private readonly CreaturePart?[] _parts;

    internal Creature(int number, string theme, int sections)
    {
        Number = number;
        Theme = theme;
        _parts = new CreaturePart?[sections];
    }

    public int Number { get; }

    public string Theme { get; }

    /// <summary>Head, body and legs, top to bottom. A part is null until its turn is over.</summary>
    public IReadOnlyList<CreaturePart?> Parts => _parts;

    internal void SetPart(CreaturePart part) => _parts[part.Section] = part;
}

/// <summary>
/// Exquisite Stickers: there is one creature per player. In each step everyone makes one part
/// (head, then body, then legs) of a different creature, seeing only the edge of the part above.
/// </summary>
public sealed class ExquisiteGame
{
    public static readonly IReadOnlyList<string> SectionNames = ["head", "body", "legs"];

    private readonly List<Creature> _creatures;

    internal ExquisiteGame(IReadOnlyList<Guid> players, IReadOnlyList<string> themes)
    {
        Players = players;
        _creatures = themes.Select((theme, i) => new Creature(i + 1, theme, SectionNames.Count)).ToList();
    }

    public IReadOnlyList<Guid> Players { get; }

    public IReadOnlyList<Creature> Creatures => _creatures;

    /// <summary>Zero-based step: which section everyone is making.</summary>
    public int Step { get; internal set; }

    public int TotalSteps => SectionNames.Count;

    /// <summary>How many creatures are visible during the reveal.</summary>
    public int RevealedCount { get; internal set; }

    /// <summary>The only built-in stickers allowed this step, or null for all of them.</summary>
    public IReadOnlyList<string>? StickerPack { get; internal set; }

    /// <summary>The creature a player works on in the current step, or null if they joined late.</summary>
    public Creature? CreatureFor(Guid playerId)
    {
        var index = Players.ToList().IndexOf(playerId);
        // Shifting by the step means nobody makes two parts of the same creature (with 3+ players).
        return index < 0 ? null : _creatures[(index + Step) % _creatures.Count];
    }

    public bool HasSubmitted(Guid playerId) => CreatureFor(playerId)?.Parts[Step] is not null;

    /// <summary>The part just above the one the player is making, so they can line theirs up.</summary>
    public Composition? PartAbove(Guid playerId) =>
        Step == 0 ? null : CreatureFor(playerId)?.Parts[Step - 1]?.Composition;
}
