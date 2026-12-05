using StickerParty.Domain.Compositions;
using StickerParty.Domain.Rooms;

namespace StickerParty.Domain.Matches;

public sealed record Submission(Guid Id, Guid AuthorId, Composition Composition, DateTimeOffset SubmittedAt);

public sealed record Vote(Guid VoterId, Guid SubmissionId, DateTimeOffset CreatedAt);

/// <summary>One competitive round: everyone answers the same prompt, then votes.</summary>
public sealed class CompetitiveRound
{
    private readonly Dictionary<Guid, Submission> _submissionsByAuthor = [];
    private readonly Dictionary<Guid, Vote> _votesByVoter = [];

    internal CompetitiveRound(int number, string prompt)
    {
        Number = number;
        Prompt = prompt;
    }

    public int Number { get; }

    public string Prompt { get; }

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

    internal void AddRound(CompetitiveRound round) => _rounds.Add(round);
}
