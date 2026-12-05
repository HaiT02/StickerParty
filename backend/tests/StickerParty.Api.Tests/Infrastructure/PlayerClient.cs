using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using StickerParty.Api.Contracts;
using StickerParty.Api.Infrastructure;
using StickerParty.Api.Realtime;

namespace StickerParty.Api.Tests.Infrastructure;

/// <summary>A SignalR client playing as one guest, recording every room state it receives.</summary>
public sealed class PlayerClient : IAsyncDisposable
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(10);
    private readonly object _gate = new();
    private RoomStateDto? _latest;

    private PlayerClient(HubConnection connection, GuestResponse guest)
    {
        Connection = connection;
        Guest = guest;
    }

    public HubConnection Connection { get; }

    public GuestResponse Guest { get; }

    public RoomStateDto? Latest
    {
        get
        {
            lock (_gate)
            {
                return _latest;
            }
        }
    }

    public static async Task<PlayerClient> ConnectAsync(StickerPartyFactory factory, GuestResponse guest)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/game"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(guest.Token);
                options.Transports = HttpTransportType.LongPolling;
            })
            .AddJsonProtocol(options => JsonConfig.Apply(options.PayloadSerializerOptions))
            .Build();

        var client = new PlayerClient(connection, guest);
        connection.On<RoomStateDto>(RoomService.RoomStateEvent, client.OnState);
        await connection.StartAsync();
        return client;
    }

    public async Task<RoomStateDto> JoinRoomAsync(string code)
    {
        var state = await Connection.InvokeAsync<RoomStateDto>("JoinRoom", code);
        OnState(state);
        return state;
    }

    public async Task<RoomStateDto> WaitForAsync(Func<RoomStateDto, bool> predicate, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? DefaultTimeout);
        while (DateTime.UtcNow < deadline)
        {
            if (Latest is { } state && predicate(state))
            {
                return state;
            }

            await Task.Delay(25);
        }

        throw new TimeoutException($"{Guest.Nickname} never saw the expected state. Last phase: {Latest?.Phase}");
    }

    public async ValueTask DisposeAsync() => await Connection.DisposeAsync();

    private void OnState(RoomStateDto state)
    {
        lock (_gate)
        {
            // Long polling can deliver out of order; keep the newest snapshot.
            if (_latest is null || state.ServerNow >= _latest.ServerNow)
            {
                _latest = state;
            }
        }
    }
}
