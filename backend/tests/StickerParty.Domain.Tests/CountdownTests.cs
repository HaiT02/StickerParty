using StickerParty.Domain.Rooms;

namespace StickerParty.Domain.Tests;

public class CountdownTests
{
    private static (GameRoom Room, Guid Host, DateTimeOffset Now) RoomWithTwoPlayers(RoomSettings settings)
    {
        var now = TestRoom.Epoch;
        var host = Guid.NewGuid();
        var room = new GameRoom(Guid.NewGuid(), "ABCDE", host, "Alex", now, new TestRoom.FixedPrompts());
        room.SetConnected(host, connected: true, now);
        var friend = Guid.NewGuid();
        room.Join(friend, "Sam", now);
        room.SetConnected(friend, connected: true, now);
        room.UpdateSettings(host, settings, now);
        return (room, host, now);
    }

    [Fact]
    public void The_first_timer_starts_after_the_three_second_countdown()
    {
        var (room, host, now) = RoomWithTwoPlayers(RoomSettings.Default with { Rounds = 1, CreationSeconds = 60 });

        room.StartMatch(host, now);

        Assert.Equal(now.Add(GameTiming.StartCountdown), room.CurrentMatch!.PlayStartsAt);
        Assert.Equal(TimeSpan.FromSeconds(3), GameTiming.StartCountdown);
        Assert.Equal(now.Add(GameTiming.StartCountdown).AddSeconds(60), room.PhaseEndsAt);

        // The countdown does not end the phase early.
        room.Tick(now.AddSeconds(60));
        Assert.Equal(RoomPhase.Creating, room.Phase);
    }

    [Fact]
    public void Writing_prompts_also_waits_for_the_countdown()
    {
        var (room, host, now) = RoomWithTwoPlayers(RoomSettings.Default with { PlayersWritePrompts = true });

        room.StartMatch(host, now);

        Assert.Equal(RoomPhase.WritingPrompts, room.Phase);
        Assert.Equal(now.Add(GameTiming.StartCountdown).AddSeconds(GameTiming.PromptWritingSeconds), room.PhaseEndsAt);
    }
}
