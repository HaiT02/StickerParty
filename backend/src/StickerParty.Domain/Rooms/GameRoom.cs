using StickerParty.Domain.Compositions;
using StickerParty.Domain.Matches;
using StickerParty.Domain.Players;
using StickerParty.Domain.Prompts;
using StickerParty.Domain.Scoring;
using StickerParty.Domain.Stickers;

namespace StickerParty.Domain.Rooms;

public enum RoomPhase
{
    Lobby,
    Creating,
    Voting,
    RoundResults,
    ChainReveal,
    MatchOver,
}

/// <summary>
/// Aggregate root for a private room and its server-authoritative match state machine.
///
/// Competitive: Lobby → Creating → Voting → RoundResults → (next round …) → MatchOver
/// Telephone:   Lobby → Creating (one turn per player) … → ChainReveal → MatchOver
///
/// The class is not thread-safe. Callers must hold <see cref="SyncRoot"/> while
/// reading or changing it. Time is always passed in, which keeps the rules testable.
/// </summary>
public sealed class GameRoom
{
    private readonly List<Player> _players = [];
    private readonly IPromptSource _prompts;
    private CompletedMatch? _pendingCompletedMatch;

    public GameRoom(
        Guid id,
        string code,
        Guid hostId,
        string hostNickname,
        DateTimeOffset now,
        IPromptSource prompts,
        string? hostAvatar = null)
    {
        Id = id;
        Code = code;
        CreatedAt = now;
        LastActivityAt = now;
        _prompts = prompts;

        _players.Add(new Player(hostId, Nickname.Normalize(hostNickname), Avatar.Normalize(hostAvatar, hostId), now));
        HostId = hostId;
    }

    public object SyncRoot { get; } = new();

    public Guid Id { get; }

    public string Code { get; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset LastActivityAt { get; private set; }

    public Guid HostId { get; private set; }

    public RoomSettings Settings { get; private set; } = RoomSettings.Default;

    public RoomPhase Phase { get; private set; } = RoomPhase.Lobby;

    /// <summary>When the current phase ends automatically (server timer), if it has a timer.</summary>
    public DateTimeOffset? PhaseEndsAt { get; private set; }

    public Match? CurrentMatch { get; private set; }

    public IReadOnlyList<Player> Players => _players;

    public bool IsMatchRunning => Phase is RoomPhase.Creating or RoomPhase.Voting or RoomPhase.RoundResults or RoomPhase.ChainReveal;

    /// <summary>True when nobody belongs to the room any more.</summary>
    public bool IsEmpty => _players.TrueForAll(p => p.HasLeft);

    private IEnumerable<Player> ActivePlayers => _players.Where(p => !p.HasLeft);

    private IEnumerable<Player> PresentPlayers => _players.Where(p => p.IsPresent);

    public Player? FindPlayer(Guid playerId) => _players.Find(p => p.Id == playerId);

    public bool IsHost(Guid playerId) => HostId == playerId;

    public bool IsAbandoned(DateTimeOffset now) =>
        IsEmpty || (!_players.Exists(p => p.IsPresent) && now - LastActivityAt > GameTiming.AbandonedRoomTimeout);

    /// <summary>Returns the finished match once so it can be persisted.</summary>
    public CompletedMatch? TakeCompletedMatch()
    {
        var completed = _pendingCompletedMatch;
        _pendingCompletedMatch = null;
        return completed;
    }

    // ---------------------------------------------------------------- membership

    public Player Join(Guid userId, string nickname, DateTimeOffset now, string? avatar = null)
    {
        var name = Nickname.Normalize(nickname);
        var character = Avatar.Normalize(avatar, userId);

        if (ActivePlayers.Any(p => p.Id != userId && string.Equals(p.Nickname, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new GameRuleException(ErrorCodes.NicknameTaken, $"Someone in this room is already called \"{name}\".");
        }

        var existing = FindPlayer(userId);
        if (existing is not null)
        {
            // Re-joining (for example after a reload) keeps score and submissions.
            existing.Nickname = name;
            existing.Avatar = character;
            existing.HasLeft = false;
            Touch(now);
            return existing;
        }

        if (IsMatchRunning)
        {
            throw new GameRuleException(ErrorCodes.MatchInProgress, "A match is in progress. Try again when it has finished.");
        }

        if (ActivePlayers.Count() >= Settings.MaxPlayers)
        {
            throw new GameRuleException(ErrorCodes.RoomFull, "This room is full.");
        }

        var player = new Player(userId, name, character, now);
        _players.Add(player);
        Touch(now);
        return player;
    }

    public void Leave(Guid userId, DateTimeOffset now)
    {
        var player = RequireMember(userId);

        if (IsMatchRunning)
        {
            // Keep the player so their creations and votes stay valid until the match ends.
            player.HasLeft = true;
            player.MarkDisconnected(now);
        }
        else
        {
            _players.Remove(player);
        }

        if (HostId == userId)
        {
            TransferHost();
        }

        Touch(now);
        ReevaluateAfterPresenceChange(now);
    }

    public void SetConnected(Guid userId, bool connected, DateTimeOffset now)
    {
        var player = FindPlayer(userId);
        if (player is null)
        {
            return;
        }

        if (connected)
        {
            player.MarkConnected();
            player.HasLeft = false;
        }
        else
        {
            player.MarkDisconnected(now);
        }

        Touch(now);
        ReevaluateAfterPresenceChange(now);
    }

    // ---------------------------------------------------------------- host actions

    public void UpdateSettings(Guid requestedBy, RoomSettings settings, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(settings);
        RequireHost(requestedBy);
        RequirePhase("Settings are locked while a match is running.", RoomPhase.Lobby, RoomPhase.MatchOver);
        settings.EnsureValid();

        if (settings.MaxPlayers < ActivePlayers.Count())
        {
            throw new GameRuleException(ErrorCodes.InvalidSettings, "Max players cannot be lower than the number of players in the room.");
        }

        Settings = settings;
        Touch(now);
    }

    public void StartMatch(Guid requestedBy, DateTimeOffset now)
    {
        RequireHost(requestedBy);
        RequirePhase("A match is already running.", RoomPhase.Lobby, RoomPhase.MatchOver);

        _players.RemoveAll(p => p.HasLeft);
        var present = PresentPlayers.OrderBy(p => p.JoinedAt).ToList();
        if (present.Count < RoomSettings.MinPlayers)
        {
            throw new GameRuleException(ErrorCodes.NotEnoughPlayers, $"At least {RoomSettings.MinPlayers} connected players are needed to start.");
        }

        foreach (var player in _players)
        {
            player.Score = 0;
        }

        CurrentMatch = new Match(Guid.NewGuid(), Settings, now);
        Touch(now);

        if (Settings.Mode == GameMode.Competitive)
        {
            BeginRound(1, now);
        }
        else
        {
            var turnOrder = present.Select(p => p.Id).ToList();
            var totalTurns = Math.Min(turnOrder.Count * Settings.Rounds, GameTiming.MaxTelephoneTurns);
            CurrentMatch.Chain = new TelephoneChain(_prompts.Next(), turnOrder, totalTurns);
            BeginTurn(0, now);
        }
    }

    /// <summary>Host skips the wait on the round results or reveals the next telephone step.</summary>
    public void Advance(Guid requestedBy, DateTimeOffset now)
    {
        RequireHost(requestedBy);
        Touch(now);

        switch (Phase)
        {
            case RoomPhase.RoundResults:
                FinishRoundResults(now);
                break;
            case RoomPhase.ChainReveal:
                RevealNext(now);
                break;
            default:
                throw new GameRuleException(ErrorCodes.WrongPhase, "There is nothing to skip right now.");
        }
    }

    public void ReturnToLobby(Guid requestedBy, DateTimeOffset now)
    {
        RequireHost(requestedBy);
        RequirePhase("The match has not finished yet.", RoomPhase.MatchOver);

        _players.RemoveAll(p => p.HasLeft);
        foreach (var player in _players)
        {
            player.Score = 0;
        }

        CurrentMatch = null;
        Phase = RoomPhase.Lobby;
        PhaseEndsAt = null;
        Touch(now);
    }

    // ---------------------------------------------------------------- player actions

    public void Submit(Guid userId, Composition composition, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(composition);
        var player = RequireMember(userId);
        RequirePhase("Submissions are closed.", RoomPhase.Creating);

        if (composition.IsEmpty)
        {
            throw new GameRuleException(ErrorCodes.InvalidComposition, "Add at least one sticker or some text before submitting.");
        }

        if (!Settings.AllowCustomStickers && composition.Items.Any(item => CustomImage.TryParseStickerId(item.StickerId, out _)))
        {
            throw new GameRuleException(ErrorCodes.InvalidComposition, "The host has turned off custom stickers in this room.");
        }

        var match = CurrentMatch!;
        Touch(now);

        if (match.Mode == GameMode.Competitive)
        {
            var round = match.CurrentRound!;
            if (round.HasSubmitted(player.Id))
            {
                throw new GameRuleException(ErrorCodes.AlreadySubmitted, "You have already submitted this round.");
            }

            round.AddSubmission(new Submission(Guid.NewGuid(), player.Id, composition, now));
            if (EveryoneHasSubmitted(round))
            {
                EndCreating(now);
            }
        }
        else
        {
            var chain = match.Chain!;
            if (chain.ActivePlayerId != player.Id)
            {
                throw new GameRuleException(ErrorCodes.NotYourTurn, "It is not your turn yet.");
            }

            chain.AddLink(new ChainLink(Guid.NewGuid(), chain.TurnIndex + 1, player.Id, composition, Skipped: false, now));
            BeginTurn(chain.TurnIndex + 1, now);
        }
    }

    public void CastVote(Guid voterId, Guid submissionId, DateTimeOffset now)
    {
        var voter = RequireMember(voterId);
        RequirePhase("Voting is not open.", RoomPhase.Voting);

        var round = CurrentMatch!.CurrentRound!;
        var submission = round.FindSubmission(submissionId)
            ?? throw new GameRuleException(ErrorCodes.UnknownSubmission, "That creation does not exist in this round.");

        if (submission.AuthorId == voter.Id)
        {
            throw new GameRuleException(ErrorCodes.SelfVote, "You cannot vote for your own creation.");
        }

        if (round.HasVoted(voter.Id))
        {
            throw new GameRuleException(ErrorCodes.AlreadyVoted, "You have already voted this round.");
        }

        round.AddVote(new Vote(voter.Id, submission.Id, now));
        Touch(now);

        if (EveryoneHasVoted(round))
        {
            EndVoting(now);
        }
    }

    // ---------------------------------------------------------------- timers

    /// <summary>
    /// Called regularly by the server. Handles expired timers, host hand-over and
    /// lobby clean-up. Returns true when the visible state changed.
    /// </summary>
    public bool Tick(DateTimeOffset now)
    {
        var changed = false;

        if (Phase is RoomPhase.Lobby or RoomPhase.MatchOver)
        {
            changed |= _players.RemoveAll(p =>
                p.HasLeft || (!p.IsConnected && now - p.DisconnectedAt > GameTiming.LobbyDisconnectTimeout)) > 0;
        }

        var host = FindPlayer(HostId);
        var hostGone = host is null || host.HasLeft ||
            (!host.IsConnected && now - host.DisconnectedAt > GameTiming.HostReconnectGrace);
        if (hostGone)
        {
            changed |= TransferHost();
        }

        if (Phase == RoomPhase.Creating && CurrentMatch?.Chain is { } chain &&
            FindPlayer(chain.ActivePlayerId) is { HasLeft: true })
        {
            TimeOutTurn(now);
            return true;
        }

        if (PhaseEndsAt is { } endsAt && now >= endsAt)
        {
            OnPhaseTimerExpired(now);
            changed = true;
        }

        return changed;
    }

    private void OnPhaseTimerExpired(DateTimeOffset now)
    {
        switch (Phase)
        {
            case RoomPhase.Creating when CurrentMatch!.Mode == GameMode.Competitive:
                EndCreating(now);
                break;
            case RoomPhase.Creating:
                TimeOutTurn(now);
                break;
            case RoomPhase.Voting:
                EndVoting(now);
                break;
            case RoomPhase.RoundResults:
                FinishRoundResults(now);
                break;
            case RoomPhase.ChainReveal:
                RevealNext(now);
                break;
            default:
                PhaseEndsAt = null;
                break;
        }
    }

    // ---------------------------------------------------------------- competitive flow

    private void BeginRound(int number, DateTimeOffset now)
    {
        CurrentMatch!.AddRound(new CompetitiveRound(number, _prompts.Next()));
        Phase = RoomPhase.Creating;
        PhaseEndsAt = now.AddSeconds(CurrentMatch.Settings.CreationSeconds);
    }

    private void EndCreating(DateTimeOffset now)
    {
        var round = CurrentMatch!.CurrentRound!;
        if (round.Submissions.Count == 0)
        {
            round.SetPoints(new Dictionary<Guid, int>());
            ShowRoundResults(now);
            return;
        }

        Phase = RoomPhase.Voting;
        PhaseEndsAt = now.AddSeconds(CurrentMatch.Settings.VotingSeconds);

        if (EveryoneHasVoted(round))
        {
            // Nobody can vote (for example only one creation, by the only connected player).
            EndVoting(now);
        }
    }

    private void EndVoting(DateTimeOffset now)
    {
        var round = CurrentMatch!.CurrentRound!;
        var points = ScoreCalculator.CalculateRoundPoints(
            round.Submissions.Select(s => (s.Id, s.AuthorId)),
            round.Votes.Select(v => v.SubmissionId));

        foreach (var (playerId, awarded) in points)
        {
            if (FindPlayer(playerId) is { } player)
            {
                player.Score += awarded;
            }
        }

        round.SetPoints(points);
        ShowRoundResults(now);
    }

    private void ShowRoundResults(DateTimeOffset now)
    {
        Phase = RoomPhase.RoundResults;
        PhaseEndsAt = now.Add(GameTiming.RoundResults);
    }

    private void FinishRoundResults(DateTimeOffset now)
    {
        var match = CurrentMatch!;
        if (match.CurrentRound!.Number < match.Settings.Rounds)
        {
            BeginRound(match.CurrentRound.Number + 1, now);
        }
        else
        {
            FinishMatch(now);
        }
    }

    private bool EveryoneHasSubmitted(CompetitiveRound round)
    {
        var present = PresentPlayers.ToList();
        return present.Count > 0 && present.TrueForAll(p => round.HasSubmitted(p.Id));
    }

    private bool EveryoneHasVoted(CompetitiveRound round)
    {
        var present = PresentPlayers.ToList();
        if (present.Count == 0)
        {
            return false;
        }

        // A player can only vote if there is a creation by someone else.
        return present
            .Where(p => round.Submissions.Any(s => s.AuthorId != p.Id))
            .All(p => round.HasVoted(p.Id));
    }

    // ---------------------------------------------------------------- telephone flow

    private void BeginTurn(int turnIndex, DateTimeOffset now)
    {
        var chain = CurrentMatch!.Chain!;

        // Skip players who are not here when their turn comes up.
        while (turnIndex < chain.TotalTurns &&
               FindPlayer(chain.TurnOrder[turnIndex % chain.TurnOrder.Count]) is not { IsPresent: true })
        {
            turnIndex++;
        }

        if (turnIndex >= chain.TotalTurns)
        {
            BeginReveal(now);
            return;
        }

        chain.TurnIndex = turnIndex;
        Phase = RoomPhase.Creating;
        PhaseEndsAt = now.AddSeconds(CurrentMatch.Settings.CreationSeconds);
    }

    private void TimeOutTurn(DateTimeOffset now)
    {
        var chain = CurrentMatch!.Chain!;
        chain.AddLink(new ChainLink(Guid.NewGuid(), chain.TurnIndex + 1, chain.ActivePlayerId, chain.LatestComposition, Skipped: true, now));
        BeginTurn(chain.TurnIndex + 1, now);
    }

    private void BeginReveal(DateTimeOffset now)
    {
        var chain = CurrentMatch!.Chain!;
        if (chain.Links.Count == 0)
        {
            FinishMatch(now);
            return;
        }

        chain.RevealedCount = 1;
        Phase = RoomPhase.ChainReveal;
        PhaseEndsAt = now.Add(GameTiming.RevealStep);
    }

    private void RevealNext(DateTimeOffset now)
    {
        var chain = CurrentMatch!.Chain!;
        if (chain.RevealedCount < chain.Links.Count)
        {
            chain.RevealedCount++;
            PhaseEndsAt = now.Add(GameTiming.RevealStep);
        }
        else
        {
            FinishMatch(now);
        }
    }

    // ---------------------------------------------------------------- end of match

    private void FinishMatch(DateTimeOffset now)
    {
        var match = CurrentMatch!;
        match.EndedAt = now;
        if (match.Chain is { } chain)
        {
            chain.RevealedCount = chain.Links.Count;
        }

        Phase = RoomPhase.MatchOver;
        PhaseEndsAt = null;
        _pendingCompletedMatch = BuildCompletedMatch(match, now);
    }

    public IReadOnlyList<Standing> GetStandings() =>
        ScoreCalculator.Rank(_players.Select(p => (p.Id, p.Nickname, p.Score)));

    private CompletedMatch BuildCompletedMatch(Match match, DateTimeOffset endedAt)
    {
        List<CompletedRound> rounds;
        List<CompletedSubmission> submissions;
        List<Vote> votes;

        if (match.Chain is { } chain)
        {
            rounds = [new CompletedRound(1, chain.Prompt)];
            submissions = chain.Links
                .Where(l => !l.Skipped)
                .Select(l => new CompletedSubmission(l.Id, l.TurnNumber, l.PlayerId, l.Composition, l.CreatedAt))
                .ToList();
            votes = [];
        }
        else
        {
            rounds = match.Rounds.Select(r => new CompletedRound(r.Number, r.Prompt)).ToList();
            submissions = match.Rounds
                .SelectMany(r => r.Submissions.Select(s => new CompletedSubmission(s.Id, r.Number, s.AuthorId, s.Composition, s.SubmittedAt)))
                .ToList();
            votes = match.Rounds.SelectMany(r => r.Votes).ToList();
        }

        var roundCount = match.Chain is null ? match.Rounds.Count : match.Settings.Rounds;
        return new CompletedMatch(match.Id, Id, Code, match.Mode, roundCount, match.StartedAt, endedAt, rounds, submissions, votes, GetStandings());
    }

    // ---------------------------------------------------------------- helpers

    private void ReevaluateAfterPresenceChange(DateTimeOffset now)
    {
        var match = CurrentMatch;
        if (match is null)
        {
            return;
        }

        switch (Phase)
        {
            case RoomPhase.Creating when match.Mode == GameMode.Competitive && EveryoneHasSubmitted(match.CurrentRound!):
                EndCreating(now);
                break;
            case RoomPhase.Creating when match.Chain is { } chain && FindPlayer(chain.ActivePlayerId) is { HasLeft: true }:
                TimeOutTurn(now);
                break;
            case RoomPhase.Voting when EveryoneHasVoted(match.CurrentRound!):
                EndVoting(now);
                break;
        }
    }

    /// <summary>Gives the host role to the longest-present connected player. Returns true if it moved.</summary>
    private bool TransferHost()
    {
        var next = _players
            .Where(p => p.Id != HostId && p.IsPresent)
            .OrderBy(p => p.JoinedAt)
            .FirstOrDefault();

        if (next is null)
        {
            return false;
        }

        HostId = next.Id;
        return true;
    }

    private Player RequireMember(Guid userId)
    {
        var player = FindPlayer(userId);
        if (player is null || player.HasLeft)
        {
            throw new GameRuleException(ErrorCodes.NotInRoom, "You are not in this room.");
        }

        return player;
    }

    private void RequireHost(Guid userId)
    {
        RequireMember(userId);
        if (HostId != userId)
        {
            throw new GameRuleException(ErrorCodes.NotHost, "Only the host can do that.");
        }
    }

    private void RequirePhase(string message, params RoomPhase[] allowed)
    {
        if (!allowed.Contains(Phase))
        {
            throw new GameRuleException(ErrorCodes.WrongPhase, message);
        }
    }

    private void Touch(DateTimeOffset now) => LastActivityAt = now;
}
