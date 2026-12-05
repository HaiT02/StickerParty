namespace StickerParty.Domain.Players;

/// <summary>Rules for account user names, which are used to log in.</summary>
public static class Username
{
    public const int MinLength = 3;
    public const int MaxLength = 20;

    /// <summary>
    /// Trims the name and checks it. Only ASCII letters, digits, <c>_</c> and <c>-</c> are allowed,
    /// so two names cannot look the same while being different.
    /// </summary>
    public static string Normalize(string? input)
    {
        var value = input?.Trim() ?? string.Empty;

        if (value.Length is < MinLength or > MaxLength)
        {
            throw new GameRuleException(ErrorCodes.InvalidUsername, $"User names are {MinLength}–{MaxLength} characters long.");
        }

        if (!value.All(IsAllowed))
        {
            throw new GameRuleException(ErrorCodes.InvalidUsername, "User names can only use letters A–Z, digits, _ and -.");
        }

        if (!NameFilter.IsAllowed(value))
        {
            throw new GameRuleException(ErrorCodes.InvalidUsername, "That user name is not allowed. Pick something friendlier.");
        }

        return value;
    }

    /// <summary>The form used to look names up: "Robin" and "robin" are the same account.</summary>
    public static string ToKey(string username) => username.ToUpperInvariant();

    private static bool IsAllowed(char c) => char.IsAsciiLetterOrDigit(c) || c is '_' or '-';
}

/// <summary>Password rules. Length is what matters, so there are no rules about symbols or digits.</summary>
public static class Password
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    public static void Validate(string? password)
    {
        if (password is null || password.Length < MinLength)
        {
            throw new GameRuleException(ErrorCodes.InvalidPassword, $"Passwords need at least {MinLength} characters.");
        }

        if (password.Length > MaxLength)
        {
            throw new GameRuleException(ErrorCodes.InvalidPassword, $"Passwords can be at most {MaxLength} characters.");
        }
    }
}
