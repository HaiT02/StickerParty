using StickerParty.Domain.Compositions;
using StickerParty.Domain.Content;
using StickerParty.Domain.Prompts;
using StickerParty.Domain.Rooms;
using StickerParty.Domain.Scoring;
using StickerParty.Domain.Stickers;

namespace StickerParty.Domain.Tests;

public class GameModeTests
{
    private static RoomSettings Mode(GameMode mode) => RoomSettings.Default with { Mode = mode, Rounds = 1, CreationSeconds = 60, VotingSeconds = 20 };

    [Fact]
    public void Complete_the_picture_builds_on_a_locked_scene_that_is_part_of_every_creation()
    {
        var (test, players) = TestRoom.WithPlayers(1, Mode(GameMode.CompleteThePicture));
        test.Start();
        var round = test.Room.CurrentMatch!.CurrentRound!;

        Assert.False(round.Base.IsEmpty);
        Assert.Contains(BuiltInScenes.All, scene => scene.Prompt == round.Prompt);

        test.Submit(players[0]);
        test.Submit(players[1]);
        var submission = round.SubmissionBy(players[0])!;
        var shown = round.Display(submission.Composition);

        Assert.Equal(round.Base.Items.Count + 1, shown.Items.Count);
        Assert.Equal(round.Base.Items, shown.Items.Take(round.Base.Items.Count));
    }

    [Fact]
    public void Saved_matches_keep_the_starting_stickers()
    {
        var (test, players) = TestRoom.WithPlayers(1, Mode(GameMode.StickerFashion));
        test.Start();
        var model = test.Room.CurrentMatch!.CurrentRound!.Base;
        test.Submit(players[0]);
        test.Submit(players[1]);
        test.Vote(players[0], players[1]);
        test.Vote(players[1], players[0]);
        test.Room.Advance(test.Host, test.Now);

        var completed = test.Room.TakeCompletedMatch()!;

        Assert.Equal(GameMode.StickerFashion, completed.Mode);
        Assert.All(completed.Submissions, s => Assert.Equal(model.Items[0], s.Composition.Items[0]));
    }

    [Fact]
    public void Knock_off_hides_the_picture_after_a_short_look()
    {
        var (test, _) = TestRoom.WithPlayers(1, Mode(GameMode.KnockOff));
        test.Start();
        var round = test.Room.CurrentMatch!.CurrentRound!;

        Assert.NotNull(round.Reference);
        Assert.False(round.IsReferenceHidden);
        Assert.Equal(test.Now.AddSeconds(15), round.ReferenceVisibleUntil);

        Assert.False(test.AdvanceSeconds(14));
        Assert.True(test.AdvanceSeconds(1));
        Assert.True(round.IsReferenceHidden);
        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
    }

    [Fact]
    public void Knock_off_packs_always_hold_the_stickers_to_copy()
    {
        var (test, _) = TestRoom.WithPlayers(1, Mode(GameMode.KnockOff) with { StickerPackSize = 4 });
        test.Start();
        var round = test.Room.CurrentMatch!.CurrentRound!;

        Assert.All(round.Reference!.Items, item => Assert.Contains(item.StickerId!, round.StickerPack!));
    }

    [Fact]
    public void Poster_battle_and_fashion_use_their_own_prompt_decks()
    {
        Assert.NotEmpty(BuiltInPrompts.For(PromptKind.Poster));
        Assert.NotEmpty(BuiltInPrompts.For(PromptKind.Fashion));
        Assert.NotEmpty(BuiltInPrompts.For(PromptKind.Creature));

        var deck = new ShuffledPromptDeck(new Random(1));
        Assert.Contains(deck.Next(PromptKind.Poster), BuiltInPrompts.Posters);
        Assert.Contains(deck.Next(PromptKind.Fashion), BuiltInPrompts.Fashion);
    }

    [Fact]
    public void Built_in_scenes_and_models_only_use_existing_stickers()
    {
        Assert.All(BuiltInScenes.All.SelectMany(s => s.Base.Items), item => Assert.True(StickerCatalog.Contains(item.StickerId!)));
        Assert.All(BuiltInScenes.Models, id => Assert.True(StickerCatalog.Contains(id)));

        var content = new RandomGameContent(new Random(3));
        Assert.All(content.NextReference().Items, item => Assert.True(StickerCatalog.Contains(item.StickerId!)));
    }

    [Fact]
    public void Secret_prompt_deals_everyone_a_different_prompt_and_scores_right_guesses()
    {
        var (test, players) = TestRoom.WithPlayers(2, Mode(GameMode.SecretPrompt));
        test.Start();
        var round = test.Room.CurrentMatch!.CurrentRound!;

        var prompts = players.Select(round.PromptFor).ToList();
        Assert.Equal(3, prompts.Distinct().Count());
        Assert.Equal(3 + GameTiming.SecretPromptDecoys, round.PromptOptions!.Count);

        foreach (var player in players)
        {
            test.Submit(player);
        }

        Assert.Equal(RoomPhase.Voting, test.Room.Phase);
        var byAuthor = players.ToDictionary(p => p, p => round.SubmissionBy(p)!);
        int Correct(Guid author) => round.CorrectOptionFor(byAuthor[author]);
        int Wrong(Guid author) => (Correct(author) + 1) % round.PromptOptions.Count;

        // Voting is replaced by guessing.
        Assert.Throws<GameRuleException>(() => test.Vote(players[1], players[0]));

        test.Room.GuessPrompt(players[1], byAuthor[players[0]].Id, Correct(players[0]), test.Now);
        test.Room.GuessPrompt(players[1], byAuthor[players[2]].Id, Correct(players[2]), test.Now);
        test.Room.GuessPrompt(players[2], byAuthor[players[0]].Id, Correct(players[0]), test.Now);
        test.Room.GuessPrompt(players[2], byAuthor[players[1]].Id, Wrong(players[1]), test.Now);
        test.Room.GuessPrompt(players[0], byAuthor[players[1]].Id, Wrong(players[1]), test.Now);
        Assert.Equal(RoomPhase.Voting, test.Room.Phase);

        var again = Assert.Throws<GameRuleException>(() =>
            test.Room.GuessPrompt(players[0], byAuthor[players[1]].Id, Correct(players[1]), test.Now));
        Assert.Equal(ErrorCodes.AlreadyVoted, again.Code);

        test.Room.GuessPrompt(players[0], byAuthor[players[2]].Id, Wrong(players[2]), test.Now);

        Assert.Equal(RoomPhase.RoundResults, test.Room.Phase);
        // Host: 2 right guesses of their prompt (2 × 50). Player 1: 2 right guesses (2 × 100).
        // Player 2: 1 right guess (100) and guessed once (50).
        Assert.Equal(2 * ScoreCalculator.PointsPerGuessedCreation, test.Room.FindPlayer(players[0])!.Score);
        Assert.Equal(2 * ScoreCalculator.PointsPerCorrectGuess, test.Room.FindPlayer(players[1])!.Score);
        Assert.Equal(ScoreCalculator.PointsPerCorrectGuess + ScoreCalculator.PointsPerGuessedCreation, test.Room.FindPlayer(players[2])!.Score);
    }

    [Fact]
    public void Secret_prompt_guesses_must_be_one_of_the_options_and_not_your_own()
    {
        var (test, players) = TestRoom.WithPlayers(1, Mode(GameMode.SecretPrompt));
        test.Start();
        test.Submit(players[0]);
        test.Submit(players[1]);
        var round = test.Room.CurrentMatch!.CurrentRound!;
        var own = round.SubmissionBy(players[0])!;
        var other = round.SubmissionBy(players[1])!;

        Assert.Equal(ErrorCodes.SelfVote, Assert.Throws<GameRuleException>(() => test.Room.GuessPrompt(players[0], own.Id, 0, test.Now)).Code);
        Assert.Equal(ErrorCodes.InvalidGuess, Assert.Throws<GameRuleException>(() => test.Room.GuessPrompt(players[0], other.Id, 99, test.Now)).Code);
    }

    [Fact]
    public void Exquisite_stickers_has_everyone_make_a_part_of_a_different_creature_each_step()
    {
        var (test, players) = TestRoom.WithPlayers(2, Mode(GameMode.ExquisiteStickers));
        test.Start();
        var game = test.Room.CurrentMatch!.Exquisite!;

        Assert.Equal(3, game.Creatures.Count);
        for (var step = 0; step < game.TotalSteps; step++)
        {
            Assert.Equal(step, game.Step);
            Assert.Equal(3, players.Select(p => game.CreatureFor(p)!.Number).Distinct().Count());
            if (step > 0)
            {
                Assert.NotNull(game.PartAbove(players[0]));
            }

            foreach (var player in players)
            {
                test.Submit(player);
            }
        }

        Assert.Equal(RoomPhase.ChainReveal, test.Room.Phase);
        Assert.Equal(1, game.RevealedCount);
        // With three players, every part of a creature is by somebody different.
        Assert.All(game.Creatures, c => Assert.Equal(3, c.Parts.Select(p => p!.PlayerId).Distinct().Count()));

        test.Advance(GameTiming.CreatureRevealStep);
        test.Advance(GameTiming.CreatureRevealStep);
        Assert.Equal(3, game.RevealedCount);
        test.Room.Advance(test.Host, test.Now);

        Assert.Equal(RoomPhase.MatchOver, test.Room.Phase);
        var completed = test.Room.TakeCompletedMatch()!;
        Assert.Equal(9, completed.Submissions.Count);
        Assert.Equal(3, completed.Rounds.Count);
    }

    [Fact]
    public void Exquisite_parts_that_run_out_of_time_stay_empty()
    {
        var (test, players) = TestRoom.WithPlayers(1, Mode(GameMode.ExquisiteStickers));
        test.Start();
        var game = test.Room.CurrentMatch!.Exquisite!;
        test.Submit(players[0]);

        Assert.Equal(ErrorCodes.AlreadySubmitted, Assert.Throws<GameRuleException>(() => test.Submit(players[0])).Code);
        test.AdvanceSeconds(60);

        Assert.Equal(1, game.Step);
        var skipped = game.Creatures.Select(c => c.Parts[0]!).Single(p => p.PlayerId == players[1]);
        Assert.True(skipped.Skipped);
        Assert.True(skipped.Composition.IsEmpty);
    }

    [Fact]
    public void Missing_piece_turns_take_one_thing_away_and_add_two()
    {
        var (test, players) = TestRoom.WithPlayers(1, Mode(GameMode.MissingPiece));
        test.Start();
        var chain = test.Room.CurrentMatch!.Chain!;
        var first = TestRoom.Drawing(TestRoom.Sticker("cat"), TestRoom.Sticker("frog"));
        test.Room.Submit(players[0], first, test.Now);

        // Only adding is not enough…
        var onlyAdding = TestRoom.Drawing([.. first.Items, TestRoom.Sticker("sun"), TestRoom.Sticker("star")]);
        var ex = Assert.Throws<GameRuleException>(() => test.Room.Submit(players[1], onlyAdding, test.Now));
        Assert.Equal(ErrorCodes.InvalidComposition, ex.Code);

        // …one thing has to go, and two new things come in.
        var swapped = TestRoom.Drawing(first.Items[0], TestRoom.Sticker("sun"), TestRoom.Sticker("star"));
        test.Room.Submit(players[1], swapped, test.Now);
        Assert.Equal(2, chain.Links.Count);
    }

    [Fact]
    public void Host_rules_limit_text_sticker_count_and_the_sticker_pack()
    {
        var (test, players) = TestRoom.WithPlayers(1, RoomSettings.Default with { AllowText = false, MaxStickers = 2, StickerPackSize = 6 });
        test.Start();
        var round = test.Room.CurrentMatch!.CurrentRound!;
        var pack = round.StickerPack!;
        var outside = StickerCatalog.BuiltIn.Select(s => s.Id).First(id => !pack.Contains(id));

        void Rejected(Composition composition) =>
            Assert.Equal(ErrorCodes.InvalidComposition, Assert.Throws<GameRuleException>(() => test.Room.Submit(players[1], composition, test.Now)).Code);

        Assert.Equal(6, pack.Count);
        Rejected(TestRoom.Drawing(TestRoom.Text("hello")));
        Rejected(TestRoom.Drawing(outside));
        Rejected(TestRoom.Drawing(TestRoom.Sticker(pack[0]), TestRoom.Sticker(pack[1]), TestRoom.Sticker(pack[2])));

        test.Room.Submit(players[1], TestRoom.Drawing(TestRoom.Sticker(pack[0]), TestRoom.Sticker(pack[1])), test.Now);
    }

    [Fact]
    public void Rounds_get_faster_when_the_host_wants()
    {
        var settings = RoomSettings.Default with { CreationSeconds = 90, FasterEachRound = true };

        Assert.Equal(90, settings.CreationSecondsFor(1));
        Assert.Equal(72, settings.CreationSecondsFor(2));
        Assert.Equal(58, settings.CreationSecondsFor(3));
        Assert.Equal(RoomSettings.MinFasterSeconds, settings.CreationSecondsFor(10));
        Assert.Equal(90, (settings with { FasterEachRound = false }).CreationSecondsFor(5));
    }

    [Fact]
    public void Telephone_laps_get_faster_too()
    {
        var (test, players) = TestRoom.WithPlayers(1, Mode(GameMode.Telephone) with { Rounds = 2, FasterEachRound = true });
        test.Start();
        test.Submit(players[0]);
        test.Submit(players[1]);

        Assert.Equal(2, test.Room.CurrentMatch!.Chain!.Lap);
        Assert.Equal(test.Now.AddSeconds(48), test.Room.PhaseEndsAt);
    }

    [Fact]
    public void Settings_reject_bad_sticker_rules()
    {
        Assert.NotEmpty((RoomSettings.Default with { MaxStickers = -1 }).GetValidationErrors());
        Assert.NotEmpty((RoomSettings.Default with { StickerPackSize = 2 }).GetValidationErrors());
        Assert.NotEmpty((RoomSettings.Default with { Mode = GameMode.MissingPiece, MaxStickers = 1 }).GetValidationErrors());
        Assert.Empty((RoomSettings.Default with { MaxStickers = 5, StickerPackSize = 10, AllowText = false }).GetValidationErrors());
    }

    [Fact]
    public void Only_round_based_modes_are_scored()
    {
        Assert.Equal(MatchFlow.Chain, GameModes.FlowOf(GameMode.MissingPiece));
        Assert.Equal(MatchFlow.Sections, GameModes.FlowOf(GameMode.ExquisiteStickers));
        Assert.True(GameModes.IsScored(GameMode.SecretPrompt));
        Assert.False(GameModes.IsScored(GameMode.Telephone));
    }
}
