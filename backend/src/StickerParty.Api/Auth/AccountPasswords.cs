using Microsoft.AspNetCore.Identity;

namespace StickerParty.Api.Auth;

/// <summary>
/// Hashes and checks account passwords with ASP.NET Core Identity's <see cref="PasswordHasher{TUser}"/>
/// (salted PBKDF2 with HMAC-SHA512). Only the hash is stored.
/// </summary>
public sealed class AccountPasswords
{
    // The hasher needs a user type, but its algorithm does not use the user.
    private sealed class AccountUser;

    private static readonly AccountUser User = new();
    private readonly PasswordHasher<AccountUser> _hasher = new();

    // A real hash of a random password. Checking against it when a user name does not exist
    // takes as long as a real check, so response times do not reveal which names exist.
    private readonly Lazy<string> _decoyHash;

    public AccountPasswords()
    {
        _decoyHash = new Lazy<string>(() => _hasher.HashPassword(User, Guid.NewGuid().ToString("N")));
    }

    public string Hash(string password) => _hasher.HashPassword(User, password);

    public PasswordCheck Verify(string? hash, string password)
    {
        if (hash is null)
        {
            _hasher.VerifyHashedPassword(User, _decoyHash.Value, password);
            return PasswordCheck.Failed;
        }

        return _hasher.VerifyHashedPassword(User, hash, password) switch
        {
            PasswordVerificationResult.Success => PasswordCheck.Success,
            PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.SuccessRehashNeeded,
            _ => PasswordCheck.Failed,
        };
    }
}

public enum PasswordCheck
{
    Failed,
    Success,

    /// <summary>Correct, but hashed with older settings; store a new hash.</summary>
    SuccessRehashNeeded,
}
