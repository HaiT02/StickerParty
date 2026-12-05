using Microsoft.AspNetCore.Mvc;
using StickerParty.Api.Contracts;
using StickerParty.Domain.Players;
using StickerParty.Domain.Stickers;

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
        Ok(Avatar.All
            .Select(id => StickerCatalog.Find(id)!)
            .Select(sticker => new AvatarResponse(sticker.Id, sticker.Name, sticker.AssetPath!))
            .ToList());
}
