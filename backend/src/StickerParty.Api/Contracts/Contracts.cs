using System.ComponentModel.DataAnnotations;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Compositions;
using StickerParty.Domain.Matches;
using StickerParty.Domain.Players;
using StickerParty.Domain.Rooms;
using StickerParty.Domain.Scoring;
using StickerParty.Domain.Stickers;

namespace StickerParty.Api.Contracts;

// ------------------------------------------------------------------ REST

public sealed record CreateGuestRequest(
    [Required, StringLength(Nickname.MaxLength * 2)] string Nickname,
    [StringLength(Avatar.MaxLength)] string? Avatar = null);

/// <summary>A signed-in player. <paramref name="Username"/> is null for guests.</summary>
public sealed record GuestResponse(Guid UserId, string Nickname, string Avatar, string Token, DateTimeOffset ExpiresAt, string? Username = null);

public sealed record CreateAccountRequest(
    [Required, StringLength(Username.MaxLength)] string Username,
    [Required, StringLength(Password.MaxLength)] string Password,
    [StringLength(Nickname.MaxLength * 2)] string? Nickname = null,
    [StringLength(Avatar.MaxLength)] string? Avatar = null);

public sealed record LoginRequest(
    [Required, StringLength(Username.MaxLength * 2)] string Username,
    [Required, StringLength(Password.MaxLength)] string Password);

/// <summary>An uploaded picture. <paramref name="StickerId"/> is what compositions use to place it.</summary>
public sealed record ImageUploadResponse(Guid ImageId, string StickerId, string Url);

public sealed record SavedStickerResponse(Guid Id, Guid ImageId, string StickerId, string Name, string Url, DateTimeOffset CreatedAt);

public sealed record PlayerStatsDto(int MatchesPlayed, int Wins, int TotalPoints);

public sealed record AccountResponse(Guid UserId, string Username, string Nickname, string Avatar, DateTimeOffset CreatedAt, PlayerStatsDto Stats);

public sealed record RoomSummaryResponse(string Code, int PlayerCount, int MaxPlayers, RoomPhase Phase, bool IsJoinable);

public sealed record StickerResponse(string Id, string Name, string Category, string? AssetPath, string? Emoji)
{
    public static StickerResponse From(StickerDefinition sticker) =>
        new(sticker.Id, sticker.Name, sticker.Category, sticker.AssetPath, sticker.Emoji);
}

public sealed record AvatarResponse(string Id, string Name, string Description, string AssetPath);

public sealed record StandingDto(Guid PlayerId, string Nickname, int Score, int Placement)
{
    public static StandingDto From(Standing standing) =>
        new(standing.PlayerId, standing.Nickname, standing.Score, standing.Placement);
}

public sealed record MatchSummaryResponse(Guid MatchId, GameMode Mode, int RoundCount, DateTimeOffset EndedAt, IReadOnlyList<StandingDto> Standings)
{
    public static MatchSummaryResponse From(MatchSummary summary) =>
        new(summary.MatchId, summary.Mode, summary.RoundCount, summary.EndedAt, summary.Standings.Select(StandingDto.From).ToList());
}

// ------------------------------------------------------------------ Community Challenge

public sealed record ChallengeEntryRequest([Required] Composition Composition);

public sealed record ChallengeEntryDto(
    Guid Id,
    string Nickname,
    string Avatar,
    Composition Composition,
    int Likes,
    bool LikedByYou,
    bool IsYours,
    DateTimeOffset CreatedAt)
{
    public static ChallengeEntryDto From(ChallengeEntry entry, Guid viewerId) =>
        new(entry.Id, entry.Nickname, entry.Avatar, entry.Composition, entry.Likes, entry.LikedByViewer, entry.UserId == viewerId, entry.CreatedAt);
}

/// <summary>Yesterday's prompt and its most liked pictures.</summary>
public sealed record ChallengePodiumDto(DateOnly Day, string Prompt, IReadOnlyList<ChallengeEntryDto> Top);

/// <param name="YourEntry">Your picture for today, if you have made one.</param>
/// <param name="Entries">Today's gallery, most liked first.</param>
public sealed record ChallengeResponse(
    DateOnly Day,
    string Prompt,
    DateTimeOffset EndsAt,
    DateTimeOffset ServerNow,
    ChallengeEntryDto? YourEntry,
    IReadOnlyList<ChallengeEntryDto> Entries,
    int EntryCount,
    ChallengePodiumDto? Yesterday);

// ------------------------------------------------------------------ real-time (SignalR)

public sealed record RoomSettingsDto(
    GameMode Mode,
    int Rounds,
    int CreationSeconds,
    int VotingSeconds,
    int MaxPlayers,
    bool AllowCustomStickers = true,
    bool AllowText = true,
    int MaxStickers = 0,
    int StickerPackSize = 0,
    bool FasterEachRound = false,
    IReadOnlyList<string>? CustomPrompts = null,
    int CustomPromptCount = 0,
    bool PlayersWritePrompts = false)
{
    /// <param name="includePrompts">
    /// Only the host sees the prompts they wrote; the others only see how many there are, so the
    /// prompts are still a surprise.
    /// </param>
    public static RoomSettingsDto From(RoomSettings settings, bool includePrompts = true) =>
        new(
            settings.Mode,
            settings.Rounds,
            settings.CreationSeconds,
            settings.VotingSeconds,
            settings.MaxPlayers,
            settings.AllowCustomStickers,
            settings.AllowText,
            settings.MaxStickers,
            settings.StickerPackSize,
            settings.FasterEachRound,
            includePrompts ? settings.CustomPrompts ?? [] : [],
            settings.CustomPrompts?.Count ?? 0,
            settings.PlayersWritePrompts);

    public RoomSettings ToDomain() =>
        new(Mode, Rounds, CreationSeconds, VotingSeconds, MaxPlayers, AllowCustomStickers, AllowText, MaxStickers, StickerPackSize, FasterEachRound, CustomPrompts, PlayersWritePrompts);
}

public sealed record PlayerDto(
    Guid Id,
    string Nickname,
    string Avatar,
    bool IsHost,
    bool IsConnected,
    bool HasLeft,
    int Score,
    bool HasSubmitted,
    bool HasVoted,
    bool IsActiveTurn,
    bool IsJudge = false);

/// <summary>
/// Everything one player needs to render the room. Built per viewer so that hidden
/// information (other players' work during creation, authors during voting) never
/// leaves the server.
/// </summary>
public sealed record RoomStateDto(
    string Code,
    Guid YouId,
    Guid HostId,
    RoomSettingsDto Settings,
    RoomPhase Phase,
    DateTimeOffset ServerNow,
    DateTimeOffset? PhaseEndsAt,
    IReadOnlyList<PlayerDto> Players,
    CompetitiveStateDto? Competitive,
    TelephoneStateDto? Telephone,
    IReadOnlyList<StandingDto>? Standings,
    ExquisiteStateDto? Exquisite = null,
    GameMode? MatchMode = null,
    PromptWritingDto? PromptWriting = null,
    DateTimeOffset? PlayStartsAt = null,
    SoloStudioDto? Solo = null);

/// <summary>Solo: everyone's pictures.</summary>
/// <param name="YourPictureId">The picture the viewer is working on, if any.</param>
/// <param name="Pictures">Every picture, oldest first.</param>
/// <param name="HelpRequests">People asking the viewer whether they may help with one of the viewer's pictures.</param>
/// <param name="MaxPicturesEach">How many pictures one player can start.</param>
public sealed record SoloStudioDto(
    Guid? YourPictureId,
    IReadOnlyList<SoloPictureDto> Pictures,
    IReadOnlyList<HelpRequestDto> HelpRequests,
    int MaxPicturesEach);

/// <param name="Composition">
/// Sent when the viewer can work on the picture, when someone is working on it right now (so others
/// can watch), and at the end. Otherwise null, to keep the snapshot small.
/// </param>
/// <param name="Version">Goes up with every change.</param>
/// <param name="HelperIds">Who the owner lets help right now.</param>
/// <param name="MadeWithIds">Everyone besides the owner who changed the picture, even if they stopped helping.</param>
/// <param name="WorkingIds">Who has this picture open right now.</param>
/// <param name="YourRequest">The viewer's request to help: "pending", "declined" or null.</param>
public sealed record SoloPictureDto(
    Guid Id,
    Guid OwnerId,
    string OwnerNickname,
    string Idea,
    Composition? Composition,
    int Version,
    IReadOnlyList<Guid> HelperIds,
    IReadOnlyList<Guid> MadeWithIds,
    IReadOnlyList<Guid> WorkingIds,
    bool CanEdit,
    string? YourRequest,
    IReadOnlyList<string>? StickerPack);

public sealed record HelpRequestDto(Guid PictureId, Guid RequesterId, string RequesterNickname);

/// <summary>Before the first round, while everyone writes a prompt.</summary>
/// <param name="YourPrompt">What the viewer wrote, once they have.</param>
/// <param name="Written">How many players have written theirs.</param>
/// <param name="Writers">How many players are writing.</param>
/// <param name="Sides">Versus: a prompt is two sides, "A vs B".</param>
public sealed record PromptWritingDto(string? YourPrompt, int Written, int Writers, bool Sides);

/// <param name="Votes">Votes, or in Secret Prompt the number of players who guessed the prompt right.</param>
/// <param name="YourGuess">Secret Prompt: the option the viewer picked for this creation.</param>
/// <param name="Prompt">Secret Prompt: the creation's real prompt, shown with the results.</param>
public sealed record SubmissionDto(
    Guid Id,
    Composition Composition,
    bool IsYours,
    Guid? AuthorId,
    string? AuthorNickname,
    int? Votes,
    int? Points,
    int? YourGuess = null,
    string? Prompt = null,
    int? Duel = null,
    string? Side = null);

public sealed record HighlightDto(int RoundNumber, string Prompt, SubmissionDto Submission);

/// <param name="Prompt">The viewer's prompt (their own secret one in Secret Prompt).</param>
/// <param name="Base">Locked starting stickers to build on, if the mode has them.</param>
/// <param name="Reference">Knock-Off: the picture to copy, while it can be seen.</param>
/// <param name="ReferenceVisibleUntil">Knock-Off: when the picture disappears.</param>
/// <param name="StickerPack">The only stickers allowed this round, or null for all.</param>
/// <param name="PromptOptions">Secret Prompt: the prompts to guess from.</param>
public sealed record CompetitiveStateDto(
    int RoundNumber,
    int TotalRounds,
    string Prompt,
    bool YouSubmitted,
    Composition? YourSubmission,
    IReadOnlyList<SubmissionDto> Submissions,
    Guid? YourVote,
    IReadOnlyList<HighlightDto> Highlights,
    Composition? Base = null,
    Composition? Reference = null,
    DateTimeOffset? ReferenceVisibleUntil = null,
    IReadOnlyList<string>? StickerPack = null,
    IReadOnlyList<string>? PromptOptions = null,
    VersusDto? Versus = null);

/// <param name="YourSide">"left" or "right", or null when you judge this round.</param>
public sealed record VersusDto(string Left, string Right, string? YourSide, IReadOnlyList<DuelDto> Duels);

/// <param name="IsYours">You are one of the two players in this duel.</param>
/// <param name="CanVote">Both sides made something and it is not your duel.</param>
/// <param name="YourVote">The creation you voted for in this duel.</param>
public sealed record DuelDto(int Number, bool IsYours, bool CanVote, Guid? YourVote);

/// <param name="Text">Story Mode: the written part, for writing turns.</param>
public sealed record ChainLinkDto(int TurnNumber, Guid PlayerId, string Nickname, Composition Composition, bool Skipped, string? Text = null);

/// <param name="IsTextTurn">The current turn is for writing (Story Mode).</param>
/// <param name="TextToIllustrate">What the picture-maker illustrates: the latest written part or the opening.</param>
/// <param name="PictureToContinue">What the writer continues from; null means continue the opening.</param>
public sealed record StoryTurnDto(bool IsTextTurn, string? TextToIllustrate, Composition? PictureToContinue, string? Opening);

public sealed record TelephoneStateDto(
    int TurnNumber,
    int TotalTurns,
    Guid? ActivePlayerId,
    string? ActivePlayerNickname,
    bool IsYourTurn,
    string? Prompt,
    Composition? StartingComposition,
    IReadOnlyList<ChainLinkDto> RevealedLinks,
    int TotalLinks,
    IReadOnlyList<string>? StickerPack = null,
    StoryTurnDto? Story = null);

public sealed record CreaturePartDto(string Section, Guid PlayerId, string Nickname, Composition Composition, bool Skipped);

public sealed record CreatureDto(int Number, string Theme, IReadOnlyList<CreaturePartDto> Parts);

/// <param name="Section">The part the viewer is making now ("head", "body" or "legs").</param>
/// <param name="PartAbove">The part above the viewer's, so they can line theirs up (only its edge is shown).</param>
public sealed record ExquisiteStateDto(
    int Step,
    int TotalSteps,
    IReadOnlyList<string> Sections,
    string? Section,
    string? Theme,
    bool YouSubmitted,
    Composition? YourPart,
    Composition? PartAbove,
    IReadOnlyList<string>? StickerPack,
    IReadOnlyList<CreatureDto> RevealedCreatures,
    int TotalCreatures);
