using StickerParty.Domain.Compositions;
using StickerParty.Domain.Rooms;
using StickerParty.Domain.Scoring;

namespace StickerParty.Domain.Matches;

/// <summary>Immutable record of a finished match, handed to persistence.</summary>
public sealed record CompletedMatch(
    Guid MatchId,
    Guid RoomId,
    string RoomCode,
    GameMode Mode,
    int RoundCount,
    DateTimeOffset StartedAt,
    DateTimeOffset EndedAt,
    IReadOnlyList<CompletedRound> Rounds,
    IReadOnlyList<CompletedSubmission> Submissions,
    IReadOnlyList<Vote> Votes,
    IReadOnlyList<Standing> Standings);

public sealed record CompletedRound(int RoundNumber, string Prompt);

/// <summary>
/// A competitive creation, or (in Sticker Telephone) one ordered contribution where
/// <see cref="RoundNumber"/> is the turn number.
/// </summary>
public sealed record CompletedSubmission(Guid Id, int RoundNumber, Guid UserId, Composition Composition, DateTimeOffset SubmittedAt);

/// <summary>Read model for the match history shown in the lobby.</summary>
public sealed record MatchSummary(Guid MatchId, GameMode Mode, int RoundCount, DateTimeOffset EndedAt, IReadOnlyList<Standing> Standings);
