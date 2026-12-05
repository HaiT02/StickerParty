using StickerParty.Domain.Rooms;

namespace StickerParty.Domain.Tests;

public class TelephoneMatchTests
{
    private static readonly RoomSettings Telephone = RoomSettings.Default with { Mode = GameMode.Telephone, Rounds = 1, CreationSeconds = 45 };

    [Fact]
    public void Players_take_turns_in_join_order()
    {
        var (test, players) = TestRoom.WithPlayers(2, Telephone);
        test.Start();
        var chain = test.Room.CurrentMatch!.Chain!;

        Assert.Equal(3, chain.TotalTurns);
        Assert.Equal(players[0], chain.ActivePlayerId);

        test.Submit(players[0]);
        Assert.Equal(players[1], chain.ActivePlayerId);

        test.Submit(players[1]);
        Assert.Equal(players[2], chain.ActivePlayerId);
    }

    [Fact]
    public void Only_the_active_player_can_submit()
    {
        var (test, players) = TestRoom.WithPlayers(1, Telephone);
        test.Start();

        var ex = Assert.Throws<GameRuleException>(() => test.Submit(players[1]));

        Assert.Equal(ErrorCodes.NotYourTurn, ex.Code);
    }

    [Fact]
    public void Timeout_skips_the_turn_and_carries_the_picture_forward()
    {
        var (test, players) = TestRoom.WithPlayers(2, Telephone);
        test.Start();
        test.Submit(players[0]);
        var first = test.Room.CurrentMatch!.Chain!.LatestComposition;

        test.AdvanceSeconds(45);

        var chain = test.Room.CurrentMatch.Chain;
        Assert.Equal(players[2], chain.ActivePlayerId);
        Assert.True(chain.Links[1].Skipped);
        Assert.Same(first, chain.Links[1].Composition);
    }

    [Fact]
    public void Absent_players_are_skipped_when_their_turn_comes()
    {
        var (test, players) = TestRoom.WithPlayers(2, Telephone);
        test.Start();
        test.Room.SetConnected(players[1], connected: false, test.Now);

        test.Submit(players[0]);

        Assert.Equal(players[2], test.Room.CurrentMatch!.Chain!.ActivePlayerId);
    }

    [Fact]
    public void After_the_last_turn_the_chain_is_revealed_step_by_step()
    {
        var (test, players) = TestRoom.WithPlayers(1, Telephone);
        test.Start();
        test.Submit(players[0]);
        test.Submit(players[1]);

        Assert.Equal(RoomPhase.ChainReveal, test.Room.Phase);
        Assert.Equal(1, test.Room.CurrentMatch!.Chain!.RevealedCount);

        test.Advance(GameTiming.RevealStep);
        Assert.Equal(2, test.Room.CurrentMatch.Chain.RevealedCount);

        test.Room.Advance(test.Host, test.Now);
        Assert.Equal(RoomPhase.MatchOver, test.Room.Phase);

        var completed = test.Room.TakeCompletedMatch();
        Assert.NotNull(completed);
        Assert.Equal(GameMode.Telephone, completed.Mode);
        Assert.Equal([1, 2], completed.Submissions.Select(s => s.RoundNumber));
    }

    [Fact]
    public void Rounds_setting_controls_laps_around_the_table()
    {
        var (test, _) = TestRoom.WithPlayers(1, Telephone with { Rounds = 3 });

        test.Start();

        Assert.Equal(6, test.Room.CurrentMatch!.Chain!.TotalTurns);
    }
}
