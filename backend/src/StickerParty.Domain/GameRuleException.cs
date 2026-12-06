namespace StickerParty.Domain;

/// <summary>
/// Thrown when a player tries to do something the game rules do not allow.
/// The <see cref="Code"/> is a stable, machine-readable identifier that the API
/// maps to HTTP status codes and the client can react to.
/// </summary>
public sealed class GameRuleException : Exception
{
    public GameRuleException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}

public static class ErrorCodes
{
    public const string InvalidNickname = "invalid_nickname";
    public const string InvalidAvatar = "invalid_avatar";
    public const string NicknameTaken = "nickname_taken";
    public const string InvalidRoomCode = "invalid_room_code";
    public const string RoomNotFound = "room_not_found";
    public const string RoomFull = "room_full";
    public const string MatchInProgress = "match_in_progress";
    public const string NotInRoom = "not_in_room";
    public const string NotHost = "not_host";
    public const string InvalidSettings = "invalid_settings";
    public const string NotEnoughPlayers = "not_enough_players";
    public const string WrongPhase = "wrong_phase";
    public const string AlreadySubmitted = "already_submitted";
    public const string NotYourTurn = "not_your_turn";
    public const string InvalidComposition = "invalid_composition";
    public const string UnknownSubmission = "unknown_submission";
    public const string SelfVote = "self_vote";
    public const string AlreadyVoted = "already_voted";
    public const string InvalidGuess = "invalid_guess";
    public const string InvalidPrompt = "invalid_prompt";
    public const string GifsUnavailable = "gifs_unavailable";
    public const string AlreadyEntered = "already_entered";
    public const string EntryNotFound = "entry_not_found";
    public const string InvalidUsername = "invalid_username";
    public const string InvalidPassword = "invalid_password";
    public const string UsernameTaken = "username_taken";
    public const string InvalidCredentials = "invalid_credentials";
    public const string AlreadyHasAccount = "already_has_account";
    public const string AccountRequired = "account_required";
    public const string InvalidImage = "invalid_image";
    public const string StickerLibraryFull = "sticker_library_full";
}
