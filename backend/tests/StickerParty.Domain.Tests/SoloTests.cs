using StickerParty.Domain.Compositions;
using StickerParty.Domain.Matches;
using StickerParty.Domain.Rooms;

namespace StickerParty.Domain.Tests;

public class SoloTests
{
    private static readonly RoomSettings Solo = RoomSettings.Default with { Mode = GameMode.Solo };

    private static (TestRoom Test, Guid[] Players, SoloStudio Studio) Started(int extraPlayers = 1, RoomSettings? settings = null)
    {
        var (test, players) = TestRoom.WithPlayers(extraPlayers, settings ?? Solo);
        test.Start();
        return (test, players, test.Room.CurrentMatch!.Studio!);
    }

    private static CompositionEdit Add(params CompositionItem[] items) => new(items, null, null, null);

    private static CompositionItem Sticker(string id, string stickerId = "star", double x = 0.5) =>
        new() { Id = id, Kind = CompositionItemKind.Sticker, StickerId = stickerId, X = x, Y = 0.5, Scale = 1 };

    private static Stroke Line(string id, int x = 10) => new() { Id = id, Color = "#FF0000", Width = 10, Points = [x, 10, x + 50, 60] };

    private static CompositionItem Layer(string id, params Stroke[] strokes) =>
        new() { Id = id, Kind = CompositionItemKind.Drawing, Strokes = strokes };

    [Fact]
    public void One_player_can_start_a_solo_match_but_not_a_competitive_one()
    {
        var (test, _) = TestRoom.WithPlayers(0);

        var error = Assert.Throws<GameRuleException>(test.Start);
        Assert.Equal(ErrorCodes.NotEnoughPlayers, error.Code);

        test.Room.UpdateSettings(test.Host, Solo, test.Now);
        test.Start();

        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
    }

    [Fact]
    public void Everyone_starts_on_a_blank_picture_of_their_own_with_an_idea_and_no_timer()
    {
        var (test, players, studio) = Started();

        Assert.Null(test.Room.PhaseEndsAt);
        Assert.Equal(2, studio.Pictures.Count);
        foreach (var player in players)
        {
            var picture = studio.ActivePictureOf(player)!;
            Assert.Equal(player, picture.OwnerId);
            Assert.True(picture.Composition.IsEmpty);
            Assert.False(string.IsNullOrEmpty(picture.Idea));
        }

        test.Advance(TimeSpan.FromHours(2));
        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
    }

    [Fact]
    public void Players_never_write_prompts_first()
    {
        var (test, _, _) = Started(0, Solo with { PlayersWritePrompts = true });

        Assert.Equal(RoomPhase.Creating, test.Room.Phase);
    }

    [Fact]
    public void A_player_can_start_new_pictures_and_go_back_to_an_old_one()
    {
        var (test, _, studio) = Started(0);
        var first = studio.ActivePictureOf(test.Host)!;
        test.Room.EditSoloPicture(test.Host, first.Id, Add(Sticker("a")), test.Now);

        var second = test.Room.NewSoloPicture(test.Host, test.Now);
        Assert.Equal(second.Id, studio.ActivePictureOf(test.Host)!.Id);
        Assert.True(second.Composition.IsEmpty);

        test.Room.OpenSoloPicture(test.Host, first.Id, test.Now);
        Assert.Equal(first.Id, studio.ActivePictureOf(test.Host)!.Id);
        Assert.Equal("a", Assert.Single(first.Composition.Items).Id);
        Assert.Equal(1, first.Version);
    }

    [Fact]
    public void There_is_a_limit_on_pictures_per_player()
    {
        var (test, _, _) = Started(0);
        for (var i = 1; i < GameTiming.MaxSoloPicturesPerPlayer; i++)
        {
            test.Room.NewSoloPicture(test.Host, test.Now);
        }

        Assert.Throws<GameRuleException>(() => test.Room.NewSoloPicture(test.Host, test.Now));
    }

    [Fact]
    public void Others_can_only_change_a_picture_after_the_owner_says_yes()
    {
        var (test, players, studio) = Started();
        var sam = players[1];
        var picture = studio.ActivePictureOf(test.Host)!;

        Assert.Throws<GameRuleException>(() => test.Room.EditSoloPicture(sam, picture.Id, Add(Sticker("s")), test.Now));
        Assert.Throws<GameRuleException>(() => test.Room.OpenSoloPicture(sam, picture.Id, test.Now));

        test.Room.AskToHelp(sam, picture.Id, test.Now);
        Assert.True(studio.HasAsked(picture.Id, sam));
        Assert.Throws<GameRuleException>(() => test.Room.AskToHelp(sam, picture.Id, test.Now));
        // Only the owner answers.
        Assert.Throws<GameRuleException>(() => test.Room.AnswerHelp(sam, picture.Id, sam, true, test.Now));

        test.Room.AnswerHelp(test.Host, picture.Id, sam, allow: true, test.Now);
        test.Room.OpenSoloPicture(sam, picture.Id, test.Now);
        test.Room.EditSoloPicture(sam, picture.Id, Add(Sticker("s")), test.Now);

        Assert.Contains(sam, picture.Helpers);
        Assert.Equal("s", Assert.Single(picture.Composition.Items).Id);
        Assert.Equal([sam], picture.MadeWith);
        Assert.Equal([test.Host, sam], studio.WorkingOn(picture.Id).OrderBy(id => id == sam));
    }

    [Fact]
    public void A_no_thanks_is_remembered_until_asking_again()
    {
        var (test, players, studio) = Started();
        var sam = players[1];
        var picture = studio.ActivePictureOf(test.Host)!;

        test.Room.AskToHelp(sam, picture.Id, test.Now);
        test.Room.AnswerHelp(test.Host, picture.Id, sam, allow: false, test.Now);

        Assert.True(studio.WasDeclined(picture.Id, sam));
        Assert.False(picture.CanEdit(sam));
        Assert.Throws<GameRuleException>(() => test.Room.AnswerHelp(test.Host, picture.Id, sam, true, test.Now));

        test.Room.AskToHelp(sam, picture.Id, test.Now);
        Assert.False(studio.WasDeclined(picture.Id, sam));
    }

    [Fact]
    public void A_helper_who_is_sent_away_goes_back_to_their_own_picture()
    {
        var (test, players, studio) = Started();
        var sam = players[1];
        var own = studio.ActivePictureOf(sam)!;
        var picture = studio.ActivePictureOf(test.Host)!;
        test.Room.AskToHelp(sam, picture.Id, test.Now);
        test.Room.AnswerHelp(test.Host, picture.Id, sam, allow: true, test.Now);
        test.Room.OpenSoloPicture(sam, picture.Id, test.Now);

        test.Room.StopHelping(test.Host, picture.Id, sam, test.Now);

        Assert.False(picture.CanEdit(sam));
        Assert.Equal(own.Id, studio.ActivePictureOf(sam)!.Id);
        Assert.Empty(picture.MadeWith); // they never changed anything
    }

    [Fact]
    public void Two_people_drawing_on_the_same_layer_keep_both_lines()
    {
        var (test, players, studio) = Started();
        var sam = players[1];
        var picture = studio.ActivePictureOf(test.Host)!;
        test.Room.AskToHelp(sam, picture.Id, test.Now);
        test.Room.AnswerHelp(test.Host, picture.Id, sam, allow: true, test.Now);
        test.Room.EditSoloPicture(test.Host, picture.Id, Add(Layer("ink", Line("a"))), test.Now);

        // Both draw a line on "ink" without having seen the other's.
        test.Room.EditSoloPicture(test.Host, picture.Id, new CompositionEdit(null, null, [new StrokeChange("ink", [Line("b")], null)], null), test.Now);
        test.Room.EditSoloPicture(sam, picture.Id, new CompositionEdit(null, null, [new StrokeChange("ink", [Line("c")], null)], null), test.Now);
        Assert.Equal(["a", "b", "c"], picture.Composition.Items.Single().Strokes!.Select(s => s.Id));

        // Undoing a line removes only that line; applying the same change twice changes nothing.
        var undo = new CompositionEdit(null, null, [new StrokeChange("ink", null, ["b"])], null);
        test.Room.EditSoloPicture(test.Host, picture.Id, undo, test.Now);
        test.Room.EditSoloPicture(test.Host, picture.Id, undo, test.Now);
        Assert.Equal(["a", "c"], picture.Composition.Items.Single().Strokes!.Select(s => s.Id));

        // Taking every line away removes the layer.
        test.Room.EditSoloPicture(sam, picture.Id, new CompositionEdit(null, null, [new StrokeChange("ink", null, ["a", "c"])], null), test.Now);
        Assert.True(picture.Composition.IsEmpty);
    }

    [Fact]
    public void Moving_a_sticker_and_reordering_keep_the_other_persons_new_sticker()
    {
        var (test, _, studio) = Started(0);
        var picture = studio.ActivePictureOf(test.Host)!;
        test.Room.EditSoloPicture(test.Host, picture.Id, Add(Sticker("a"), Sticker("b")), test.Now);
        // Someone else adds "c" on top.
        test.Room.EditSoloPicture(test.Host, picture.Id, Add(Sticker("c", "cat")), test.Now);

        // A change made without knowing about "c": move "a" and put it above "b".
        var edit = new CompositionEdit([Sticker("a", x: 0.9)], null, null, ["b", "a"]);
        test.Room.EditSoloPicture(test.Host, picture.Id, edit, test.Now);

        Assert.Equal(["b", "a", "c"], picture.Composition.Items.Select(i => i.Id));
        Assert.Equal(0.9, picture.Composition.Items[1].X);
    }

    [Fact]
    public void A_solo_picture_follows_the_room_rules()
    {
        var (test, _, studio) = Started(0, Solo with { AllowText = false, MaxStickers = 2 });
        var picture = studio.ActivePictureOf(test.Host)!;

        Assert.Throws<GameRuleException>(() => test.Room.EditSoloPicture(test.Host, picture.Id,
            Add(new CompositionItem { Id = "t", Kind = CompositionItemKind.Text, Text = "hi" }), test.Now));
        Assert.Throws<GameRuleException>(() => test.Room.EditSoloPicture(test.Host, picture.Id,
            Add(Sticker("a"), Sticker("b"), Sticker("c")), test.Now));
        Assert.True(picture.Composition.IsEmpty);
    }

    [Fact]
    public void Handing_in_is_not_how_solo_works()
    {
        var (test, _, _) = Started(0);

        Assert.Throws<GameRuleException>(() => test.Submit(test.Host));
    }

    [Fact]
    public void The_host_finishes_and_every_picture_with_something_on_it_is_kept()
    {
        var (test, players, studio) = Started();
        test.Room.EditSoloPicture(test.Host, studio.ActivePictureOf(test.Host)!.Id, Add(Sticker("a")), test.Now);
        var second = test.Room.NewSoloPicture(test.Host, test.Now);
        test.Room.EditSoloPicture(test.Host, second.Id, Add(Sticker("b")), test.Now);

        Assert.Throws<GameRuleException>(() => test.Room.FinishSolo(players[1], test.Now));
        test.Room.FinishSolo(test.Host, test.Now);

        Assert.Equal(RoomPhase.MatchOver, test.Room.Phase);
        var archived = test.Room.TakeCompletedMatch()!;
        Assert.Equal(GameMode.Solo, archived.Mode);
        Assert.Equal(2, archived.Submissions.Count); // Sam's blank picture is left out
        Assert.All(archived.Submissions, s => Assert.Equal(test.Host, s.UserId));
        Assert.Empty(archived.Votes);
    }

    [Fact]
    public void Solo_actions_only_work_during_a_solo_game()
    {
        var (test, players) = TestRoom.WithPlayers(1);
        test.Start();

        Assert.Throws<GameRuleException>(() => test.Room.NewSoloPicture(players[0], test.Now));
        Assert.Throws<GameRuleException>(() => test.Room.FinishSolo(test.Host, test.Now));
    }
}
