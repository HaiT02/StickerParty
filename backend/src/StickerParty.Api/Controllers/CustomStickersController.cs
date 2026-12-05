using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;
using StickerParty.Api.Auth;
using StickerParty.Api.Contracts;
using StickerParty.Api.Infrastructure;
using StickerParty.Domain;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Stickers;

namespace StickerParty.Api.Controllers;

/// <summary>
/// Player-made stickers. Any player can upload a picture to use it in a game; accounts can also
/// keep a library of them. Guests keep their library in their own browser instead.
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class CustomStickersController(ICustomStickerStore store, TimeProvider time) : ControllerBase
{
    // Multipart framing adds a little to the file itself.
    private const long MaxRequestBytes = CustomImage.MaxBytes + (64 * 1024);

    /// <summary>Uploads a picture so it can be placed on a canvas and seen by the other players.</summary>
    [HttpPost("api/images")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Uploads)]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [ProducesResponseType<ImageUploadResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ImageUploadResponse>> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        var imageId = await SaveAsync(file, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, new ImageUploadResponse(imageId, CustomImage.StickerIdFor(imageId), ImageUrl(imageId)));
    }

    /// <summary>Serves an uploaded picture. Pictures never change, so browsers may cache them for good.</summary>
    [HttpGet("api/images/{id:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var image = await store.GetImageAsync(id, cancellationToken);
        if (image is null)
        {
            return NotFound();
        }

        // Opened directly, the picture runs in a sandbox with nothing allowed but itself.
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; img-src 'self'; sandbox";
        Response.Headers.CacheControl = "public, max-age=31536000, immutable";
        return File(image.Data, image.ContentType, lastModified: null, entityTag: new EntityTagHeaderValue($"\"{image.Sha256}\""));
    }

    /// <summary>The logged-in account's saved custom stickers, oldest first.</summary>
    [HttpGet("api/accounts/me/stickers")]
    [Authorize]
    [ProducesResponseType<IReadOnlyList<SavedStickerResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<SavedStickerResponse>>> Library(CancellationToken cancellationToken)
    {
        RequireAccount();
        var stickers = await store.GetLibraryAsync(User.GetUserId(), cancellationToken);
        return Ok(stickers.Select(ToResponse).ToList());
    }

    /// <summary>Uploads a picture and saves it to the account's library.</summary>
    [HttpPost("api/accounts/me/stickers")]
    [Authorize]
    [EnableRateLimiting(RateLimitPolicies.Uploads)]
    [RequestSizeLimit(MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    [ProducesResponseType<SavedStickerResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<SavedStickerResponse>> Save(IFormFile file, [FromForm] string? name, CancellationToken cancellationToken)
    {
        RequireAccount();
        var imageId = await SaveAsync(file, cancellationToken);
        var saved = await store.AddToLibraryAsync(User.GetUserId(), imageId, CustomImage.NormalizeName(name), time.GetUtcNow(), cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ToResponse(saved));
    }

    [HttpDelete("api/accounts/me/stickers/{id:guid}")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        RequireAccount();
        return await store.RemoveFromLibraryAsync(User.GetUserId(), id, cancellationToken)
            ? NoContent()
            : Problem(statusCode: StatusCodes.Status404NotFound, title: "That sticker is not in your library.");
    }

    private async Task<Guid> SaveAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            throw new GameRuleException(ErrorCodes.InvalidImage, "Choose a picture to upload.");
        }

        if (file.Length > CustomImage.MaxBytes)
        {
            throw new GameRuleException(ErrorCodes.InvalidImage, $"Stickers can be at most {CustomImage.MaxBytes / (1024 * 1024)} MB.");
        }

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        var data = buffer.ToArray();

        // The real format comes from the bytes, not from the file name or the browser.
        var info = CustomImage.Inspect(data);
        return await store.SaveImageAsync(User.GetUserId(), data, info.ContentType, time.GetUtcNow(), cancellationToken);
    }

    private void RequireAccount()
    {
        if (User.GetUsername() is null)
        {
            throw new GameRuleException(ErrorCodes.AccountRequired, "Log in to save stickers to an account. Guests keep them on this device.");
        }
    }

    private static string ImageUrl(Guid imageId) => $"/api/images/{imageId}";

    private static SavedStickerResponse ToResponse(SavedSticker sticker) =>
        new(sticker.Id, sticker.ImageId, CustomImage.StickerIdFor(sticker.ImageId), sticker.Name, ImageUrl(sticker.ImageId), sticker.CreatedAt);
}
