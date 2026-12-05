using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StickerParty.Api.Auth;
using StickerParty.Api.Contracts;
using StickerParty.Api.Infrastructure;
using StickerParty.Api.Realtime;
using StickerParty.Domain;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Rooms;

namespace StickerParty.Api.Controllers;

[ApiController]
[Route("api/rooms")]
[Produces("application/json")]
public sealed class RoomsController(RoomService rooms, IGameArchive archive) : ControllerBase
{
    private const int MatchHistorySize = 5;

    /// <summary>Creates a private room with the caller as host.</summary>
    [HttpPost]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Strict)]
    [ProducesResponseType<RoomSummaryResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<RoomSummaryResponse>> Create(CancellationToken cancellationToken)
    {
        var room = await rooms.CreateRoomAsync(User.GetUserId(), User.GetNickname(), User.GetAvatar(), cancellationToken);
        var summary = rooms.GetSummary(room.Code)!;
        return CreatedAtAction(nameof(Get), new { code = room.Code }, summary);
    }

    /// <summary>Checks whether a room exists and can be joined (used before showing the join form).</summary>
    [HttpGet("{code}")]
    [ProducesResponseType<RoomSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<RoomSummaryResponse> Get(string code) =>
        rooms.GetSummary(NormalizeCode(code)) ?? throw RoomNotFound();

    /// <summary>Adds the caller to the room. The client then connects to the hub.</summary>
    [HttpPost("{code}/players")]
    [Authorize]
    [ProducesResponseType<RoomSummaryResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RoomSummaryResponse>> Join(string code, CancellationToken cancellationToken)
    {
        var normalized = NormalizeCode(code);
        await rooms.JoinRoomAsync(normalized, User.GetUserId(), User.GetNickname(), User.GetAvatar(), cancellationToken);
        return Ok(rooms.GetSummary(normalized));
    }

    /// <summary>Recently completed matches in this room, read from the database.</summary>
    [HttpGet("{code}/matches")]
    [ProducesResponseType<IReadOnlyList<MatchSummaryResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<MatchSummaryResponse>>> Matches(string code, CancellationToken cancellationToken)
    {
        var room = rooms.Find(NormalizeCode(code)) ?? throw RoomNotFound();
        var matches = await archive.GetRecentMatchesAsync(room.Id, MatchHistorySize, cancellationToken);
        return Ok(matches.Select(MatchSummaryResponse.From).ToList());
    }

    private static string NormalizeCode(string code) =>
        RoomCode.TryNormalize(code, out var normalized)
            ? normalized
            : throw new GameRuleException(ErrorCodes.InvalidRoomCode, $"Room codes are {RoomCode.Length} letters or digits.");

    private static GameRuleException RoomNotFound() =>
        new(ErrorCodes.RoomNotFound, "No room with that code exists. Check the code and try again.");
}
