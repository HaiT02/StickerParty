using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StickerParty.Api.Gifs;
using StickerParty.Api.Infrastructure;

namespace StickerParty.Api.Controllers;

/// <summary>Searches GIPHY for animated stickers and GIFs to put in a picture.</summary>
[ApiController]
[Route("api/gifs")]
[Produces("application/json")]
[Authorize]
[EnableRateLimiting(RateLimitPolicies.Gifs)]
public sealed class GifsController(IGifSearch gifs) : ControllerBase
{
    /// <summary>A page of results for <paramref name="search"/>, or what is trending when it is empty.</summary>
    [HttpGet]
    [ProducesResponseType<GifPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<GifPage>> Search(
        [FromQuery] string? search,
        [FromQuery] GifKind kind = GifKind.Stickers,
        [FromQuery] int offset = 0,
        CancellationToken cancellationToken = default) =>
        Ok(await gifs.SearchAsync(kind, search, offset, cancellationToken));
}
