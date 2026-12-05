using System.Collections.Concurrent;
using StickerParty.Domain.Rooms;

namespace StickerParty.Api.Realtime;

/// <summary>
/// In-memory index of live rooms and SignalR connections. This is the accepted MVP
/// limitation: live rooms are lost if the single backend instance restarts.
/// </summary>
public sealed class RoomRegistry
{
    private readonly ConcurrentDictionary<string, GameRoom> _rooms = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Guid, string> _roomByUser = new();
    private readonly ConcurrentDictionary<string, RoomConnection> _connections = new(StringComparer.Ordinal);

    public ICollection<GameRoom> Rooms => _rooms.Values;

    public GameRoom? Find(string code) => _rooms.GetValueOrDefault(code);

    public bool TryAdd(GameRoom room) => _rooms.TryAdd(room.Code, room);

    public void Remove(GameRoom room)
    {
        _rooms.TryRemove(room.Code, out _);

        foreach (var (userId, code) in _roomByUser)
        {
            if (code == room.Code)
            {
                _roomByUser.TryRemove(new KeyValuePair<Guid, string>(userId, code));
            }
        }

        foreach (var (connectionId, connection) in _connections)
        {
            if (connection.RoomCode == room.Code)
            {
                _connections.TryRemove(connectionId, out _);
            }
        }
    }

    public string? GetRoomCodeOf(Guid userId) => _roomByUser.GetValueOrDefault(userId);

    public void SetRoomOf(Guid userId, string code) => _roomByUser[userId] = code;

    public void ClearRoomOf(Guid userId, string code)
    {
        _roomByUser.TryRemove(new KeyValuePair<Guid, string>(userId, code));

        foreach (var (connectionId, connection) in _connections)
        {
            if (connection.UserId == userId && connection.RoomCode == code)
            {
                _connections.TryRemove(connectionId, out _);
            }
        }
    }

    public void AddConnection(string connectionId, Guid userId, string code) =>
        _connections[connectionId] = new RoomConnection(userId, code);

    public RoomConnection? RemoveConnection(string connectionId) =>
        _connections.TryRemove(connectionId, out var connection) ? connection : null;

    public bool HasConnection(Guid userId, string code) =>
        _connections.Values.Any(c => c.UserId == userId && c.RoomCode == code);
}

public sealed record RoomConnection(Guid UserId, string RoomCode);
