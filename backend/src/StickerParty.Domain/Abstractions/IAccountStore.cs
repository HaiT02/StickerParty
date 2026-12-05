namespace StickerParty.Domain.Abstractions;

/// <summary>A player with a user name and password. Guests have no account.</summary>
public sealed record AccountRecord(Guid UserId, string Username, string PasswordHash, string Nickname, string Avatar, DateTimeOffset CreatedAt);

/// <summary>Totals over every finished match a player took part in.</summary>
public sealed record PlayerStats(int MatchesPlayed, int Wins, int TotalPoints);

/// <summary>Port for account storage. Implemented in the Infrastructure project.</summary>
public interface IAccountStore
{
    Task<AccountRecord?> FindByUsernameAsync(string username, CancellationToken cancellationToken);

    Task<AccountRecord?> FindByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Creates a new player with an account. Throws <see cref="GameRuleException"/> if the name is taken.</summary>
    Task CreateAsync(Guid userId, string username, string passwordHash, string nickname, string avatar, DateTimeOffset createdAt, CancellationToken cancellationToken);

    /// <summary>
    /// Turns an existing guest into an account, keeping their id and match history.
    /// Returns false when the guest does not exist. Throws if the name is taken or the guest already has an account.
    /// </summary>
    Task<bool> UpgradeGuestAsync(Guid userId, string username, string passwordHash, string nickname, string avatar, CancellationToken cancellationToken);

    Task UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken cancellationToken);

    Task<PlayerStats> GetStatsAsync(Guid userId, CancellationToken cancellationToken);
}
