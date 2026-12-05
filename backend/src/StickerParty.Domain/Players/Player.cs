namespace StickerParty.Domain.Players;

/// <summary>A guest player inside a room. Identity is the guest user id.</summary>
public sealed class Player
{
    internal Player(Guid id, string nickname, string avatar, DateTimeOffset joinedAt)
    {
        Id = id;
        Nickname = nickname;
        Avatar = avatar;
        JoinedAt = joinedAt;
        // A player counts as disconnected until a real-time connection is opened.
        DisconnectedAt = joinedAt;
    }

    public Guid Id { get; }

    public string Nickname { get; internal set; }

    /// <summary>Sticker id of the character the player picked (see <see cref="Players.Avatar"/>).</summary>
    public string Avatar { get; internal set; }

    public DateTimeOffset JoinedAt { get; }

    public bool IsConnected { get; private set; }

    public DateTimeOffset? DisconnectedAt { get; private set; }

    /// <summary>True when the player left during a match. They are removed when the match ends.</summary>
    public bool HasLeft { get; internal set; }

    public int Score { get; internal set; }

    /// <summary>Connected and still part of the room.</summary>
    public bool IsPresent => IsConnected && !HasLeft;

    internal void MarkConnected()
    {
        IsConnected = true;
        DisconnectedAt = null;
    }

    internal void MarkDisconnected(DateTimeOffset now)
    {
        if (IsConnected || DisconnectedAt is null)
        {
            IsConnected = false;
            DisconnectedAt = now;
        }
    }
}
