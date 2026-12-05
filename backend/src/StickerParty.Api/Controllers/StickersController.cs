using Microsoft.AspNetCore.Mvc;
using StickerParty.Api.Contracts;
using StickerParty.Domain.Abstractions;

namespace StickerParty.Api.Controllers;

[ApiController]
[Route("api/stickers")]
[Produces("application/json")]
public sealed class StickersController(IStickerLibrary library) : ControllerBase
{
    /// <summary>Searches the built-in sticker library by name, keyword or category.</summary>
    [HttpGet]
    [ResponseCache(Duration = 300)]
    [ProducesResponseType<IReadOnlyList<StickerResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StickerResponse>>> Search(
        [FromQuery] string? search,
        [FromQuery] string? category,
        CancellationToken cancellationToken)
    {
        var stickers = await library.SearchAsync(search, category, cancellationToken);
        return Ok(stickers.Select(StickerResponse.From).ToList());
    }
}
