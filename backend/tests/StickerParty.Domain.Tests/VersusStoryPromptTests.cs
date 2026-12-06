using StickerParty.Domain.Challenges;
using StickerParty.Domain.Prompts;
using StickerParty.Domain.Rooms;
using StickerParty.Domain.Scoring;

namespace StickerParty.Domain.Tests;

public class VersusStoryPromptTests
{
    private static RoomSettings Mode(GameMode mode, int rounds = 1) =>
        RoomSettings.Default with { Mode = mode, Rounds = rounds, CreationSeconds = 60, VotingSeconds = 20 };

    // ------------------------------------------------------------ own prompts

    [Fact]
    public void The_hosts_own_prompts_come_first_then_the_built_in_ones()
    {
        var (test, players) = TestRoom.WithPlayers(1, Mode(GameMode.Competitive, rounds: 2) with { CustomPrompts = ["Our cat as a pop star"] });
        test.Start();

        Assert.Equal("Our cat as a pop star", test.Room.CurrentMatch!.CurrentRound!.Prompt);

        test.Submit(players[0]);
        test.Submit(players[1]);
        test.AdvanceSeconds(20);
        test.Room.Advance(test.Host, test.Now);

        Assert.Equal(2, test.Room.CurrentMatch.CurrentRound!.Number);
        Assert.NotEqual("Our cat as a pop star", test.Room.CurrentMatch.CurrentRound.Prompt);
    }

    [Fact]
    public void Own_prompts_are_tidied_when_saved()
    {
        var (test, _) = TestRoom.WithPlayers(1);

        test.Room.UpdateSettings(test.Host, RoomSettings.Default with { CustomPrompts = ["  A  dragon at the dentist ", "", "a dragon at the DENTIST", "Summer"] }, test.Now);

        Assert.Equal(new[] { "A dragon at the dentist", "Summer" }, test.Room.Settings.CustomPrompts);
    }

    [Theory]
    [InlineData("fuck this")]
    [InlineData("A prompt that is way too long, way too long, way too long, way too long, way too long, way too long, too long!")]
    public void Own_prompts_must_be_friendly_and_short(string prompt)
    {
        var (test, _) = TestRoom.WithPlayers(1);

        var error = Assert.Throws<GameRuleException>(() =>
            test.Room.UpdateSettings(test.Host, RoomSettings.Default with { CustomPrompts = [prompt] }, test.Now));

        Assert.Equal(ErrorCodes.InvalidSettings, error.Code);
    }

    [Fact]
    public void Words_next_to_each_other_do_not_trip_the_filter()
    {
        Assert.True(Players.NameFilter.IsAllowedText("Bob itches his nose"));
        Assert.False(Players.NameFilter.IsAllowedText("what the fuck"));
    }

    [Theory]
    [InlineData("Cats vs Dogs", "Cats", "Dogs")]
    [InlineData("Summer VS. winter", "Summer", "winter")]
    [InlineData("Katter mot hundar", "Katter", "hundar")]
    [InlineData("Robots versus Dinosaurs", "Robots", "Dinosaurs")]
    public void Versus_prompts_are_split_into_two_sides(string prompt, string left, string right)
    {
        Assert.True(VersusSides.TryParse(prompt, out var sides));
        Assert.Equal((left, right), sides);
    }

    [Fact]
    public void Versus_only_uses_own_prompts_written_as_two_sides()
    {
        var source = new CustomFirstPromptSource(["A haunted castle", "Tea vs Coffee"], new ShuffledPromptDeck(new Random(1)));

        Assert.Equal("Tea vs Coffee", source.Next(PromptKind.Versus));
        Assert.Contains(source.Next(PromptKind.Versus), BuiltInPrompts.Versus);
        Assert.Equal("A haunted castle", source.Next(PromptKind.General));
    }

    // ------------------------------------------------------------ players write the prompts

    [Fact]
    public void Players_write_prompts_before_the_first_round_and_they_come_first()
    {
        var settings = Mode(GameMode.Competitive, rounds: 3) with { PlayersWritePrompts = true, CustomPrompts = ["The host's idea"] };
        var (test, players) = TestRoom.WithPlayers(1, settings);
        test.Start();

        Assert.Equal(RoomPhase.WritingPrompts, test.Room.Phase);
        Assert.Equal(TimeSpan.FromSeconds(GameTiming.PromptWritingSeconds), test.Room.PhaseEndsAt - test.Now);
        Assert.True(test.Room.IsMatchRunning);

        test.Room.SubmitWrittenPrompt(players[0], "  A  cat  astronaut ", test.Now);
        var twice = Assert.Throws<GameRuleException>(() => test.Room.SubmitWrittenPrompt(players[0], "Another one", test.Now));
        Assert.Equal(ErrorCodes.AlreadySubmitted, twice.Code);
        Assert.Equal(RoomPhase.WritingPrompts, test.Room.Phase);

        // The last prompt starts the match straight away.
        test.Room.SubmitWrittenPrompt(players[1], "A dog on a skateboard", test.Now);
        Assert.Equal(RoomPhase.Creating, test.Room.Phase);

        var prompts = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            prompts.Add(test.Room.CurrentMatch!.CurrentRound!.Prompt);
            test.AdvanceSeconds(60);
            test.Room.Advance(test.Host, test.Now);
        }

        Assert.Equal(new[] { "A cat astronaut", "A dog on a skateboard" }, prompts.Take(2).Order());
        Assert.Equal("The host's idea", prompts[2]);
    }

    [Fact]
    public void Writing_time_running_out_or_the_host_skipping_starts_the_match()
    {
        var settings = Mode(GameMode.Telephone) with { PlayersWritePrompts = true };
        var (test, players) = TestRoom.WithPlayers(2, settings);
        test.Start();
        test.Room.SubmitWrittenPrompt(players[1], "A robot learns to dance", test.Now);

        test.AdvanceSeconds(GameTiming.PromptWritingSeconds);

        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
        Assert.Equal("A robot learns to dance", test.Room.CurrentMatch!.Chain!.Prompt);

        var (skipped, _) = TestRoom.WithPlayers(1, settings);
        skipped.Start();
        skipped.Room.Advance(skipped.Host, skipped.Now);
        Assert.Equal(RoomPhase.Creating, skipped.Room.Phase);
    }

    [Theory]
    [InlineData(GameMode.Competitive, "")]
    [InlineData(GameMode.Competitive, "what the fuck")]
    [InlineData(GameMode.Versus, "Just one side")]
    public void Written_prompts_are_checked(GameMode mode, string prompt)
    {
        var (test, players) = TestRoom.WithPlayers(2, Mode(mode) with { PlayersWritePrompts = true });
        test.Start();

        var error = Assert.Throws<GameRuleException>(() => test.Room.SubmitWrittenPrompt(players[1], prompt, test.Now));

        Assert.Equal(ErrorCodes.InvalidPrompt, error.Code);
    }

    [Fact]
    public void Modes_that_start_from_a_picture_skip_the_writing()
    {
        var (test, _) = TestRoom.WithPlayers(1, Mode(GameMode.KnockOff) with { PlayersWritePrompts = true });
        test.Start();

        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
    }

    // ------------------------------------------------------------ versus

    [Fact]
    public void Versus_needs_someone_to_judge()
    {
        var (test, _) = TestRoom.WithPlayers(1, Mode(GameMode.Versus));

        var error = Assert.Throws<GameRuleException>(test.Start);

        Assert.Equal(ErrorCodes.NotEnoughPlayers, error.Code);
    }

    [Fact]
    public void Versus_pairs_players_on_opposite_sides_and_the_odd_one_out_judges()
    {
        var (test, players) = TestRoom.WithPlayers(2, Mode(GameMode.Versus));
        test.Start();
        var round = test.Room.CurrentMatch!.CurrentRound!;

        var duel = Assert.Single(round.Duels!);
        var judge = Assert.Single(players, p => !duel.Has(p));
        Assert.Equal(("Cats", "Dogs"), round.Sides);
        Assert.Equal("Cats", round.PromptFor(duel.LeftId));
        Assert.Equal("Dogs", round.PromptFor(duel.RightId));
        Assert.Equal("Cats vs Dogs", round.PromptFor(judge));

        var error = Assert.Throws<GameRuleException>(() => test.Submit(judge));
        Assert.Equal(ErrorCodes.NotYourTurn, error.Code);

        // The judge does not hold the round up.
        test.Submit(duel.LeftId);
        test.Submit(duel.RightId);
        Assert.Equal(RoomPhase.Voting, test.Room.Phase);
    }

    [Fact]
    public void Versus_votes_are_per_duel_and_the_winner_gets_a_bonus()
    {
        var (test, players) = TestRoom.WithPlayers(3, Mode(GameMode.Versus));
        test.Start();
        var round = test.Room.CurrentMatch!.CurrentRound!;
        Assert.Equal(2, round.Duels!.Count);
        var (first, second) = (round.Duels[0], round.Duels[1]);
        foreach (var player in players)
        {
            test.Submit(player);
        }

        // Each player votes in the other duel, never in their own.
        var own = Assert.Throws<GameRuleException>(() => test.Vote(first.LeftId, first.RightId));
        Assert.Equal(ErrorCodes.SelfVote, own.Code);

        test.Vote(second.LeftId, first.LeftId);
        test.Vote(second.RightId, first.LeftId);
        test.Vote(first.LeftId, second.RightId);
        var twice = Assert.Throws<GameRuleException>(() => test.Vote(first.LeftId, second.LeftId));
        Assert.Equal(ErrorCodes.AlreadyVoted, twice.Code);
        test.Vote(first.RightId, second.LeftId);

        Assert.Equal(RoomPhase.RoundResults, test.Room.Phase);
        Assert.Equal(250, round.PointsAwarded[first.LeftId]);
        Assert.Equal(0, round.PointsAwarded[first.RightId]);
        Assert.Equal(100, round.PointsAwarded[second.LeftId]);
        Assert.Equal(100, round.PointsAwarded[second.RightId]);
    }

    [Fact]
    public void A_duel_with_only_one_picture_is_won_without_a_vote()
    {
        var (test, _) = TestRoom.WithPlayers(2, Mode(GameMode.Versus));
        test.Start();
        var round = test.Room.CurrentMatch!.CurrentRound!;
        var duel = round.Duels!.Single();

        test.Submit(duel.LeftId);
        test.AdvanceSeconds(60);

        Assert.Equal(RoomPhase.RoundResults, test.Room.Phase);
        Assert.Equal(ScoreCalculator.RoundWinnerBonus, round.PointsAwarded[duel.LeftId]);
    }

    [Fact]
    public void Everyone_judges_before_anyone_judges_twice()
    {
        var (test, players) = TestRoom.WithPlayers(2, Mode(GameMode.Versus, rounds: 3));
        test.Start();
        var judges = new List<Guid>();

        for (var i = 0; i < 3; i++)
        {
            var round = test.Room.CurrentMatch!.CurrentRound!;
            judges.Add(players.Single(p => !round.IsCreator(p)));
            test.AdvanceSeconds(60); // nobody makes anything: straight to the results
            test.Room.Advance(test.Host, test.Now);
        }

        Assert.Equal(3, judges.Distinct().Count());
    }

    // ------------------------------------------------------------ story

    [Fact]
    public void Story_mode_alternates_pictures_and_writing()
    {
        var (test, players) = TestRoom.WithPlayers(2, Mode(GameMode.Story));
        test.Start();
        var chain = test.Room.CurrentMatch!.Chain!;

        Assert.True(chain.IsStory);
        Assert.False(chain.IsTextTurn);
        Assert.Equal(chain.Prompt, chain.StoryTextToIllustrate);
        test.Submit(players[0]);

        Assert.True(chain.IsTextTurn);
        Assert.Equal(TimeSpan.FromSeconds(GameTiming.StoryWritingSeconds), test.Room.PhaseEndsAt - test.Now);
        var picture = Assert.Throws<GameRuleException>(() => test.Submit(players[1]));
        Assert.Equal(ErrorCodes.WrongPhase, picture.Code);
        test.Room.SubmitStoryText(players[1], "  Then   the frog  sold out of cakes ", test.Now);

        Assert.False(chain.IsTextTurn);
        Assert.Equal("Then the frog sold out of cakes", chain.StoryTextToIllustrate);
        var text = Assert.Throws<GameRuleException>(() => test.Room.SubmitStoryText(players[2], "Nope", test.Now));
        Assert.Equal(ErrorCodes.WrongPhase, text.Code);
        test.Submit(players[2]);

        Assert.Equal(RoomPhase.ChainReveal, test.Room.Phase);
        Assert.Equal(new[] { false, true, false }, chain.Links.Select(l => l.IsText));
    }

    [Fact]
    public void Story_pictures_start_from_a_blank_page()
    {
        var (test, players) = TestRoom.WithPlayers(2, Mode(GameMode.Story) with { MaxStickers = 1 });
        test.Start();
        test.Submit(players[0]);
        test.Room.SubmitStoryText(players[1], "And then it rained", test.Now);

        // One sticker is allowed even though the story already has one from the first picture.
        test.Submit(players[2]);

        Assert.Single(test.Room.CurrentMatch!.Chain!.Links[^1].Composition.Items);
    }

    [Fact]
    public void A_missed_writing_turn_leaves_the_last_text_to_illustrate()
    {
        var (test, players) = TestRoom.WithPlayers(2, Mode(GameMode.Story));
        test.Start();
        test.Submit(players[0]);
        test.AdvanceSeconds(GameTiming.StoryWritingSeconds);
        var chain = test.Room.CurrentMatch!.Chain!;

        Assert.True(chain.Links[^1].Skipped);
        Assert.Equal(chain.Prompt, chain.StoryTextToIllustrate);
    }

    [Fact]
    public void Saved_stories_keep_the_written_parts()
    {
        var (test, players) = TestRoom.WithPlayers(1, Mode(GameMode.Story));
        test.Start();
        test.Submit(players[0]);
        test.Room.SubmitStoryText(players[1], "The end", test.Now);
        while (test.Room.Phase == RoomPhase.ChainReveal)
        {
            test.Room.Advance(test.Host, test.Now);
        }

        var completed = test.Room.TakeCompletedMatch()!;

        Assert.Contains(completed.Submissions, s => s.Composition.Items.Single().Text == "The end");
    }

    // ------------------------------------------------------------ GIPHY

    [Theory]
    [InlineData("giphy:DH1Au7j1gCGxGOkvUm", true)]
    [InlineData("giphy:abc", false)]
    [InlineData("giphy:../../evil", false)]
    [InlineData("giphy:https://example.com/a.gif", false)]
    [InlineData("custom:DH1Au7j1gCGxGOkvUm", false)]
    public void Giphy_sticker_ids_are_plain_giphy_ids(string stickerId, bool valid)
    {
        Assert.Equal(valid, Stickers.GiphySticker.TryParseStickerId(stickerId, out _));
    }

    // ------------------------------------------------------------ community challenge

    [Fact]
    public void The_daily_challenge_prompt_follows_from_the_date()
    {
        var day = new DateOnly(2026, 12, 6);

        Assert.Equal(DailyChallenge.PromptFor(day), DailyChallenge.PromptFor(day));
        Assert.NotEqual(DailyChallenge.PromptFor(day), DailyChallenge.PromptFor(day.AddDays(1)));
        Assert.Equal(day, DailyChallenge.DayOf(new DateTimeOffset(2026, 12, 7, 0, 30, 0, TimeSpan.FromHours(1))));
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 0, 0, 0, TimeSpan.Zero), DailyChallenge.EndsAt(day));
    }
}
