using StickerParty.Domain.Compositions;

namespace StickerParty.Domain.Matches;

/// <summary>
/// One picture in a Solo match. Its owner can always change it; others only after the owner said yes
/// to their request to help. Everyone can watch the pictures that are being worked on.
/// </summary>
public sealed class SoloPicture
{
    private readonly HashSet<Guid> _helpers = [];
    private readonly List<Guid> _madeWith = [];

    internal SoloPicture(Guid id, Guid ownerId, string idea, IReadOnlyList<string>? stickerPack, DateTimeOffset createdAt)
    {
        Id = id;
        OwnerId = ownerId;
        Idea = idea;
        StickerPack = stickerPack;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; }

    public Guid OwnerId { get; }

    /// <summary>A prompt offered as an idea. Nobody has to follow it.</summary>
    public string Idea { get; }

    /// <summary>The only built-in stickers allowed in this picture, or null for all of them.</summary>
    public IReadOnlyList<string>? StickerPack { get; }

    public Composition Composition { get; internal set; } = Composition.Empty;

    /// <summary>Goes up with every change, so browsers can tell a newer picture from an older one.</summary>
    public int Version { get; internal set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset UpdatedAt { get; internal set; }

    public IReadOnlyCollection<Guid> Helpers => _helpers;

    /// <summary>Everyone besides the owner who changed the picture, in the order they first did, even if they stopped helping.</summary>
    public IReadOnlyList<Guid> MadeWith => _madeWith;

    public bool CanEdit(Guid playerId) => playerId == OwnerId || _helpers.Contains(playerId);

    internal void ChangedBy(Guid playerId)
    {
        if (playerId != OwnerId && !_madeWith.Contains(playerId))
        {
            _madeWith.Add(playerId);
        }
    }

    internal bool AddHelper(Guid playerId) => _helpers.Add(playerId);

    internal bool RemoveHelper(Guid playerId) => _helpers.Remove(playerId);
}

/// <summary>Someone asked the owner of a picture whether they may help with it.</summary>
public sealed record HelpRequest(Guid PictureId, Guid RequesterId, DateTimeOffset AskedAt);

/// <summary>
/// Solo: each player has a gallery of their own pictures and works on one at a time. They can go back
/// to an older picture or start a new one, watch what the others are making, and ask to help.
/// </summary>
public sealed class SoloStudio
{
    private readonly List<SoloPicture> _pictures = [];
    private readonly Dictionary<Guid, Guid> _activePicture = [];
    private readonly List<HelpRequest> _requests = [];
    private readonly HashSet<(Guid PictureId, Guid RequesterId)> _declined = [];

    /// <summary>Every picture, oldest first.</summary>
    public IReadOnlyList<SoloPicture> Pictures => _pictures;

    /// <summary>Requests the owners have not answered yet.</summary>
    public IReadOnlyList<HelpRequest> Requests => _requests;

    public SoloPicture? Find(Guid pictureId) => _pictures.Find(p => p.Id == pictureId);

    /// <summary>The picture a player is working on (their own or one they help with), if any.</summary>
    public SoloPicture? ActivePictureOf(Guid playerId) =>
        _activePicture.TryGetValue(playerId, out var id) ? Find(id) : null;

    /// <summary>Who is working on a picture right now.</summary>
    public IEnumerable<Guid> WorkingOn(Guid pictureId) =>
        _activePicture.Where(pair => pair.Value == pictureId).Select(pair => pair.Key);

    public int CountOwnedBy(Guid playerId) => _pictures.Count(p => p.OwnerId == playerId);

    public bool HasAsked(Guid pictureId, Guid requesterId) =>
        _requests.Exists(r => r.PictureId == pictureId && r.RequesterId == requesterId);

    public bool WasDeclined(Guid pictureId, Guid requesterId) => _declined.Contains((pictureId, requesterId));

    internal void Add(SoloPicture picture)
    {
        _pictures.Add(picture);
        _activePicture[picture.OwnerId] = picture.Id;
    }

    internal void Open(Guid playerId, Guid pictureId) => _activePicture[playerId] = pictureId;

    internal void Close(Guid playerId) => _activePicture.Remove(playerId);

    internal void Ask(HelpRequest request)
    {
        _declined.Remove((request.PictureId, request.RequesterId));
        _requests.Add(request);
    }

    internal bool Answer(Guid pictureId, Guid requesterId, bool allow)
    {
        var removed = _requests.RemoveAll(r => r.PictureId == pictureId && r.RequesterId == requesterId) > 0;
        if (removed && !allow)
        {
            _declined.Add((pictureId, requesterId));
        }

        return removed;
    }
}
