using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StickerParty.Api.Auth;
using StickerParty.Api.Contracts;
using StickerParty.Api.Infrastructure;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Players;

namespace StickerParty.Api.Controllers;

/// <summary>Guest identities: a nickname and a signed token, no account or password.</summary>
[ApiController]
[Route("api/guests")]
[Produces("application/json")]
public sealed class GuestsController(IGameArchive archive, GuestTokenService tokens, TimeProvider time) : ControllerBase
{
    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.Strict)]
    [ProducesResponseType<GuestResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GuestResponse>> Create(CreateGuestRequest request, CancellationToken cancellationToken)
    {
        var nickname = Nickname.Normalize(request.Nickname);
        var userId = Guid.NewGuid();
        var avatar = Avatar.Normalize(request.Avatar, userId);

        await archive.SaveGuestAsync(userId, nickname, avatar, time.GetUtcNow(), cancellationToken);

        return StatusCode(StatusCodes.Status201Created, tokens.Issue(userId, nickname, avatar));
    }

    /// <summary>Changes nickname and character, and returns a fresh token with the new values.</summary>
    [HttpPut("me")]
    [Authorize]
    [ProducesResponseType<GuestResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GuestResponse>> Rename(CreateGuestRequest request, CancellationToken cancellationToken)
    {
        var nickname = Nickname.Normalize(request.Nickname);
        var userId = User.GetUserId();
        var avatar = request.Avatar is null ? User.GetAvatar() : Avatar.Normalize(request.Avatar, userId);

        if (!await archive.UpdateGuestAsync(userId, nickname, avatar, cancellationToken))
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Guest not found. Create a new guest instead.");
        }

        return Ok(tokens.Issue(userId, nickname, avatar, User.GetUsername()));
    }
}
