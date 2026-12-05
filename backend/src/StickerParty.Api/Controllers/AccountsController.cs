using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StickerParty.Api.Auth;
using StickerParty.Api.Contracts;
using StickerParty.Api.Infrastructure;
using StickerParty.Domain;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Players;

namespace StickerParty.Api.Controllers;

/// <summary>
/// Optional accounts: a user name and password that keep a player's name, character and stats
/// across devices. Playing as a guest still works without one.
/// </summary>
[ApiController]
[Route("api/accounts")]
[Produces("application/json")]
public sealed class AccountsController(
    IAccountStore accounts,
    AccountPasswords passwords,
    GuestTokenService tokens,
    TimeProvider time) : ControllerBase
{
    /// <summary>
    /// Creates an account. When called with a guest token, that guest becomes the account,
    /// so their match history is kept.
    /// </summary>
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Strict)]
    [ProducesResponseType<GuestResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GuestResponse>> Create(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var username = Username.Normalize(request.Username);
        Password.Validate(request.Password);

        var isGuest = User.Identity?.IsAuthenticated == true;
        var userId = isGuest ? User.GetUserId() : Guid.NewGuid();
        var nickname = Nickname.Normalize(request.Nickname ?? (isGuest ? User.GetNickname() : username));
        var avatar = request.Avatar is null && isGuest ? User.GetAvatar() : Avatar.Normalize(request.Avatar, userId);
        var hash = passwords.Hash(request.Password);

        var upgraded = isGuest && await accounts.UpgradeGuestAsync(userId, username, hash, nickname, avatar, cancellationToken);
        if (!upgraded)
        {
            // No guest yet, or the guest's token outlived its database row: start fresh.
            userId = isGuest ? Guid.NewGuid() : userId;
            await accounts.CreateAsync(userId, username, hash, nickname, avatar, time.GetUtcNow(), cancellationToken);
        }

        return StatusCode(StatusCodes.Status201Created, tokens.Issue(userId, nickname, avatar, username));
    }

    [HttpPost("login")]
    [EnableRateLimiting(RateLimitPolicies.Strict)]
    [ProducesResponseType<GuestResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<GuestResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var account = await accounts.FindByUsernameAsync(request.Username.Trim(), cancellationToken);
        var check = passwords.Verify(account?.PasswordHash, request.Password);

        // The same message whether the name or the password was wrong.
        if (account is null || check == PasswordCheck.Failed)
        {
            throw new GameRuleException(ErrorCodes.InvalidCredentials, "Wrong user name or password.");
        }

        if (check == PasswordCheck.SuccessRehashNeeded)
        {
            await accounts.UpdatePasswordHashAsync(account.UserId, passwords.Hash(request.Password), cancellationToken);
        }

        return Ok(tokens.Issue(account.UserId, account.Nickname, account.Avatar, account.Username));
    }

    /// <summary>The logged-in account with stats over all finished matches.</summary>
    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType<AccountResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AccountResponse>> Me(CancellationToken cancellationToken)
    {
        var account = await accounts.FindByUserIdAsync(User.GetUserId(), cancellationToken);
        if (account is null)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "You are playing as a guest. Create an account to keep your stats.");
        }

        var stats = await accounts.GetStatsAsync(account.UserId, cancellationToken);
        return Ok(new AccountResponse(
            account.UserId,
            account.Username,
            account.Nickname,
            account.Avatar,
            account.CreatedAt,
            new PlayerStatsDto(stats.MatchesPlayed, stats.Wins, stats.TotalPoints)));
    }
}
