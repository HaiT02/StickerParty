using StickerParty.Api.Contracts;
using StickerParty.Domain.Matches;
using StickerParty.Domain.Rooms;

namespace StickerParty.Api.Realtime;

/// <summary>Builds the per-player view of a room. Caller must hold the room lock.</summary>
public static class RoomStateMapper
{
    public static IReadOnlyList<(Guid PlayerId, RoomStateDto State)> MapForEveryone(GameRoom room, DateTimeOffset now) =>
        room.Players
            .Where(p => !p.HasLeft)
            .Select(p => (p.Id, Map(room, p.Id, now)))
            .ToList();

    public static RoomStateDto Map(GameRoom room, Guid viewerId, DateTimeOffset now)
    {
        var match = room.CurrentMatch;
        var round = match?.CurrentRound;
        var chain = match?.Chain;

        var players = room.Players
            .Select(p => new PlayerDto(
                p.Id,
                p.Nickname,
                p.Avatar,
                room.IsHost(p.Id),
                p.IsConnected,
                p.HasLeft,
                p.Score,
                HasSubmitted: room.Phase == RoomPhase.Creating && round is not null && chain is null && round.HasSubmitted(p.Id),
                HasVoted: room.Phase == RoomPhase.Voting && round is not null && round.HasVoted(p.Id),
                IsActiveTurn: room.Phase == RoomPhase.Creating && chain is not null && chain.ActivePlayerId == p.Id))
            .ToList();

        var competitive = match is { Mode: GameMode.Competitive } && round is not null
            ? MapCompetitive(room, match, round, viewerId)
            : null;

        var telephone = chain is not null ? MapTelephone(room, chain, viewerId) : null;

        var showStandings = match is { Mode: GameMode.Competitive } &&
            room.Phase is RoomPhase.RoundResults or RoomPhase.MatchOver;

        return new RoomStateDto(
            room.Code,
            viewerId,
            room.HostId,
            RoomSettingsDto.From(room.Settings),
            room.Phase,
            now,
            room.PhaseEndsAt,
            players,
            competitive,
            telephone,
            showStandings ? room.GetStandings().Select(StandingDto.From).ToList() : null);
    }

    private static CompetitiveStateDto MapCompetitive(GameRoom room, Match match, CompetitiveRound round, Guid viewerId)
    {
        var yours = round.SubmissionBy(viewerId);
        var revealAuthors = room.Phase is RoomPhase.RoundResults or RoomPhase.MatchOver;

        IReadOnlyList<SubmissionDto> submissions = room.Phase switch
        {
            // Anonymous and in a stable random order (by random id) while voting.
            RoomPhase.Voting => round.Submissions
                .OrderBy(s => s.Id)
                .Select(s => ToDto(room, round, s, viewerId, revealAuthors: false))
                .ToList(),
            RoomPhase.RoundResults or RoomPhase.MatchOver => round.Submissions
                .OrderByDescending(s => round.VotesFor(s.Id))
                .ThenBy(s => s.SubmittedAt)
                .Select(s => ToDto(room, round, s, viewerId, revealAuthors: true))
                .ToList(),
            _ => [],
        };

        IReadOnlyList<HighlightDto> highlights = room.Phase == RoomPhase.MatchOver
            ? match.Rounds
                .Where(r => r.Submissions.Count > 0)
                .Select(r =>
                {
                    var best = r.Submissions
                        .OrderByDescending(s => r.VotesFor(s.Id))
                        .ThenBy(s => s.SubmittedAt)
                        .First();
                    return new HighlightDto(r.Number, r.Prompt, ToDto(room, r, best, viewerId, revealAuthors: true));
                })
                .ToList()
            : [];

        return new CompetitiveStateDto(
            round.Number,
            match.Settings.Rounds,
            round.Prompt,
            yours is not null,
            yours?.Composition,
            submissions,
            round.VoteBy(viewerId)?.SubmissionId,
            highlights);
    }

    private static SubmissionDto ToDto(GameRoom room, CompetitiveRound round, Submission submission, Guid viewerId, bool revealAuthors) =>
        new(
            submission.Id,
            submission.Composition,
            submission.AuthorId == viewerId,
            revealAuthors ? submission.AuthorId : null,
            revealAuthors ? NicknameOf(room, submission.AuthorId) : null,
            revealAuthors ? round.VotesFor(submission.Id) : null,
            revealAuthors ? round.PointsAwarded.GetValueOrDefault(submission.AuthorId) : null);

    private static TelephoneStateDto MapTelephone(GameRoom room, TelephoneChain chain, Guid viewerId)
    {
        var creating = room.Phase == RoomPhase.Creating;
        var activeId = creating ? chain.ActivePlayerId : (Guid?)null;
        var isYourTurn = activeId == viewerId;
        var revealing = room.Phase is RoomPhase.ChainReveal or RoomPhase.MatchOver;
        var startsFresh = chain.LatestComposition.IsEmpty;

        // Only the first contributor sees the prompt; later players only see the previous picture.
        var prompt = revealing || (isYourTurn && startsFresh) ? chain.Prompt : null;

        var links = revealing
            ? chain.Links
                .Take(chain.RevealedCount)
                .Select(l => new ChainLinkDto(l.TurnNumber, l.PlayerId, NicknameOf(room, l.PlayerId), l.Composition, l.Skipped))
                .ToList()
            : [];

        return new TelephoneStateDto(
            chain.TurnIndex + 1,
            chain.TotalTurns,
            activeId,
            activeId is { } id ? NicknameOf(room, id) : null,
            isYourTurn,
            prompt,
            isYourTurn && !startsFresh ? chain.LatestComposition : null,
            links,
            chain.Links.Count);
    }

    private static string NicknameOf(GameRoom room, Guid playerId) =>
        room.FindPlayer(playerId)?.Nickname ?? "A former player";
}
