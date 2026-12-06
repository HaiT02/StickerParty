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

    /// <summary>Before the first round: everyone writes a prompt (when the host turned it on).</summary>
    WritingPrompts,
}

/// <summary>
/// Aggregate root for a private room and its server-authoritative match state machine.
///
/// Round-based modes: Lobby → Creating → Voting → RoundResults → (next round …) → MatchOver
/// Chain modes:       Lobby → Creating (one turn per player) … → ChainReveal → MatchOver
///                    (Story Mode alternates picture turns and writing turns)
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
    private IPromptSource? _matchPrompts;
    private CompletedMatch? _pendingCompletedMatch;

    /// <summary>The countdown before a match's first phase. Rule tests turn it off to keep their timers simple.</summary>
    public TimeSpan StartCountdown { get; init; } = GameTiming.StartCountdown;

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

    public bool IsMatchRunning => Phase is RoomPhase.WritingPrompts or RoomPhase.Creating or RoomPhase.Voting or RoomPhase.RoundResults or RoomPhase.ChainReveal;

    /// <summary>True when nobody belongs to the room any more.</summary>
    public bool IsEmpty => _players.TrueForAll(p => p.HasLeft);

    private IEnumerable<Player> ActivePlayers => _players.Where(p => !p.HasLeft);

    private IEnumerable<Player> PresentPlayers => _players.Where(p => p.IsPresent);

    /// <summary>The prompts for the running match: the host's own first, then the built-in ones.</summary>
    private IPromptSource Prompts => _matchPrompts ?? _prompts;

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
        settings = settings with { CustomPrompts = RoomSettings.NormalizePrompts(settings.CustomPrompts) };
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
        var needed = GameModes.MinPlayers(Settings.Mode);
        if (present.Count < needed)
        {
            throw new GameRuleException(
                ErrorCodes.NotEnoughPlayers,
                Settings.Mode == GameMode.Versus
                    ? $"Versus needs at least {needed} players: two to duel and someone to judge."
                    : $"At least {needed} connected players are needed to start.");
        }

        foreach (var player in _players)
        {
            player.Score = 0;
        }

        // Everyone sees "3, 2, 1" first; the first phase's timer only starts after it, so nobody loses time.
        var playStartsAt = now.Add(StartCountdown);
        CurrentMatch = new Match(Guid.NewGuid(), Settings, now) { PlayStartsAt = playStartsAt };
        Touch(now);

        if (Settings.PlayersWritePrompts && GameModes.UsesPrompts(Settings.Mode))
        {
            Phase = RoomPhase.WritingPrompts;
            PhaseEndsAt = playStartsAt.AddSeconds(GameTiming.PromptWritingSeconds);
            return;
        }

        BeginPlay(playStartsAt);
    }

    /// <summary>
    /// The first round or turn. The players' own prompts are dealt first, then the host's, then the
    /// built-in ones.
    /// </summary>
    private void BeginPlay(DateTimeOffset now)
    {
        var written = _content.Shuffle(CurrentMatch!.WrittenPrompts.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToList());
        var hosts = _content.Shuffle(Settings.CustomPrompts ?? []);
        _matchPrompts = new CustomFirstPromptSource([.. written, .. hosts.Except(written, StringComparer.OrdinalIgnoreCase)], _prompts);

        var order = PresentPlayers.OrderBy(p => p.JoinedAt).Select(p => p.Id).ToList();
        if (order.Count == 0)
        {
            // Everyone left while writing prompts: there is nobody to play with.
            CurrentMatch = null;
            Phase = RoomPhase.Lobby;
            PhaseEndsAt = null;
            return;
        }

        switch (GameModes.FlowOf(Settings.Mode))
        {
            case MatchFlow.Rounds:
                BeginRound(1, now);
                break;
            case MatchFlow.Chain:
                var totalTurns = Math.Min(order.Count * Settings.Rounds, GameTiming.MaxTelephoneTurns);
                var isStory = Settings.Mode == GameMode.Story;
                CurrentMatch.Chain = new TelephoneChain(Prompts.Next(isStory ? PromptKind.Story : PromptKind.General), order, totalTurns, isStory);
                BeginTurn(0, now);
                break;
            case MatchFlow.Sections:
                var themes = DistinctPrompts(PromptKind.Creature, order.Count);
                CurrentMatch.Exquisite = new ExquisiteGame(order, themes);
                BeginStep(0, now);
                break;
            case MatchFlow.Studio:
                // Everyone starts on a blank picture of their own, and nothing ends on a timer.
                CurrentMatch.Studio = new SoloStudio();
                foreach (var playerId in order)
                {
                    AddSoloPicture(playerId, now);
                }

                Phase = RoomPhase.Creating;
                PhaseEndsAt = null;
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
            case RoomPhase.WritingPrompts:
                BeginPlay(now);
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
                if (!round.IsCreator(player.Id))
                {
                    throw new GameRuleException(ErrorCodes.NotYourTurn, "You are the judge this round. Wait for the duels, then vote.");
                }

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

                if (chain.IsTextTurn)
                {
                    throw new GameRuleException(ErrorCodes.WrongPhase, "This turn is for writing what happens next.");
                }

                // Story pictures start from a blank page; the other chain modes continue the picture.
                var previous = chain.IsStory ? Composition.Empty : chain.LatestComposition;
                CheckRules(match.Settings, previous, composition, chain.StickerPack);
                if (match.Mode == GameMode.MissingPiece)
                {
                    CheckMissingPiece(chain.LatestComposition, composition);
                }

                Touch(now);
                chain.AddLink(new ChainLink(Guid.NewGuid(), chain.TurnIndex + 1, player.Id, composition, Skipped: false, now));
                BeginTurn(chain.TurnIndex + 1, now);
                break;
            }

            case MatchFlow.Studio:
                throw new GameRuleException(ErrorCodes.WrongPhase, "Solo pictures are saved as you make them.");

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

    /// <summary>Before the first round: a prompt for the match (in Versus, "A vs B").</summary>
    public void SubmitWrittenPrompt(Guid userId, string prompt, DateTimeOffset now)
    {
        var player = RequireMember(userId);
        RequirePhase("Prompts can only be written before the first round.", RoomPhase.WritingPrompts);
        var match = CurrentMatch!;

        if (match.HasWrittenPrompt(player.Id))
        {
            throw new GameRuleException(ErrorCodes.AlreadySubmitted, "You already wrote your prompt.");
        }

        var line = RoomSettings.TidyPrompt(prompt);
        if (RoomSettings.PromptError(line) is { } error)
        {
            throw new GameRuleException(ErrorCodes.InvalidPrompt, error);
        }

        if (match.Mode == GameMode.Versus && !VersusSides.TryParse(line, out _))
        {
            throw new GameRuleException(ErrorCodes.InvalidPrompt, "Write two sides, like \"Cats vs Dogs\".");
        }

        match.AddWrittenPrompt(player.Id, line);
        Touch(now);

        if (EveryoneHasWrittenAPrompt(match))
        {
            BeginPlay(now);
        }
    }

    private bool EveryoneHasWrittenAPrompt(Match match) => PresentPlayers.All(p => match.HasWrittenPrompt(p.Id));

    /// <summary>Story Mode: write what happens next in the story.</summary>
    public void SubmitStoryText(Guid userId, string text, DateTimeOffset now)
    {
        var player = RequireMember(userId);
        RequirePhase("Submissions are closed.", RoomPhase.Creating);

        if (CurrentMatch!.Chain is not { IsStory: true } chain)
        {
            throw new GameRuleException(ErrorCodes.WrongPhase, "Only Story Mode has writing turns.");
        }

        if (chain.ActivePlayerId != player.Id)
        {
            throw new GameRuleException(ErrorCodes.NotYourTurn, "It is not your turn yet.");
        }

        if (!chain.IsTextTurn)
        {
            throw new GameRuleException(ErrorCodes.WrongPhase, "This turn is for making a picture.");
        }

        var line = string.Join(' ', (text ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (line.Length is 0 or > GameTiming.MaxStoryTextLength || line.Any(char.IsControl))
        {
            throw new GameRuleException(ErrorCodes.InvalidComposition, $"Write 1–{GameTiming.MaxStoryTextLength} characters.");
        }

        if (!NameFilter.IsAllowedText(line))
        {
            throw new GameRuleException(ErrorCodes.InvalidComposition, "Keep it friendly: that word is not allowed.");
        }

        Touch(now);
        chain.AddLink(new ChainLink(Guid.NewGuid(), chain.TurnIndex + 1, player.Id, Composition.Empty, Skipped: false, now, line));
        BeginTurn(chain.TurnIndex + 1, now);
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

        if (round.IsVersus)
        {
            CastDuelVote(round, voter, submission, now);
            return;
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

    private void CastDuelVote(CompetitiveRound round, Player voter, Submission submission, DateTimeOffset now)
    {
        var duel = round.DuelOf(submission.AuthorId)!;
        if (duel.Has(voter.Id))
        {
            throw new GameRuleException(ErrorCodes.SelfVote, "You cannot vote in your own duel.");
        }

        if (!round.VotableDuels.Contains(duel))
        {
            throw new GameRuleException(ErrorCodes.UnknownSubmission, "Only one side made something in that duel, so it wins without a vote.");
        }

        if (round.DuelVoteBy(voter.Id, duel.Number) is not null)
        {
            throw new GameRuleException(ErrorCodes.AlreadyVoted, "You have already voted in this duel.");
        }

        round.AddDuelVote(duel.Number, new Vote(voter.Id, submission.Id, now));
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

    // ---------------------------------------------------------------- solo

    /// <summary>Solo: starts a new, blank picture for the player and switches them to it.</summary>
    public SoloPicture NewSoloPicture(Guid userId, DateTimeOffset now)
    {
        var player = RequireMember(userId);
        var studio = RequireStudio();
        if (studio.CountOwnedBy(player.Id) >= GameTiming.MaxSoloPicturesPerPlayer)
        {
            throw new GameRuleException(
                ErrorCodes.InvalidComposition,
                $"You can make at most {GameTiming.MaxSoloPicturesPerPlayer} pictures in one game. Go back to one of them instead.");
        }

        Touch(now);
        return AddSoloPicture(player.Id, now);
    }

    /// <summary>Solo: works on an earlier picture again, or on one the player was allowed to help with.</summary>
    public void OpenSoloPicture(Guid userId, Guid pictureId, DateTimeOffset now)
    {
        var player = RequireMember(userId);
        var picture = RequireSoloPicture(pictureId);
        if (!picture.CanEdit(player.Id))
        {
            throw new GameRuleException(ErrorCodes.NotYourTurn, "Ask the owner if you may help with that picture first.");
        }

        RequireStudio().Open(player.Id, picture.Id);
        Touch(now);
    }

    /// <summary>Solo: a change to a picture by its owner or a helper, merged with what others changed.</summary>
    public void EditSoloPicture(Guid userId, Guid pictureId, CompositionEdit edit, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(edit);
        var player = RequireMember(userId);
        var picture = RequireSoloPicture(pictureId);
        if (!picture.CanEdit(player.Id))
        {
            throw new GameRuleException(ErrorCodes.NotYourTurn, "Only the owner and the helpers they let in can change this picture.");
        }

        if (edit.IsEmpty)
        {
            return;
        }

        // The merged picture goes through the same limits as any other picture: every sticker and
        // stroke in it was checked when it was sent, so only the sizes and the room's rules are left.
        var merged = Composition.Sanitize(edit.ApplyTo(picture.Composition), _ => true);
        CheckRules(CurrentMatch!.Settings, Composition.Empty, merged, picture.StickerPack);

        picture.Composition = merged;
        picture.ChangedBy(player.Id);
        picture.Version++;
        picture.UpdatedAt = now;
        Touch(now);
    }

    /// <summary>Solo: asks the owner of a picture whether the player may help with it.</summary>
    public void AskToHelp(Guid userId, Guid pictureId, DateTimeOffset now)
    {
        var player = RequireMember(userId);
        var studio = RequireStudio();
        var picture = RequireSoloPicture(pictureId);
        if (picture.CanEdit(player.Id))
        {
            throw new GameRuleException(ErrorCodes.WrongPhase, "You can already work on this picture.");
        }

        if (studio.HasAsked(picture.Id, player.Id))
        {
            throw new GameRuleException(ErrorCodes.AlreadySubmitted, "You already asked. Wait for an answer.");
        }

        studio.Ask(new HelpRequest(picture.Id, player.Id, now));
        Touch(now);
    }

    /// <summary>Solo: the owner lets someone help with a picture, or says no thanks.</summary>
    public void AnswerHelp(Guid userId, Guid pictureId, Guid requesterId, bool allow, DateTimeOffset now)
    {
        var owner = RequireMember(userId);
        var studio = RequireStudio();
        var picture = RequireSoloPicture(pictureId);
        if (picture.OwnerId != owner.Id)
        {
            throw new GameRuleException(ErrorCodes.NotYourTurn, "Only the owner of a picture decides who helps with it.");
        }

        if (!studio.Answer(picture.Id, requesterId, allow))
        {
            throw new GameRuleException(ErrorCodes.WrongPhase, "That request is no longer open.");
        }

        if (allow && FindPlayer(requesterId) is { HasLeft: false })
        {
            picture.AddHelper(requesterId);
        }

        Touch(now);
    }

    /// <summary>Solo: the owner sends a helper away, or a helper stops helping.</summary>
    public void StopHelping(Guid userId, Guid pictureId, Guid helperId, DateTimeOffset now)
    {
        var player = RequireMember(userId);
        var studio = RequireStudio();
        var picture = RequireSoloPicture(pictureId);
        if (player.Id != picture.OwnerId && player.Id != helperId)
        {
            throw new GameRuleException(ErrorCodes.NotYourTurn, "Only the owner or the helper can do that.");
        }

        if (!picture.RemoveHelper(helperId))
        {
            return;
        }

        // The helper goes back to their own latest picture.
        if (studio.ActivePictureOf(helperId)?.Id == picture.Id)
        {
            var own = studio.Pictures.LastOrDefault(p => p.OwnerId == helperId);
            if (own is null)
            {
                studio.Close(helperId);
            }
            else
            {
                studio.Open(helperId, own.Id);
            }
        }

        Touch(now);
    }

    /// <summary>Solo: the host ends the match, and every picture is shown.</summary>
    public void FinishSolo(Guid requestedBy, DateTimeOffset now)
    {
        RequireHost(requestedBy);
        RequireStudio();
        Touch(now);
        FinishMatch(now);
    }

    private SoloPicture AddSoloPicture(Guid ownerId, DateTimeOffset now)
    {
        var picture = new SoloPicture(Guid.NewGuid(), ownerId, Prompts.Next(), DealStickerPack(CurrentMatch!.Settings), now);
        CurrentMatch.Studio!.Add(picture);
        return picture;
    }

    private SoloStudio RequireStudio()
    {
        if (Phase != RoomPhase.Creating || CurrentMatch?.Studio is not { } studio)
        {
            throw new GameRuleException(ErrorCodes.WrongPhase, "That only works during a Solo game.");
        }

        return studio;
    }

    private SoloPicture RequireSoloPicture(Guid pictureId) =>
        RequireStudio().Find(pictureId)
        ?? throw new GameRuleException(ErrorCodes.UnknownSubmission, "That picture does not exist.");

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
                    case MatchFlow.Studio:
                        PhaseEndsAt = null; // Solo has no timer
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
            case RoomPhase.WritingPrompts:
                BeginPlay(now);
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
            GameMode.StickerFashion => new CompetitiveRound(number, Prompts.Next(PromptKind.Fashion))
            {
                Base = _content.NextModel(),
                StickerPack = pack,
            },
            GameMode.KnockOff => KnockOffRound(number, pack, now.Add(GameTiming.KnockOffPeek(seconds))),
            GameMode.PosterBattle => new CompetitiveRound(number, Prompts.Next(PromptKind.Poster)) { StickerPack = pack },
            GameMode.SecretPrompt => SecretRound(number, pack),
            GameMode.Versus => VersusRound(number, pack),
            _ => new CompetitiveRound(number, Prompts.Next()) { StickerPack = pack },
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

    private CompetitiveRound VersusRound(int number, IReadOnlyList<string>? pack)
    {
        var matchup = Prompts.Next(PromptKind.Versus);
        if (!VersusSides.TryParse(matchup, out var sides))
        {
            matchup = BuiltInPrompts.Versus[0];
            VersusSides.TryParse(matchup, out sides);
        }

        // With an odd number of players one judges; it goes to whoever has judged the least so far.
        var timesJudged = CurrentMatch!.Rounds.SelectMany(r => r.Duels is null ? [] : JudgesOf(r)).ToLookup(id => id);
        var players = _content.Shuffle(PresentPlayers.Select(p => p.Id))
            .OrderBy(id => timesJudged[id].Count())
            .ToList();
        if (players.Count % 2 == 1)
        {
            players.RemoveAt(0);
        }

        var duels = players
            .Chunk(2)
            .Select((pair, i) => new Duel(i + 1, pair[0], pair[1]))
            .ToList();

        return new CompetitiveRound(number, $"{sides.Left} vs {sides.Right}")
        {
            Sides = sides,
            Duels = duels,
            StickerPack = pack,
        };
    }

    private IEnumerable<Guid> JudgesOf(CompetitiveRound round) =>
        _players.Select(p => p.Id).Where(id => round.DuelOf(id) is null);

    /// <summary>Different prompts from one deck (a deck can repeat once it has run out).</summary>
    private List<string> DistinctPrompts(PromptKind kind, int count)
    {
        var prompts = new List<string>(count);
        for (var attempts = 0; prompts.Count < count && attempts < count * 4; attempts++)
        {
            var prompt = Prompts.Next(kind);
            if (!prompts.Contains(prompt, StringComparer.OrdinalIgnoreCase))
            {
                prompts.Add(prompt);
            }
        }

        // A tiny deck could run dry; number the extras rather than repeat them.
        for (var i = prompts.Count; i < count; i++)
        {
            prompts.Add($"{Prompts.Next(kind)} ({i + 1})");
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
        IReadOnlyDictionary<Guid, int> points;
        if (round.IsSecret)
        {
            points = ScoreCalculator.CalculateGuessPoints(
                round.Submissions.Select(s => (s.Id, s.AuthorId, round.CorrectOptionFor(s))),
                round.Guesses.Select(g => (g.GuesserId, g.SubmissionId, g.Option)));
        }
        else if (round.IsVersus)
        {
            points = ScoreCalculator.CalculateDuelPoints(
                round.Duels!.Select(d => (IReadOnlyList<(Guid, Guid)>)round.Submissions
                    .Where(s => d.Has(s.AuthorId))
                    .Select(s => (s.Id, s.AuthorId))
                    .ToList()),
                round.Votes.Select(v => v.SubmissionId));
        }
        else
        {
            points = ScoreCalculator.CalculateRoundPoints(
                round.Submissions.Select(s => (s.Id, s.AuthorId)),
                round.Votes.Select(v => v.SubmissionId));
        }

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
        var present = PresentPlayers.Where(p => round.IsCreator(p.Id)).ToList();
        return present.Count > 0 && present.TrueForAll(p => round.HasSubmitted(p.Id));
    }

    private bool EveryoneHasVoted(CompetitiveRound round)
    {
        var present = PresentPlayers.ToList();
        if (present.Count == 0)
        {
            return false;
        }

        if (round.IsVersus)
        {
            return present.TrueForAll(p => round.HasVotedAllDuels(p.Id));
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
        chain.StickerPack = chain.IsTextTurn ? null : DealStickerPack(CurrentMatch.Settings);
        var seconds = CurrentMatch.Settings.CreationSecondsFor(chain.Lap);
        Phase = RoomPhase.Creating;
        PhaseEndsAt = now.AddSeconds(chain.IsTextTurn ? Math.Min(seconds, GameTiming.StoryWritingSeconds) : seconds);
    }

    private void TimeOutTurn(DateTimeOffset now)
    {
        var chain = CurrentMatch!.Chain!;
        // A missed turn carries the picture forward; in Story Mode it just leaves a gap.
        var carried = chain.IsStory ? Composition.Empty : chain.LatestComposition;
        chain.AddLink(new ChainLink(Guid.NewGuid(), chain.TurnIndex + 1, chain.ActivePlayerId, carried, Skipped: true, now, chain.IsTextTurn ? string.Empty : null));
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

        if (!settings.AllowCustomStickers && added.Any(item =>
                CustomImage.TryParseStickerId(item.StickerId, out _) || GiphySticker.TryParseStickerId(item.StickerId, out _)))
        {
            throw new GameRuleException(ErrorCodes.InvalidComposition, "The host has turned off players' own stickers and GIFs in this room.");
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

    /// <summary>Items that were not in the previous picture (the same id showing the same sticker, text or strokes).</summary>
    private static List<CompositionItem> NewItems(Composition previous, Composition composition)
    {
        var before = previous.Items.ToDictionary(i => i.Id, StringComparer.Ordinal);
        return composition.Items
            .Where(i => !before.TryGetValue(i.Id, out var old) || !old.SameContentAs(i))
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

        if (match.Studio is { } studio)
        {
            // Each picture is kept like a round with one creation; blank ones are left out.
            var kept = studio.Pictures.Where(p => !p.Composition.IsEmpty).ToList();
            rounds = kept.Select((p, i) => new CompletedRound(i + 1, p.Idea)).ToList();
            submissions = kept
                .Select((p, i) => new CompletedSubmission(p.Id, i + 1, p.OwnerId, p.Composition, p.UpdatedAt))
                .ToList();
            votes = [];
        }
        else if (match.Exquisite is { } game)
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
            // Story text is saved as a picture with just the words, so the archive has one format.
            submissions = chain.Links
                .Where(l => !l.Skipped)
                .Select(l => new CompletedSubmission(l.Id, l.TurnNumber, l.PlayerId, l.IsText ? TextPicture(l.Text!) : l.Composition, l.CreatedAt))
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
            MatchFlow.Studio => rounds.Count,
            _ => match.Settings.Rounds,
        };
        return new CompletedMatch(match.Id, Id, Code, match.Mode, roundCount, match.StartedAt, endedAt, rounds, submissions, votes, GetStandings());
    }

    private static Composition TextPicture(string text) =>
        new([new CompositionItem { Id = "story-text", Kind = CompositionItemKind.Text, Text = text, Color = Composition.DefaultTextColor }]);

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
            case RoomPhase.WritingPrompts when EveryoneHasWrittenAPrompt(match):
                BeginPlay(now);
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
