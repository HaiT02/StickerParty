namespace StickerParty.Api.Realtime;

/// <summary>Drives server-side timers (phase deadlines, host hand-over, room clean-up).</summary>
public sealed partial class GameLoopService(RoomService rooms, ILogger<GameLoopService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);
    private readonly ILogger _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await rooms.TickAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Never let one bad tick stop the loop for every room.
                LogTickFailed(ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Game loop tick failed")]
    private partial void LogTickFailed(Exception exception);
}
