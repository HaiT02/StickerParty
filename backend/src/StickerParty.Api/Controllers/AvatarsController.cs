using Microsoft.AspNetCore.Mvc;
using StickerParty.Api.Contracts;
using StickerParty.Domain.Players;

namespace StickerParty.Api.Controllers;

/// <summary>The characters a guest can pick on the start screen.</summary>
[ApiController]
[Route("api/avatars")]
[Produces("application/json")]
public sealed class AvatarsController : ControllerBase
{
    [HttpGet]
    [ResponseCache(Duration = 3600)]
    [ProducesResponseType<IReadOnlyList<AvatarResponse>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<AvatarResponse>> List() =>
        Ok(Avatar.Characters
            .Select(c => new AvatarResponse(c.Id, c.Name, c.Description, c.AssetPath))
            .ToList());
}
