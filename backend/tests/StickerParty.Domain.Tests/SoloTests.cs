using StickerParty.Domain.Rooms;

namespace StickerParty.Domain.Tests;

public class SoloTests
{
    private static readonly RoomSettings Solo = RoomSettings.Default with { Mode = GameMode.Solo };

    [Fact]
    public void One_player_can_start_a_solo_match_but_not_a_competitive_one()
    {
        var (test, _) = TestRoom.WithPlayers(0);

        var error = Assert.Throws<GameRuleException>(test.Start);
        Assert.Equal(ErrorCodes.NotEnoughPlayers, error.Code);

        test.Room.UpdateSettings(test.Host, Solo, test.Now);
        test.Start();

        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
        Assert.False(string.IsNullOrEmpty(test.Room.CurrentMatch!.CurrentRound!.Prompt));
    }

    [Fact]
    public void There_is_no_time_limit()
    {
        var (test, _) = TestRoom.WithPlayers(0, Solo);
        test.Start();

        Assert.Null(test.Room.PhaseEndsAt);
        test.Advance(TimeSpan.FromHours(2));

        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
    }

    [Fact]
    public void A_finished_picture_is_shown_without_votes_or_points_until_the_host_goes_on()
    {
        var (test, players) = TestRoom.WithPlayers(1, Solo);
        test.Start();

        test.Submit(players[0]);
        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
        test.Submit(players[1]);

        Assert.Equal(RoomPhase.RoundResults, test.Room.Phase);
        Assert.Null(test.Room.PhaseEndsAt);
        test.Advance(TimeSpan.FromMinutes(30));
        Assert.Equal(RoomPhase.RoundResults, test.Room.Phase);
        Assert.All(test.Room.Players, p => Assert.Equal(0, p.Score));

        test.Room.Advance(test.Host, test.Now);

        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
        Assert.Equal(2, test.Room.CurrentMatch!.CurrentRound!.Number);
    }

    [Fact]
    public void The_host_can_show_the_pictures_without_waiting_for_everyone()
    {
        var (test, players) = TestRoom.WithPlayers(1, Solo);
        test.Start();

        // Nothing to show yet.
        Assert.Throws<GameRuleException>(() => test.Room.Advance(test.Host, test.Now));

        test.Submit(players[1]);
        test.Room.Advance(test.Host, test.Now);

        Assert.Equal(RoomPhase.RoundResults, test.Room.Phase);
        Assert.Single(test.Room.CurrentMatch!.CurrentRound!.Submissions);
    }

    [Fact]
    public void The_host_finishes_and_every_picture_is_kept()
    {
        var (test, _) = TestRoom.WithPlayers(0, Solo);
        test.Start();
        test.Submit(test.Host);
        test.Room.Advance(test.Host, test.Now);
        test.Submit(test.Host);

        test.Room.FinishSolo(test.Host, test.Now);

        Assert.Equal(RoomPhase.MatchOver, test.Room.Phase);
        var archived = test.Room.TakeCompletedMatch()!;
        Assert.Equal(GameMode.Solo, archived.Mode);
        Assert.Equal(2, archived.Submissions.Count);
        Assert.Empty(archived.Votes);
    }

    [Fact]
    public void Only_the_host_finishes_and_only_in_solo()
    {
        var (test, players) = TestRoom.WithPlayers(1, Solo);
        test.Start();
        test.Submit(players[0]);
        test.Submit(players[1]);

        Assert.Throws<GameRuleException>(() => test.Room.FinishSolo(players[1], test.Now));

        var (classic, others) = TestRoom.WithPlayers(1, RoomSettings.Default with { Rounds = 2 });
        classic.Start();
        classic.Submit(others[0]);
        classic.Submit(others[1]);
        classic.AdvanceSeconds(RoomSettings.Default.VotingSeconds);
        Assert.Equal(RoomPhase.RoundResults, classic.Room.Phase);

        Assert.Throws<GameRuleException>(() => classic.Room.FinishSolo(classic.Host, classic.Now));
    }

    [Fact]
    public void The_match_ends_after_the_last_allowed_picture()
    {
        var (test, _) = TestRoom.WithPlayers(0, Solo);
        test.Start();

        for (var i = 1; i < GameTiming.MaxSoloPictures; i++)
        {
            test.Submit(test.Host);
            test.Room.Advance(test.Host, test.Now);
        }

        test.Submit(test.Host);
        test.Room.Advance(test.Host, test.Now);

        Assert.Equal(RoomPhase.MatchOver, test.Room.Phase);
    }

    [Fact]
    public void Players_do_not_write_prompts_first_in_solo()
    {
        var (test, _) = TestRoom.WithPlayers(0, Solo with { PlayersWritePrompts = true });

        test.Start();

        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
    }
}
