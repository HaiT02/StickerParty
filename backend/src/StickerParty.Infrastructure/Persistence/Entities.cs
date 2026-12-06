namespace StickerParty.Infrastructure.Persistence;

// Persistence models. They are kept separate from the domain model so the game rules
// do not depend on EF Core. All timestamps are stored as UTC.

public sealed class UserEntity
{
    public Guid Id { get; set; }

    public required string Nickname { get; set; }

    public required string Avatar { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Login name, or null for guests.</summary>
    public string? Username { get; set; }

    /// <summary>Upper-case user name for case-insensitive lookups. Unique.</summary>
    public string? NormalizedUsername { get; set; }

    /// <summary>Salted PBKDF2 hash from ASP.NET Core Identity's password hasher. Never the password itself.</summary>
    public string? PasswordHash { get; set; }
}

public sealed class GameRoomEntity
{
    public Guid Id { get; set; }

    public required string Code { get; set; }

    public Guid HostUserId { get; set; }

    public UserEntity? HostUser { get; set; }

    public required string SettingsJson { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<RoomPlayerEntity> Players { get; set; } = [];

    public List<MatchEntity> Matches { get; set; } = [];
}

public sealed class RoomPlayerEntity
{
    public Guid Id { get; set; }

    public Guid RoomId { get; set; }

    public Guid UserId { get; set; }

    public UserEntity? User { get; set; }

    public DateTime JoinedAt { get; set; }

    public bool IsHost { get; set; }
}

public sealed class MatchEntity
{
    public Guid Id { get; set; }

    public Guid RoomId { get; set; }

    public required string Mode { get; set; }

    public int RoundCount { get; set; }

    public DateTime StartedAt { get; set; }

    public DateTime EndedAt { get; set; }

    public List<MatchRoundEntity> Rounds { get; set; } = [];

    public List<MatchParticipantEntity> Participants { get; set; } = [];

    public List<SubmissionEntity> Submissions { get; set; } = [];
}

/// <summary>Round prompt. Added to the planned schema so prompts can be queried per round.</summary>
public sealed class MatchRoundEntity
{
    public Guid Id { get; set; }

    public Guid MatchId { get; set; }

    public int RoundNumber { get; set; }

    public required string Prompt { get; set; }
}

/// <summary>Final score per player. Added to the planned schema to make match history cheap to read.</summary>
public sealed class MatchParticipantEntity
{
    public Guid Id { get; set; }

    public Guid MatchId { get; set; }

    public Guid UserId { get; set; }

    public required string Nickname { get; set; }

    public int FinalScore { get; set; }

    public int Placement { get; set; }
}

public sealed class SubmissionEntity
{
    public Guid Id { get; set; }

    public Guid MatchId { get; set; }

    public int RoundNumber { get; set; }

    public Guid UserId { get; set; }

    public required string CompositionJson { get; set; }

    public DateTime SubmittedAt { get; set; }

    public List<VoteEntity> Votes { get; set; } = [];
}

public sealed class VoteEntity
{
    public Guid Id { get; set; }

    public Guid SubmissionId { get; set; }

    public Guid VoterUserId { get; set; }

    public DateTime CreatedAt { get; set; }
}

/// <summary>A picture uploaded by a player. Shared by id so everyone in a room can see it.</summary>
public sealed class UploadedImageEntity
{
    public Guid Id { get; set; }

    public Guid OwnerUserId { get; set; }

    public required string ContentType { get; set; }

    public required byte[] Data { get; set; }

    /// <summary>Hex SHA-256 of <see cref="Data"/>, so the same picture is stored once per owner.</summary>
    public required string Sha256 { get; set; }

    public DateTime CreatedAt { get; set; }
}

/// <summary>A custom sticker saved to an account's library.</summary>
public sealed class SavedStickerEntity
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid ImageId { get; set; }

    public UploadedImageEntity? Image { get; set; }

    public required string Name { get; set; }

    public DateTime CreatedAt { get; set; }
}

public sealed class StickerAssetEntity
{
    public required string Id { get; set; }

    public required string Name { get; set; }

    public required string Category { get; set; }

    public string? AssetPath { get; set; }

    public string? Emoji { get; set; }

    public required string Keywords { get; set; }

    public bool IsBuiltIn { get; set; }
}

/// <summary>A picture made for a day's Community Challenge. One per player and day.</summary>
public sealed class ChallengeEntryEntity
{
    public Guid Id { get; set; }

    public DateOnly Day { get; set; }

    public Guid UserId { get; set; }

    /// <summary>Name and character when the picture was made, so the gallery keeps them.</summary>
    public required string Nickname { get; set; }

    public required string Avatar { get; set; }

    public required string CompositionJson { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<ChallengeLikeEntity> Likes { get; set; } = [];
}

public sealed class ChallengeLikeEntity
{
    public Guid EntryId { get; set; }

    public Guid UserId { get; set; }

    public DateTime CreatedAt { get; set; }
}
