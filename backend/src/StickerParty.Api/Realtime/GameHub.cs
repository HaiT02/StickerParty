using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using StickerParty.Api.Auth;
using StickerParty.Api.Contracts;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Compositions;
using StickerParty.Domain.Rooms;
using StickerParty.Domain.Stickers;

namespace StickerParty.Api.Realtime;

/// <summary>
/// Real-time endpoint. The hub is deliberately thin: it identifies the caller and
/// forwards to <see cref="RoomService"/>; all rules live in the domain.
/// Server → client event: <c>roomState</c> (<see cref="RoomStateDto"/>).
/// </summary>
[Authorize]
public sealed class GameHub(RoomService rooms, ICustomStickerStore customStickers) : Hub
{
    private Guid UserId => Context.User!.GetUserId();

    public Task<RoomStateDto> JoinRoom(string code)
    {
        if (!RoomCode.TryNormalize(code, out var normalized))
        {
            throw new HubException("That room code is not valid.");
        }

        return rooms.ConnectAsync(Context.ConnectionId, UserId, normalized);
    }

    public Task LeaveRoom() => rooms.LeaveCurrentRoomAsync(UserId);

    public Task UpdateSettings(RoomSettingsDto settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return rooms.UpdateSettingsAsync(UserId, settings.ToDomain());
    }

    public Task StartMatch()
    {
        var userId = UserId;
        return rooms.ActAsync(userId, (room, now) => room.StartMatch(userId, now));
    }

    public async Task SubmitComposition(Composition composition)
    {
        var userId = UserId;

        // Custom stickers point at uploaded pictures; look them all up in one query.
        var customIds = (composition?.Items ?? [])
            .Select(item => CustomImage.TryParseStickerId(item?.StickerId, out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .Take(Composition.MaxItems)
            .ToList();
        var existing = await customStickers.FindExistingImagesAsync(customIds, Context.ConnectionAborted);

        var clean = Composition.Sanitize(
            composition,
            stickerId => StickerCatalog.Contains(stickerId) ||
                (CustomImage.TryParseStickerId(stickerId, out var imageId) && existing.Contains(imageId)));
        await rooms.ActAsync(userId, (room, now) => room.Submit(userId, clean, now));
    }

    public Task CastVote(Guid submissionId)
    {
        var userId = UserId;
        return rooms.ActAsync(userId, (room, now) => room.CastVote(userId, submissionId, now));
    }

    public Task GuessPrompt(Guid submissionId, int option)
    {
        var userId = UserId;
        return rooms.ActAsync(userId, (room, now) => room.GuessPrompt(userId, submissionId, option, now));
    }

    public Task Advance()
    {
        var userId = UserId;
        return rooms.ActAsync(userId, (room, now) => room.Advance(userId, now));
    }

    public Task ReturnToLobby()
    {
        var userId = UserId;
        return rooms.ActAsync(userId, (room, now) => room.ReturnToLobby(userId, now));
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await rooms.DisconnectAsync(Context.ConnectionId);
        await base.OnDisconnectedAsync(exception);
    }
}
