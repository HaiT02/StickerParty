using StickerParty.Domain.Compositions;
using StickerParty.Domain.Content;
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
/// Round-based modes: Lobby → Creating → Voting → RoundResults → (next round …) → MatchOver
/// Chain modes:       Lobby → Creating (one turn per player) … → ChainReveal → MatchOver
/// Exquisite Stickers: Lobby → Creating (head, body, legs) → ChainReveal (one creature at a time) → MatchOver
///
/// The class is not thread-safe. Callers must hold <see cref="SyncRoot"/> while
/// reading or changing it. Time is always passed in, which keeps the rules testable.
/// </summary>
public sealed class GameRoom
{
    private readonly List<Player> _players = [];
    private readonly IPromptSource _prompts;
    private readonly IGameContent _content;
    private CompletedMatch? _pendingCompletedMatch;

    public GameRoom(
        Guid id,
        string code,
        Guid hostId,
        string hostNickname,
        DateTimeOffset now,
        IPromptSource prompts,
        string? hostAvatar = null,
        IGameContent? content = null)
    {
        Id = id;
        Code = code;
        CreatedAt = now;
        LastActivityAt = now;
        _prompts = prompts;
        _content = content ?? new RandomGameContent(new Random());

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

        var order = present.Select(p => p.Id).ToList();
        switch (GameModes.FlowOf(Settings.Mode))
        {
            case MatchFlow.Rounds:
                BeginRound(1, now);
                break;
            case MatchFlow.Chain:
                var totalTurns = Math.Min(order.Count * Settings.Rounds, GameTiming.MaxTelephoneTurns);
                CurrentMatch.Chain = new TelephoneChain(_prompts.Next(), order, totalTurns);
                BeginTurn(0, now);
                break;
            case MatchFlow.Sections:
                var themes = DistinctPrompts(PromptKind.Creature, order.Count);
                CurrentMatch.Exquisite = new ExquisiteGame(order, themes);
                BeginStep(0, now);
                break;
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

        var match = CurrentMatch!;

        switch (GameModes.FlowOf(match.Mode))
        {
            case MatchFlow.Rounds:
            {
                var round = match.CurrentRound!;
                if (round.HasSubmitted(player.Id))
                {
                    throw new GameRuleException(ErrorCodes.AlreadySubmitted, "You have already submitted this round.");
                }

                CheckRules(match.Settings, Composition.Empty, composition, round.StickerPack);
                Touch(now);
                round.AddSubmission(new Submission(Guid.NewGuid(), player.Id, composition, now));
                if (EveryoneHasSubmitted(round))
                {
                    EndCreating(now);
                }

                break;
            }

            case MatchFlow.Chain:
            {
                var chain = match.Chain!;
                if (chain.ActivePlayerId != player.Id)
                {
                    throw new GameRuleException(ErrorCodes.NotYourTurn, "It is not your turn yet.");
                }

                CheckRules(match.Settings, chain.LatestComposition, composition, chain.StickerPack);
                if (match.Mode == GameMode.MissingPiece)
                {
                    CheckMissingPiece(chain.LatestComposition, composition);
                }

                Touch(now);
                chain.AddLink(new ChainLink(Guid.NewGuid(), chain.TurnIndex + 1, player.Id, composition, Skipped: false, now));
                BeginTurn(chain.TurnIndex + 1, now);
                break;
            }

            case MatchFlow.Sections:
            {
                var game = match.Exquisite!;
                var creature = game.CreatureFor(player.Id)
                    ?? throw new GameRuleException(ErrorCodes.NotYourTurn, "You joined after this match started. Wait for the next one!");
                if (game.HasSubmitted(player.Id))
                {
                    throw new GameRuleException(ErrorCodes.AlreadySubmitted, "You have already sent in this part.");
                }

                CheckRules(match.Settings, Composition.Empty, composition, game.StickerPack);
                Touch(now);
                creature.SetPart(new CreaturePart(Guid.NewGuid(), game.Step, player.Id, composition, Skipped: false, now));
                if (EveryoneHasSubmittedStep(game))
                {
                    EndStep(now);
                }

                break;
            }
        }
    }

    public void CastVote(Guid voterId, Guid submissionId, DateTimeOffset now)
    {
        var voter = RequireMember(voterId);
        RequirePhase("Voting is not open.", RoomPhase.Voting);

        var round = CurrentMatch!.CurrentRound!;
        if (round.IsSecret)
        {
            throw new GameRuleException(ErrorCodes.WrongPhase, "In Secret Prompt you guess the prompts instead of voting.");
        }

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

    /// <summary>Secret Prompt: guess which prompt another player's creation shows.</summary>
    public void GuessPrompt(Guid guesserId, Guid submissionId, int option, DateTimeOffset now)
    {
        var guesser = RequireMember(guesserId);
        RequirePhase("Guessing is not open.", RoomPhase.Voting);

        var round = CurrentMatch!.CurrentRound!;
        if (!round.IsSecret)
        {
            throw new GameRuleException(ErrorCodes.WrongPhase, "There are no prompts to guess in this mode.");
        }

        var submission = round.FindSubmission(submissionId)
            ?? throw new GameRuleException(ErrorCodes.UnknownSubmission, "That creation does not exist in this round.");

        if (submission.AuthorId == guesser.Id)
        {
            throw new GameRuleException(ErrorCodes.SelfVote, "You cannot guess your own prompt.");
        }

        if (option < 0 || option >= round.PromptOptions!.Count)
        {
            throw new GameRuleException(ErrorCodes.InvalidGuess, "Pick one of the prompts in the list.");
        }

        if (round.GuessBy(guesser.Id, submission.Id) is not null)
        {
            throw new GameRuleException(ErrorCodes.AlreadyVoted, "You have already guessed this one.");
        }

        round.AddGuess(new Guess(guesser.Id, submission.Id, option, now));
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

        // Knock-Off: the picture to copy disappears after a short look.
        if (Phase == RoomPhase.Creating &&
            CurrentMatch?.CurrentRound is { ReferenceVisibleUntil: { } visibleUntil, IsReferenceHidden: false } round &&
            now >= visibleUntil)
        {
            round.IsReferenceHidden = true;
            changed = true;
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
            case RoomPhase.Creating:
                switch (GameModes.FlowOf(CurrentMatch!.Mode))
                {
                    case MatchFlow.Rounds:
                        EndCreating(now);
                        break;
                    case MatchFlow.Chain:
                        TimeOutTurn(now);
                        break;
                    case MatchFlow.Sections:
                        EndStep(now);
                        break;
                }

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
        var match = CurrentMatch!;
        var settings = match.Settings;
        var seconds = settings.CreationSecondsFor(number);
        var pack = DealStickerPack(settings);

        var round = match.Mode switch
        {
            GameMode.CompleteThePicture => SceneRound(number, pack),
            GameMode.StickerFashion => new CompetitiveRound(number, _prompts.Next(PromptKind.Fashion))
            {
                Base = _content.NextModel(),
                StickerPack = pack,
            },
            GameMode.KnockOff => KnockOffRound(number, pack, now.Add(GameTiming.KnockOffPeek(seconds))),
            GameMode.PosterBattle => new CompetitiveRound(number, _prompts.Next(PromptKind.Poster)) { StickerPack = pack },
            GameMode.SecretPrompt => SecretRound(number, pack),
            _ => new CompetitiveRound(number, _prompts.Next()) { StickerPack = pack },
        };

        match.AddRound(round);
        Phase = RoomPhase.Creating;
        PhaseEndsAt = now.AddSeconds(seconds);
    }

    private CompetitiveRound SceneRound(int number, IReadOnlyList<string>? pack)
    {
        var scene = _content.NextScene();
        return new CompetitiveRound(number, scene.Prompt) { Base = scene.Base, StickerPack = pack };
    }

    private CompetitiveRound KnockOffRound(int number, IReadOnlyList<string>? pack, DateTimeOffset visibleUntil)
    {
        var reference = _content.NextReference();
        if (pack is not null)
        {
            // The stickers in the picture are always in the pack, or it could not be copied.
            var needed = reference.Items.Select(i => i.StickerId!).Distinct().ToList();
            pack = needed.Concat(pack.Except(needed)).Take(Math.Max(pack.Count, needed.Count)).ToList();
            pack = _content.Shuffle(pack);
        }

        return new CompetitiveRound(number, "Copy the picture from memory!")
        {
            Reference = reference,
            ReferenceVisibleUntil = visibleUntil,
            StickerPack = pack,
        };
    }

    private CompetitiveRound SecretRound(int number, IReadOnlyList<string>? pack)
    {
        var players = _players.Where(p => !p.HasLeft).Select(p => p.Id).ToList();
        var prompts = DistinctPrompts(PromptKind.General, players.Count + GameTiming.SecretPromptDecoys);
        var secret = players.Select((id, i) => (id, prompts[i])).ToDictionary(x => x.id, x => x.Item2);

        return new CompetitiveRound(number, "Secret prompts")
        {
            SecretPrompts = secret,
            PromptOptions = _content.Shuffle(prompts),
            StickerPack = pack,
        };
    }

    /// <summary>Different prompts from one deck (a deck can repeat once it has run out).</summary>
    private List<string> DistinctPrompts(PromptKind kind, int count)
    {
        var prompts = new List<string>(count);
        for (var attempts = 0; prompts.Count < count && attempts < count * 4; attempts++)
        {
            var prompt = _prompts.Next(kind);
            if (!prompts.Contains(prompt, StringComparer.OrdinalIgnoreCase))
            {
                prompts.Add(prompt);
            }
        }

        // A tiny deck could run dry; number the extras rather than repeat them.
        for (var i = prompts.Count; i < count; i++)
        {
            prompts.Add($"{_prompts.Next(kind)} ({i + 1})");
        }

        return prompts;
    }

    private IReadOnlyList<string>? DealStickerPack(RoomSettings settings) =>
        settings.StickerPackSize > 0 ? _content.StickerPack(settings.StickerPackSize) : null;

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
        var points = round.IsSecret
            ? ScoreCalculator.CalculateGuessPoints(
                round.Submissions.Select(s => (s.Id, s.AuthorId, round.CorrectOptionFor(s))),
                round.Guesses.Select(g => (g.GuesserId, g.SubmissionId, g.Option)))
            : ScoreCalculator.CalculateRoundPoints(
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
            .All(p => round.IsSecret ? round.HasGuessedAll(p.Id) : round.HasVoted(p.Id));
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
        chain.StickerPack = DealStickerPack(CurrentMatch.Settings);
        Phase = RoomPhase.Creating;
        PhaseEndsAt = now.AddSeconds(CurrentMatch.Settings.CreationSecondsFor(chain.Lap));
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
        if (CurrentMatch!.Exquisite is { } game)
        {
            if (game.RevealedCount < game.Creatures.Count)
            {
                game.RevealedCount++;
                PhaseEndsAt = now.Add(GameTiming.CreatureRevealStep);
            }
            else
            {
                FinishMatch(now);
            }

            return;
        }

        var chain = CurrentMatch.Chain!;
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

    // ---------------------------------------------------------------- exquisite stickers flow

    private void BeginStep(int step, DateTimeOffset now)
    {
        var game = CurrentMatch!.Exquisite!;
        game.Step = step;
        game.StickerPack = DealStickerPack(CurrentMatch.Settings);
        Phase = RoomPhase.Creating;
        PhaseEndsAt = now.AddSeconds(CurrentMatch.Settings.CreationSecondsFor(step + 1));
    }

    private void EndStep(DateTimeOffset now)
    {
        var game = CurrentMatch!.Exquisite!;

        // Parts nobody made stay empty, so the creature has a gap there.
        foreach (var playerId in game.Players)
        {
            if (game.CreatureFor(playerId) is { } creature && creature.Parts[game.Step] is null)
            {
                creature.SetPart(new CreaturePart(Guid.NewGuid(), game.Step, playerId, Composition.Empty, Skipped: true, now));
            }
        }

        if (game.Step + 1 < game.TotalSteps)
        {
            BeginStep(game.Step + 1, now);
            return;
        }

        game.RevealedCount = 1;
        Phase = RoomPhase.ChainReveal;
        PhaseEndsAt = now.Add(GameTiming.CreatureRevealStep);
    }

    private bool EveryoneHasSubmittedStep(ExquisiteGame game)
    {
        var present = PresentPlayers.Where(p => game.Players.Contains(p.Id)).ToList();
        return present.Count > 0 && present.TrueForAll(p => game.HasSubmitted(p.Id));
    }

    // ---------------------------------------------------------------- rules for what players make

    /// <summary>
    /// Checks the host's sticker rules. Only what the player added counts: a picture they continue
    /// may already hold things today's rules would not allow.
    /// </summary>
    private static void CheckRules(RoomSettings settings, Composition previous, Composition composition, IReadOnlyList<string>? pack)
    {
        var added = NewItems(previous, composition);

        if (!settings.AllowCustomStickers && added.Any(item => CustomImage.TryParseStickerId(item.StickerId, out _)))
        {
            throw new GameRuleException(ErrorCodes.InvalidComposition, "The host has turned off custom stickers in this room.");
        }

        if (!settings.AllowText && added.Any(item => item.Kind == CompositionItemKind.Text))
        {
            throw new GameRuleException(ErrorCodes.InvalidComposition, "The host has turned off text in this room.");
        }

        if (pack is not null && added.Any(item => item.Kind == CompositionItemKind.Sticker && !pack.Contains(item.StickerId!)))
        {
            throw new GameRuleException(ErrorCodes.InvalidComposition, "Only the stickers in this round's pack can be used.");
        }

        var stickers = added.Count(item => item.Kind == CompositionItemKind.Sticker);
        if (settings.MaxStickers > 0 && stickers > settings.MaxStickers)
        {
            throw new GameRuleException(ErrorCodes.InvalidComposition, $"You can add at most {settings.MaxStickers} stickers.");
        }
    }

    /// <summary>Missing Piece: every turn takes at least one thing away and adds at least two new ones.</summary>
    private static void CheckMissingPiece(Composition previous, Composition composition)
    {
        if (previous.IsEmpty)
        {
            return;
        }

        var kept = composition.Items.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
        var removed = previous.Items.Count(i => !kept.Contains(i.Id));
        var added = NewItems(previous, composition).Count;
        if (removed < GameTiming.MissingPieceRemove || added < GameTiming.MissingPieceAdd)
        {
            throw new GameRuleException(
                ErrorCodes.InvalidComposition,
                $"Missing Piece: take away at least {GameTiming.MissingPieceRemove} thing and add at least {GameTiming.MissingPieceAdd} new ones.");
        }
    }

    /// <summary>Items that were not in the previous picture (the same id with the same sticker or text).</summary>
    private static List<CompositionItem> NewItems(Composition previous, Composition composition)
    {
        var before = previous.Items.ToDictionary(i => i.Id, StringComparer.Ordinal);
        return composition.Items
            .Where(i => !before.TryGetValue(i.Id, out var old) ||
                        old.Kind != i.Kind || old.StickerId != i.StickerId || old.Text != i.Text)
            .ToList();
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

        if (match.Exquisite is { } game)
        {
            game.RevealedCount = game.Creatures.Count;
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

        if (match.Exquisite is { } game)
        {
            rounds = game.Creatures.Select(c => new CompletedRound(c.Number, c.Theme)).ToList();
            submissions = game.Creatures
                .SelectMany(c => c.Parts.OfType<CreaturePart>()
                    .Where(p => !p.Skipped)
                    .Select(p => new CompletedSubmission(p.Id, c.Number, p.PlayerId, p.Composition, p.CreatedAt)))
                .ToList();
            votes = [];
        }
        else if (match.Chain is { } chain)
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
            // The saved pictures include any locked starting stickers, so they look as they did in the game.
            submissions = match.Rounds
                .SelectMany(r => r.Submissions.Select(s => new CompletedSubmission(s.Id, r.Number, s.AuthorId, r.Display(s.Composition), s.SubmittedAt)))
                .ToList();
            votes = match.Rounds.SelectMany(r => r.Votes).ToList();
        }

        var roundCount = GameModes.FlowOf(match.Mode) switch
        {
            MatchFlow.Rounds => match.Rounds.Count,
            MatchFlow.Sections => 1,
            _ => match.Settings.Rounds,
        };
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
            case RoomPhase.Creating when GameModes.FlowOf(match.Mode) == MatchFlow.Rounds && EveryoneHasSubmitted(match.CurrentRound!):
                EndCreating(now);
                break;
            case RoomPhase.Creating when match.Exquisite is { } game && EveryoneHasSubmittedStep(game):
                EndStep(now);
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
