using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StickerParty.Api.Auth;
using StickerParty.Api.Contracts;
using StickerParty.Api.Gifs;
using StickerParty.Api.Infrastructure;
using StickerParty.Api.Realtime;
using StickerParty.Domain;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Challenges;

namespace StickerParty.Api.Controllers;

/// <summary>
/// Community Challenge: a new prompt every day (UTC). Anyone can make one picture for it without
/// a room, look at what others made and like their favourites.
/// </summary>
[ApiController]
[Route("api/challenge")]
[Produces("application/json")]
[Authorize]
public sealed class ChallengeController(IChallengeStore store, ICustomStickerStore customStickers, IGifSearch gifs, TimeProvider time)
    : ControllerBase
{
    /// <summary>Today's prompt, your picture, the gallery and yesterday's best.</summary>
    [HttpGet]
    [ProducesResponseType<ChallengeResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ChallengeResponse>> Today(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var day = DailyChallenge.DayOf(now);
        var viewerId = User.GetUserId();

        var entries = await store.GetEntriesAsync(day, viewerId, DailyChallenge.GallerySize, cancellationToken);
        var yours = await store.FindEntryByAsync(day, viewerId, cancellationToken);
        var count = await store.CountEntriesAsync(day, cancellationToken);

        var yesterday = day.AddDays(-1);
        var top = await store.GetEntriesAsync(yesterday, viewerId, DailyChallenge.PodiumSize, cancellationToken);

        return Ok(new ChallengeResponse(
            day,
            DailyChallenge.PromptFor(day),
            DailyChallenge.EndsAt(day),
            now,
            yours is null ? null : ChallengeEntryDto.From(yours, viewerId),
            entries.Select(e => ChallengeEntryDto.From(e, viewerId)).ToList(),
            count,
            top.Count == 0 ? null : new ChallengePodiumDto(yesterday, DailyChallenge.PromptFor(yesterday), top.Select(e => ChallengeEntryDto.From(e, viewerId)).ToList())));
    }

    /// <summary>Hands in your picture for today. One per player and day.</summary>
    [HttpPost("entries")]
    [EnableRateLimiting(RateLimitPolicies.Strict)]
    [ProducesResponseType<ChallengeEntryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ChallengeEntryDto>> Enter(ChallengeEntryRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var composition = await CompositionInput.SanitizeAsync(request.Composition, customStickers, gifs, cancellationToken);
        if (composition.IsEmpty)
        {
            throw new GameRuleException(ErrorCodes.InvalidComposition, "Add at least one sticker or some text before you hand it in.");
        }

        var now = time.GetUtcNow();
        var day = DailyChallenge.DayOf(now);
        var userId = User.GetUserId();
        var id = Guid.NewGuid();

        if (!await store.AddEntryAsync(id, day, userId, User.GetNickname(), User.GetAvatar(), composition, now, cancellationToken))
        {
            throw new GameRuleException(ErrorCodes.AlreadyEntered, "You have already made a picture for today's challenge. Come back tomorrow!");
        }

        var entry = await store.FindEntryAsync(id, userId, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ChallengeEntryDto.From(entry!, userId));
    }

    /// <summary>Likes a picture from today's challenge.</summary>
    [HttpPut("entries/{id:guid}/like")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Like(Guid id, CancellationToken cancellationToken) => SetLike(id, liked: true, cancellationToken);

    /// <summary>Takes a like back.</summary>
    [HttpDelete("entries/{id:guid}/like")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Unlike(Guid id, CancellationToken cancellationToken) => SetLike(id, liked: false, cancellationToken);

    private async Task<IActionResult> SetLike(Guid id, bool liked, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var userId = User.GetUserId();
        var entry = await store.FindEntryAsync(id, userId, cancellationToken)
            ?? throw new GameRuleException(ErrorCodes.EntryNotFound, "That picture does not exist.");

        if (entry.Day != DailyChallenge.DayOf(now))
        {
            throw new GameRuleException(ErrorCodes.WrongPhase, "That challenge has ended.");
        }

        if (entry.UserId == userId)
        {
            throw new GameRuleException(ErrorCodes.SelfVote, "You cannot like your own picture.");
        }

        await store.SetLikeAsync(id, userId, liked, now, cancellationToken);
        return NoContent();
    }
}
