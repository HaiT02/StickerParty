using System.ComponentModel.DataAnnotations;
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

public sealed record AvatarResponse(string Id, string Name, string AssetPath);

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
    bool FasterEachRound = false)
{
    public static RoomSettingsDto From(RoomSettings settings) =>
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
            settings.FasterEachRound);

    public RoomSettings ToDomain() =>
        new(Mode, Rounds, CreationSeconds, VotingSeconds, MaxPlayers, AllowCustomStickers, AllowText, MaxStickers, StickerPackSize, FasterEachRound);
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
    bool IsActiveTurn);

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
    GameMode? MatchMode = null);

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
    string? Prompt = null);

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
    IReadOnlyList<string>? PromptOptions = null);

public sealed record ChainLinkDto(int TurnNumber, Guid PlayerId, string Nickname, Composition Composition, bool Skipped);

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
    IReadOnlyList<string>? StickerPack = null);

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
