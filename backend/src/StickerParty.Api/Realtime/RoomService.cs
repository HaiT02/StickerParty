using Microsoft.AspNetCore.SignalR;
using StickerParty.Api.Contracts;
using StickerParty.Domain;
using StickerParty.Domain.Abstractions;
using StickerParty.Domain.Matches;
using StickerParty.Domain.Prompts;
using StickerParty.Domain.Rooms;

namespace StickerParty.Api.Realtime;

/// <summary>
/// Application service between the transport (HTTP/SignalR) and the domain. Every change
/// to a room goes through <see cref="MutateAsync"/>: lock, apply the rule, build the
/// per-player snapshots, then broadcast and persist outside the lock.
/// </summary>
public sealed partial class RoomService(
    RoomRegistry registry,
    IHubContext<GameHub> hub,
    IServiceScopeFactory scopeFactory,
    TimeProvider time,
    ILogger<RoomService> logger)
{
    public const string RoomStateEvent = "roomState";

    // Explicit field so the logging source generator (.NET 8) can find the logger.
    private readonly ILogger _logger = logger;

    // ---------------------------------------------------------------- queries

    public GameRoom? Find(string code) => registry.Find(code);

    public RoomSummaryResponse? GetSummary(string code)
    {
        var room = registry.Find(code);
        if (room is null)
        {
            return null;
        }

        lock (room.SyncRoot)
        {
            var playerCount = room.Players.Count(p => !p.HasLeft);
            var joinable = !room.IsMatchRunning && playerCount < room.Settings.MaxPlayers;
            return new RoomSummaryResponse(room.Code, playerCount, room.Settings.MaxPlayers, room.Phase, joinable);
        }
    }

    // ---------------------------------------------------------------- membership

    public async Task<GameRoom> CreateRoomAsync(Guid userId, string nickname, string avatar, CancellationToken cancellationToken)
    {
        await LeaveCurrentRoomAsync(userId);

        var now = time.GetUtcNow();
        GameRoom room;
        do
        {
            room = new GameRoom(Guid.NewGuid(), RoomCode.Generate(Random.Shared), userId, nickname, now, new ShuffledPromptDeck(new Random()), avatar);
        }
        while (!registry.TryAdd(room));

        registry.SetRoomOf(userId, room.Code);
        LogRoomCreated(room.Code);

        await PersistAsync(
            archive => archive.SaveRoomAsync(room.Id, room.Code, userId, room.Settings, now, cancellationToken),
            "room");
        return room;
    }

    public async Task<GameRoom> JoinRoomAsync(string code, Guid userId, string nickname, string avatar, CancellationToken cancellationToken)
    {
        var room = registry.Find(code) ?? throw RoomNotFound();

        if (registry.GetRoomCodeOf(userId) != code)
        {
            await LeaveCurrentRoomAsync(userId);
        }

        var isNewPlayer = false;
        var joinedAt = time.GetUtcNow();
        await MutateAsync(room, (r, now) =>
        {
            isNewPlayer = r.FindPlayer(userId) is null;
            joinedAt = now;
            r.Join(userId, nickname, now, avatar);
        });

        registry.SetRoomOf(userId, code);

        if (isNewPlayer)
        {
            await PersistAsync(
                archive => archive.SaveRoomPlayerAsync(room.Id, userId, isHost: false, joinedAt, cancellationToken),
                "room player");
        }

        return room;
    }

    /// <summary>Called when a SignalR connection subscribes to a room it has joined.</summary>
    public async Task<RoomStateDto> ConnectAsync(string connectionId, Guid userId, string code)
    {
        var room = registry.Find(code) ?? throw RoomNotFound();

        var snapshots = await MutateAsync(room, (r, now) =>
        {
            if (r.FindPlayer(userId) is not { HasLeft: false })
            {
                throw new GameRuleException(ErrorCodes.NotInRoom, "Join the room before connecting to it.");
            }

            r.SetConnected(userId, connected: true, now);
        });

        registry.SetRoomOf(userId, code);
        registry.AddConnection(connectionId, userId, code);
        return snapshots.First(s => s.PlayerId == userId).State;
    }

    public async Task DisconnectAsync(string connectionId)
    {
        var connection = registry.RemoveConnection(connectionId);
        if (connection is null || registry.HasConnection(connection.UserId, connection.RoomCode))
        {
            return;
        }

        if (registry.Find(connection.RoomCode) is { } room)
        {
            await MutateAsync(room, (r, now) => r.SetConnected(connection.UserId, connected: false, now));
        }
    }

    public Task LeaveCurrentRoomAsync(Guid userId)
    {
        var code = registry.GetRoomCodeOf(userId);
        if (code is null)
        {
            return Task.CompletedTask;
        }

        registry.ClearRoomOf(userId, code);
        if (registry.Find(code) is not { } room)
        {
            return Task.CompletedTask;
        }

        return MutateAsync(room, (r, now) =>
        {
            if (r.FindPlayer(userId) is { HasLeft: false })
            {
                r.Leave(userId, now);
            }
        });
    }

    // ---------------------------------------------------------------- game actions

    /// <summary>Runs a game action in the room the user currently belongs to.</summary>
    public Task ActAsync(Guid userId, Action<GameRoom, DateTimeOffset> action)
    {
        var code = registry.GetRoomCodeOf(userId);
        var room = code is null ? null : registry.Find(code);
        if (room is null)
        {
            throw new GameRuleException(ErrorCodes.NotInRoom, "You are not in a room.");
        }

        return MutateAsync(room, action);
    }

    public async Task UpdateSettingsAsync(Guid userId, RoomSettings settings)
    {
        GameRoom? changedRoom = null;
        await ActAsync(userId, (room, now) =>
        {
            room.UpdateSettings(userId, settings, now);
            changedRoom = room;
        });

        if (changedRoom is not null)
        {
            await PersistAsync(archive => archive.UpdateRoomSettingsAsync(changedRoom.Id, settings, CancellationToken.None), "room settings");
        }
    }

    public async Task<IReadOnlyList<(Guid PlayerId, RoomStateDto State)>> MutateAsync(GameRoom room, Action<GameRoom, DateTimeOffset> action)
    {
        IReadOnlyList<(Guid PlayerId, RoomStateDto State)> snapshots;
        CompletedMatch? completed;

        lock (room.SyncRoot)
        {
            var now = time.GetUtcNow();
            action(room, now);
            completed = room.TakeCompletedMatch();
            snapshots = RoomStateMapper.MapForEveryone(room, now);
        }

        await BroadcastAsync(snapshots);

        if (completed is not null)
        {
            await ArchiveMatchAsync(completed);
        }

        return snapshots;
    }

    // ---------------------------------------------------------------- game loop

    /// <summary>Advances timers in every room. Called a few times per second by <see cref="GameLoopService"/>.</summary>
    public async Task TickAsync(CancellationToken cancellationToken)
    {
        foreach (var room in registry.Rooms)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<(Guid PlayerId, RoomStateDto State)>? snapshots = null;
            CompletedMatch? completed;
            bool remove;

            lock (room.SyncRoot)
            {
                var now = time.GetUtcNow();
                var changed = room.Tick(now);
                completed = room.TakeCompletedMatch();
                remove = room.IsAbandoned(now);
                if (changed && !remove)
                {
                    snapshots = RoomStateMapper.MapForEveryone(room, now);
                }
            }

            if (snapshots is not null)
            {
                await BroadcastAsync(snapshots);
            }

            if (completed is not null)
            {
                await ArchiveMatchAsync(completed);
            }

            if (remove)
            {
                registry.Remove(room);
                LogRoomClosed(room.Code);
            }
        }
    }

    // ---------------------------------------------------------------- helpers

    private Task BroadcastAsync(IReadOnlyList<(Guid PlayerId, RoomStateDto State)> snapshots) =>
        Task.WhenAll(snapshots.Select(s =>
            hub.Clients.User(s.PlayerId.ToString()).SendAsync(RoomStateEvent, s.State)));

    private Task ArchiveMatchAsync(CompletedMatch match)
    {
        LogMatchCompleted(match.RoomCode, match.MatchId);
        return PersistAsync(archive => archive.SaveCompletedMatchAsync(match, CancellationToken.None), "completed match");
    }

    /// <summary>
    /// Persistence is best effort for live play: a database problem is logged
    /// but does not stop a match that is in progress.
    /// </summary>
    private async Task PersistAsync(Func<IGameArchive, Task> work, string what)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await work(scope.ServiceProvider.GetRequiredService<IGameArchive>());
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogPersistFailed(ex, what);
        }
    }

    private static GameRuleException RoomNotFound() =>
        new(ErrorCodes.RoomNotFound, "No room with that code exists. Check the code and try again.");

    [LoggerMessage(Level = LogLevel.Information, Message = "Room {Code} created")]
    private partial void LogRoomCreated(string code);

    [LoggerMessage(Level = LogLevel.Information, Message = "Room {Code} closed")]
    private partial void LogRoomClosed(string code);

    [LoggerMessage(Level = LogLevel.Information, Message = "Match {MatchId} in room {Code} completed")]
    private partial void LogMatchCompleted(string code, Guid matchId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not persist {What}")]
    private partial void LogPersistFailed(Exception exception, string what);
}
