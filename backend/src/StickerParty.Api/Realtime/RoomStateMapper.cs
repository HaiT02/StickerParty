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
        var flow = match is null ? (MatchFlow?)null : GameModes.FlowOf(match.Mode);
        var round = flow == MatchFlow.Rounds ? match!.CurrentRound : null;
        var chain = match?.Chain;
        var exquisite = match?.Exquisite;
        var creating = room.Phase == RoomPhase.Creating;
        var writing = room.Phase == RoomPhase.WritingPrompts;

        var players = room.Players
            .Select(p => new PlayerDto(
                p.Id,
                p.Nickname,
                p.Avatar,
                room.IsHost(p.Id),
                p.IsConnected,
                p.HasLeft,
                p.Score,
                HasSubmitted: (creating && ((round?.HasSubmitted(p.Id) ?? false) || (exquisite?.HasSubmitted(p.Id) ?? false))) ||
                    (writing && match!.HasWrittenPrompt(p.Id)),
                HasVoted: room.Phase == RoomPhase.Voting && round is not null &&
                    (round.IsSecret ? round.HasGuessedAll(p.Id) : round.IsVersus ? round.HasVotedAllDuels(p.Id) : round.HasVoted(p.Id)),
                IsActiveTurn: creating && chain is not null && chain.ActivePlayerId == p.Id,
                IsJudge: round is { IsVersus: true } && !round.IsCreator(p.Id)))
            .ToList();

        var competitive = round is not null ? MapCompetitive(room, match!, round, viewerId) : null;
        var telephone = chain is not null ? MapTelephone(room, chain, viewerId) : null;
        var creatures = exquisite is not null ? MapExquisite(room, exquisite, viewerId) : null;

        var showStandings = match is not null && GameModes.IsScored(match.Mode) &&
            room.Phase is RoomPhase.RoundResults or RoomPhase.MatchOver;

        return new RoomStateDto(
            room.Code,
            viewerId,
            room.HostId,
            RoomSettingsDto.From(room.Settings, includePrompts: room.IsHost(viewerId)),
            room.Phase,
            now,
            room.PhaseEndsAt,
            players,
            competitive,
            telephone,
            showStandings ? room.GetStandings().Select(StandingDto.From).ToList() : null,
            creatures,
            match?.Mode,
            writing ? MapPromptWriting(room, match!, viewerId) : null,
            // Only while the "3, 2, 1" is still running, so a player who joins later never sees it.
            match is not null && match.PlayStartsAt > now ? match.PlayStartsAt : null,
            match?.Studio is { } studio ? MapStudio(room, studio, viewerId) : null);
    }

    private static SoloStudioDto MapStudio(GameRoom room, SoloStudio studio, Guid viewerId)
    {
        var over = room.Phase == RoomPhase.MatchOver;
        var present = room.Players.Where(p => p.IsPresent).Select(p => p.Id).ToHashSet();

        var pictures = studio.Pictures
            .Where(p => !over || !p.Composition.IsEmpty)
            .Select(p =>
            {
                var working = studio.WorkingOn(p.Id).Where(present.Contains).ToList();
                var canEdit = p.CanEdit(viewerId);
                return new SoloPictureDto(
                    p.Id,
                    p.OwnerId,
                    NicknameOf(room, p.OwnerId),
                    p.Idea,
                    canEdit || working.Count > 0 || over ? p.Composition : null,
                    p.Version,
                    p.Helpers.ToList(),
                    p.MadeWith.ToList(),
                    working,
                    canEdit && !over,
                    studio.HasAsked(p.Id, viewerId) ? "pending" : studio.WasDeclined(p.Id, viewerId) ? "declined" : null,
                    p.StickerPack);
            })
            .ToList();

        var requests = studio.Requests
            .Where(r => studio.Find(r.PictureId)?.OwnerId == viewerId && room.FindPlayer(r.RequesterId) is { HasLeft: false })
            .Select(r => new HelpRequestDto(r.PictureId, r.RequesterId, NicknameOf(room, r.RequesterId)))
            .ToList();

        return new SoloStudioDto(
            over ? null : studio.ActivePictureOf(viewerId)?.Id,
            pictures,
            over ? [] : requests,
            GameTiming.MaxSoloPicturesPerPlayer);
    }

    private static PromptWritingDto MapPromptWriting(GameRoom room, Match match, Guid viewerId)
    {
        var writers = room.Players.Where(p => p.IsPresent).ToList();
        return new PromptWritingDto(
            match.WrittenPrompts.GetValueOrDefault(viewerId),
            writers.Count(p => match.HasWrittenPrompt(p.Id)),
            writers.Count,
            match.Mode == GameMode.Versus);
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
                .OrderByDescending(s => Score(round, s))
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
                        .OrderByDescending(s => Score(r, s))
                        .ThenBy(s => s.SubmittedAt)
                        .First();
                    return new HighlightDto(r.Number, r.PromptFor(best.AuthorId), ToDto(room, r, best, viewerId, revealAuthors: true));
                })
                .ToList()
            : [];

        // Knock-Off: the picture to copy is hidden for part of the creating phase, and shown again after.
        var showReference = room.Phase != RoomPhase.Creating || !round.IsReferenceHidden;

        return new CompetitiveStateDto(
            round.Number,
            match.Settings.Rounds,
            round.PromptFor(viewerId),
            yours is not null,
            yours is null ? null : round.Display(yours.Composition),
            submissions,
            round.VoteBy(viewerId)?.SubmissionId,
            highlights,
            round.Base.IsEmpty ? null : round.Base,
            showReference ? round.Reference : null,
            round.ReferenceVisibleUntil,
            round.StickerPack,
            room.Phase is RoomPhase.Voting or RoomPhase.RoundResults or RoomPhase.MatchOver ? round.PromptOptions : null,
            round is { Sides: { } sides, Duels: { } duels }
                ? new VersusDto(
                    sides.Left,
                    sides.Right,
                    round.SideOf(viewerId),
                    duels.Select(d => new DuelDto(
                        d.Number,
                        d.Has(viewerId),
                        !d.Has(viewerId) && round.VotableDuels.Contains(d),
                        round.DuelVoteBy(viewerId, d.Number)?.SubmissionId)).ToList())
                : null);
    }

    /// <summary>What ranks a creation: votes, or correct guesses in Secret Prompt.</summary>
    private static int Score(CompetitiveRound round, Submission submission) =>
        round.IsSecret ? round.CorrectGuessesFor(submission) : round.VotesFor(submission.Id);

    private static SubmissionDto ToDto(GameRoom room, CompetitiveRound round, Submission submission, Guid viewerId, bool revealAuthors) =>
        new(
            submission.Id,
            round.Display(submission.Composition),
            submission.AuthorId == viewerId,
            revealAuthors ? submission.AuthorId : null,
            revealAuthors ? NicknameOf(room, submission.AuthorId) : null,
            revealAuthors ? Score(round, submission) : null,
            revealAuthors ? round.PointsAwarded.GetValueOrDefault(submission.AuthorId) : null,
            round.IsSecret ? round.GuessBy(viewerId, submission.Id)?.Option : null,
            (round.IsSecret && (revealAuthors || submission.AuthorId == viewerId)) || round.IsVersus ? round.PromptFor(submission.AuthorId) : null,
            round.DuelOf(submission.AuthorId)?.Number,
            round.SideOf(submission.AuthorId));

    private static TelephoneStateDto MapTelephone(GameRoom room, TelephoneChain chain, Guid viewerId)
    {
        var creating = room.Phase == RoomPhase.Creating;
        var activeId = creating ? chain.ActivePlayerId : (Guid?)null;
        var isYourTurn = activeId == viewerId;
        var revealing = room.Phase is RoomPhase.ChainReveal or RoomPhase.MatchOver;
        var startsFresh = chain.LatestComposition.IsEmpty;

        // Only the first contributor sees the prompt; later players only see the previous picture.
        // In Story Mode each turn only sees the part just before it.
        var prompt = revealing || (isYourTurn && startsFresh && !chain.IsStory) ? chain.Prompt : null;

        var links = revealing
            ? chain.Links
                .Take(chain.RevealedCount)
                .Select(l => new ChainLinkDto(l.TurnNumber, l.PlayerId, NicknameOf(room, l.PlayerId), l.Composition, l.Skipped, l.Text))
                .ToList()
            : [];

        StoryTurnDto? story = null;
        if (chain.IsStory)
        {
            story = isYourTurn
                ? new StoryTurnDto(
                    chain.IsTextTurn,
                    chain.IsTextTurn ? null : chain.StoryTextToIllustrate,
                    chain.IsTextTurn ? chain.StoryPictureToContinue : null,
                    chain.IsTextTurn && chain.StoryPictureToContinue is null ? chain.Prompt : null)
                : new StoryTurnDto(creating && chain.IsTextTurn, null, null, null);
        }

        return new TelephoneStateDto(
            chain.TurnIndex + 1,
            chain.TotalTurns,
            activeId,
            activeId is { } id ? NicknameOf(room, id) : null,
            isYourTurn,
            prompt,
            isYourTurn && !startsFresh && !chain.IsStory ? chain.LatestComposition : null,
            links,
            chain.Links.Count,
            isYourTurn ? chain.StickerPack : null,
            story);
    }

    private static ExquisiteStateDto MapExquisite(GameRoom room, ExquisiteGame game, Guid viewerId)
    {
        var creating = room.Phase == RoomPhase.Creating;
        var creature = creating ? game.CreatureFor(viewerId) : null;
        var yourPart = creature?.Parts[game.Step];

        var revealed = room.Phase is RoomPhase.ChainReveal or RoomPhase.MatchOver
            ? game.Creatures
                .Take(game.RevealedCount)
                .Select(c => new CreatureDto(
                    c.Number,
                    c.Theme,
                    c.Parts
                        .OfType<CreaturePart>()
                        .Select(p => new CreaturePartDto(ExquisiteGame.SectionNames[p.Section], p.PlayerId, NicknameOf(room, p.PlayerId), p.Composition, p.Skipped))
                        .ToList()))
                .ToList()
            : [];

        return new ExquisiteStateDto(
            game.Step + 1,
            game.TotalSteps,
            ExquisiteGame.SectionNames,
            creature is null ? null : ExquisiteGame.SectionNames[game.Step],
            creature?.Theme,
            yourPart is not null,
            yourPart?.Composition,
            creature is null ? null : game.PartAbove(viewerId),
            creature is null ? null : game.StickerPack,
            revealed,
            game.Creatures.Count);
    }

    private static string NicknameOf(GameRoom room, Guid playerId) =>
        room.FindPlayer(playerId)?.Nickname ?? "A former player";
}
