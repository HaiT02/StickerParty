using StickerParty.Domain.Compositions;
using StickerParty.Domain.Rooms;
using StickerParty.Domain.Scoring;

namespace StickerParty.Domain.Tests;

public class CompetitiveMatchTests
{
    private static readonly RoomSettings OneRound = RoomSettings.Default with { Rounds = 1, CreationSeconds = 60, VotingSeconds = 20 };

    [Fact]
    public void Custom_stickers_can_be_turned_off_by_the_host()
    {
        var (test, players) = TestRoom.WithPlayers(1, RoomSettings.Default with { AllowCustomStickers = false });
        test.Start();
        var custom = TestRoom.Drawing(StickerParty.Domain.Stickers.CustomImage.StickerIdFor(Guid.NewGuid()));

        var gif = TestRoom.Drawing(StickerParty.Domain.Stickers.GiphySticker.StickerIdFor("DH1Au7j1gCGxGOkvUm"));

        var ex = Assert.Throws<GameRuleException>(() => test.Room.Submit(players[1], custom, test.Now));
        var gifError = Assert.Throws<GameRuleException>(() => test.Room.Submit(players[1], gif, test.Now));

        Assert.Equal(ErrorCodes.InvalidComposition, ex.Code);
        Assert.Equal(ErrorCodes.InvalidComposition, gifError.Code);
        test.Room.Submit(players[1], TestRoom.Drawing("cat"), test.Now);
    }

    [Fact]
    public void Only_host_can_start()
    {
        var (test, players) = TestRoom.WithPlayers(1);

        var ex = Assert.Throws<GameRuleException>(() => test.Room.StartMatch(players[1], test.Now));

        Assert.Equal(ErrorCodes.NotHost, ex.Code);
    }

    [Fact]
    public void Start_needs_at_least_two_connected_players()
    {
        var test = TestRoom.Create();
        test.AddPlayer("Offline", connect: false);

        var ex = Assert.Throws<GameRuleException>(test.Start);

        Assert.Equal(ErrorCodes.NotEnoughPlayers, ex.Code);
    }

    [Fact]
    public void Start_begins_round_one_with_prompt_and_server_timer()
    {
        var (test, _) = TestRoom.WithPlayers(1, OneRound);

        test.Start();

        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
        Assert.Equal(1, test.Room.CurrentMatch!.CurrentRound!.Number);
        Assert.Equal("Prompt 1", test.Room.CurrentMatch.CurrentRound.Prompt);
        Assert.Equal(test.Now.AddSeconds(60), test.Room.PhaseEndsAt);
    }

    [Fact]
    public void Creating_phase_ends_early_when_everyone_is_ready()
    {
        var (test, players) = TestRoom.WithPlayers(2, OneRound);
        test.Start();

        test.Submit(players[0]);
        test.Submit(players[1]);
        Assert.Equal(RoomPhase.Creating, test.Room.Phase);

        test.Submit(players[2]);
        Assert.Equal(RoomPhase.Voting, test.Room.Phase);
    }

    [Fact]
    public void Creating_phase_ends_when_timer_expires_and_missing_submissions_are_skipped()
    {
        var (test, players) = TestRoom.WithPlayers(2, OneRound);
        test.Start();
        test.Submit(players[0]);
        test.Submit(players[1]);

        Assert.False(test.AdvanceSeconds(59));
        Assert.True(test.AdvanceSeconds(1));

        Assert.Equal(RoomPhase.Voting, test.Room.Phase);
        Assert.Equal(2, test.Room.CurrentMatch!.CurrentRound!.Submissions.Count);
    }

    [Fact]
    public void No_submissions_skips_voting()
    {
        var (test, _) = TestRoom.WithPlayers(1, OneRound);
        test.Start();

        test.AdvanceSeconds(60);

        Assert.Equal(RoomPhase.RoundResults, test.Room.Phase);
    }

    [Fact]
    public void A_player_can_only_submit_once()
    {
        var (test, players) = TestRoom.WithPlayers(2, OneRound);
        test.Start();
        test.Submit(players[1]);

        var ex = Assert.Throws<GameRuleException>(() => test.Submit(players[1]));

        Assert.Equal(ErrorCodes.AlreadySubmitted, ex.Code);
    }

    [Fact]
    public void Empty_compositions_cannot_be_submitted()
    {
        var (test, players) = TestRoom.WithPlayers(1, OneRound);
        test.Start();

        var ex = Assert.Throws<GameRuleException>(() => test.Room.Submit(players[1], Composition.Empty, test.Now));

        Assert.Equal(ErrorCodes.InvalidComposition, ex.Code);
    }

    [Fact]
    public void Submitting_is_rejected_outside_the_creating_phase()
    {
        var (test, players) = TestRoom.WithPlayers(1, OneRound);

        var ex = Assert.Throws<GameRuleException>(() => test.Submit(players[1]));

        Assert.Equal(ErrorCodes.WrongPhase, ex.Code);
    }

    [Fact]
    public void Self_votes_are_rejected()
    {
        var (test, players) = StartVoting(2);

        var ex = Assert.Throws<GameRuleException>(() => test.Vote(players[0], players[0]));

        Assert.Equal(ErrorCodes.SelfVote, ex.Code);
    }

    [Fact]
    public void Duplicate_votes_are_rejected()
    {
        var (test, players) = StartVoting(2);
        test.Vote(players[0], players[1]);

        var ex = Assert.Throws<GameRuleException>(() => test.Vote(players[0], players[2]));

        Assert.Equal(ErrorCodes.AlreadyVoted, ex.Code);
    }

    [Fact]
    public void Voting_for_an_unknown_submission_is_rejected()
    {
        var (test, players) = StartVoting(1);

        var ex = Assert.Throws<GameRuleException>(() => test.Room.CastVote(players[0], Guid.NewGuid(), test.Now));

        Assert.Equal(ErrorCodes.UnknownSubmission, ex.Code);
    }

    [Fact]
    public void Voting_ends_early_when_everyone_has_voted_and_scores_are_applied()
    {
        var (test, players) = StartVoting(2);

        test.Vote(players[0], players[1]);
        test.Vote(players[1], players[2]);
        test.Vote(players[2], players[1]);

        Assert.Equal(RoomPhase.RoundResults, test.Room.Phase);
        Assert.Equal(2 * ScoreCalculator.PointsPerVote + ScoreCalculator.RoundWinnerBonus, test.Room.FindPlayer(players[1])!.Score);
        Assert.Equal(ScoreCalculator.PointsPerVote, test.Room.FindPlayer(players[2])!.Score);
        Assert.Equal(0, test.Room.FindPlayer(players[0])!.Score);
    }

    [Fact]
    public void Voting_ends_when_timer_expires()
    {
        var (test, players) = StartVoting(2);
        test.Vote(players[0], players[1]);

        test.AdvanceSeconds(20);

        Assert.Equal(RoomPhase.RoundResults, test.Room.Phase);
    }

    [Fact]
    public void Disconnected_players_do_not_block_ready_or_voting()
    {
        var (test, players) = TestRoom.WithPlayers(2, OneRound);
        test.Start();
        test.Submit(players[0]);
        test.Submit(players[1]);

        test.Room.SetConnected(players[2], connected: false, test.Now);

        Assert.Equal(RoomPhase.Voting, test.Room.Phase);
    }

    [Fact]
    public void Match_runs_all_rounds_then_finishes_with_a_completed_match_record()
    {
        var (test, players) = TestRoom.WithPlayers(1, OneRound with { Rounds = 2 });
        test.Start();

        for (var round = 1; round <= 2; round++)
        {
            Assert.Equal(round, test.Room.CurrentMatch!.CurrentRound!.Number);
            test.Submit(players[0]);
            test.Submit(players[1]);
            test.Vote(players[0], players[1]);
            test.Vote(players[1], players[0]);
            Assert.Equal(RoomPhase.RoundResults, test.Room.Phase);
            test.Advance(GameTiming.RoundResults);
        }

        Assert.Equal(RoomPhase.MatchOver, test.Room.Phase);
        var completed = test.Room.TakeCompletedMatch();
        Assert.NotNull(completed);
        Assert.Equal(2, completed.Rounds.Count);
        Assert.Equal(4, completed.Submissions.Count);
        Assert.Equal(4, completed.Votes.Count);
        Assert.All(completed.Standings, s => Assert.Equal(1, s.Placement)); // tie
        Assert.Null(test.Room.TakeCompletedMatch());
    }

    [Fact]
    public void Host_can_skip_round_results()
    {
        var (test, _) = TestRoom.WithPlayers(1, OneRound with { Rounds = 2 });
        test.Start();
        test.AdvanceSeconds(60); // nobody submitted → round results

        test.Room.Advance(test.Host, test.Now);

        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
        Assert.Equal(2, test.Room.CurrentMatch!.CurrentRound!.Number);
    }

    [Fact]
    public void Play_again_and_return_to_lobby_reset_scores()
    {
        var (test, players) = StartVoting(1);
        test.Vote(players[0], players[1]);
        test.Vote(players[1], players[0]);
        test.Advance(GameTiming.RoundResults);
        Assert.Equal(RoomPhase.MatchOver, test.Room.Phase);

        test.Room.ReturnToLobby(test.Host, test.Now);

        Assert.Equal(RoomPhase.Lobby, test.Room.Phase);
        Assert.All(test.Room.Players, p => Assert.Equal(0, p.Score));
        Assert.Null(test.Room.CurrentMatch);
    }

    private static (TestRoom Test, Guid[] Players) StartVoting(int extraPlayers)
    {
        var (test, players) = TestRoom.WithPlayers(extraPlayers, OneRound);
        test.Start();
        foreach (var player in players)
        {
            test.Submit(player);
        }

        Assert.Equal(RoomPhase.Voting, test.Room.Phase);
        return (test, players);
    }
}
