using System.Net.Http.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using StickerParty.Api.Contracts;
using StickerParty.Api.Tests.Infrastructure;
using StickerParty.Domain.Compositions;
using StickerParty.Domain.Matches;
using StickerParty.Domain.Rooms;

namespace StickerParty.Api.Tests;

public sealed class GameHubTests(StickerPartyFactory factory) : IClassFixture<StickerPartyFactory>
{
    [Fact]
    public async Task Two_players_can_play_a_full_competitive_match_and_it_is_saved()
    {
        await using var game = await TwoPlayerGameAsync();
        var (host, sam, code) = (game.Host, game.Sam, game.Code);

        await host.Connection.InvokeAsync("UpdateSettings", new RoomSettingsDto(GameMode.Competitive, 1, 30, 15, 4));
        await sam.WaitForAsync(s => s.Settings.Rounds == 1);

        await host.Connection.InvokeAsync("StartMatch");
        var creating = await sam.WaitForAsync(s => s.Phase == RoomPhase.Creating);
        Assert.False(string.IsNullOrEmpty(creating.Competitive!.Prompt));
        Assert.Empty(creating.Competitive.Submissions); // nothing is revealed while creating

        await host.Connection.InvokeAsync("SubmitComposition", Drawing("cat"));
        await sam.WaitForAsync(s => s.Players.Any(p => p.Id == host.Guest.UserId && p.HasSubmitted));
        await sam.Connection.InvokeAsync("SubmitComposition", Drawing("frog"));

        var voting = await host.WaitForAsync(s => s.Phase == RoomPhase.Voting);
        Assert.Equal(2, voting.Competitive!.Submissions.Count);
        Assert.All(voting.Competitive.Submissions, s => Assert.Null(s.AuthorNickname)); // anonymous

        await VoteForOtherAsync(host);
        await VoteForOtherAsync(sam);

        var results = await host.WaitForAsync(s => s.Phase == RoomPhase.RoundResults);
        Assert.All(results.Competitive!.Submissions, s => Assert.Equal(1, s.Votes));
        Assert.NotNull(results.Standings);

        await host.Connection.InvokeAsync("Advance");
        var over = await sam.WaitForAsync(s => s.Phase == RoomPhase.MatchOver);
        Assert.All(over.Standings!, s => Assert.Equal(1, s.Placement));
        Assert.Single(over.Competitive!.Highlights);

        using var client = factory.CreateClient();
        var history = await client.GetFromJsonAsync<List<MatchSummaryResponse>>($"/api/rooms/{code}/matches", StickerPartyFactory.Json);
        var saved = Assert.Single(history!);
        Assert.Equal(GameMode.Competitive, saved.Mode);
        Assert.Equal(2, saved.Standings.Count);
    }

    [Fact]
    public async Task Rule_violations_are_reported_to_the_caller()
    {
        await using var game = await TwoPlayerGameAsync();

        var notHost = await Assert.ThrowsAsync<HubException>(() => game.Sam.Connection.InvokeAsync("StartMatch"));
        Assert.Contains("Only the host", notHost.Message, StringComparison.Ordinal);

        await game.Host.Connection.InvokeAsync("StartMatch");
        await game.Host.WaitForAsync(s => s.Phase == RoomPhase.Creating);

        var unknownSticker = await Assert.ThrowsAsync<HubException>(() =>
            game.Host.Connection.InvokeAsync("SubmitComposition", Drawing("not-a-sticker")));
        Assert.Contains("sticker", unknownSticker.Message, StringComparison.Ordinal);

        await game.Host.Connection.InvokeAsync("SubmitComposition", Drawing("cat"));
        await game.Sam.Connection.InvokeAsync("SubmitComposition", Drawing("frog"));
        var voting = await game.Host.WaitForAsync(s => s.Phase == RoomPhase.Voting);
        var own = voting.Competitive!.Submissions.Single(s => s.IsYours);

        var selfVote = await Assert.ThrowsAsync<HubException>(() => game.Host.Connection.InvokeAsync("CastVote", own.Id));
        Assert.Contains("own creation", selfVote.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Joining_the_hub_without_joining_the_room_first_is_rejected()
    {
        var host = await factory.CreateGuestAsync("Host");
        var code = await factory.CreateRoomAsync(host);
        var stranger = await factory.CreateGuestAsync("Stranger");
        await using var client = await PlayerClient.ConnectAsync(factory, stranger);

        await Assert.ThrowsAsync<HubException>(() => client.JoinRoomAsync(code));
    }

    [Fact]
    public async Task Lobby_updates_reach_everyone_and_disconnects_are_visible()
    {
        await using var game = await TwoPlayerGameAsync();

        var hostView = await game.Host.WaitForAsync(s => s.Players.Count == 2 && s.Players.All(p => p.IsConnected));
        Assert.Equal(game.Host.Guest.UserId, hostView.HostId);
        Assert.Equal("rocket", hostView.Players.Single(p => p.Id == game.Host.Guest.UserId).Avatar);

        await game.Sam.Connection.StopAsync();

        await game.Host.WaitForAsync(s => s.Players.Single(p => p.Id == game.Sam.Guest.UserId).IsConnected == false);
    }

    [Fact]
    public async Task Secret_prompt_hides_the_others_prompts_and_takes_guesses()
    {
        await using var game = await TwoPlayerGameAsync();
        var (host, sam) = (game.Host, game.Sam);
        await host.Connection.InvokeAsync("UpdateSettings", new RoomSettingsDto(GameMode.SecretPrompt, 1, 30, 15, 4));
        await sam.WaitForAsync(s => s.Settings.Mode == GameMode.SecretPrompt);

        await host.Connection.InvokeAsync("StartMatch");
        var hostView = await host.WaitForAsync(s => s.Phase == RoomPhase.Creating);
        var samView = await sam.WaitForAsync(s => s.Phase == RoomPhase.Creating);
        Assert.NotEqual(hostView.Competitive!.Prompt, samView.Competitive!.Prompt);
        Assert.Null(samView.Competitive.PromptOptions); // the options would give the prompts away

        await host.Connection.InvokeAsync("SubmitComposition", Drawing("cat"));
        await sam.Connection.InvokeAsync("SubmitComposition", Drawing("frog"));

        var voting = await sam.WaitForAsync(s => s.Phase == RoomPhase.Voting);
        var options = voting.Competitive!.PromptOptions!;
        var hostsCreation = voting.Competitive.Submissions.Single(s => !s.IsYours);
        Assert.Null(hostsCreation.Prompt);
        Assert.Equal(samView.Competitive.Prompt, voting.Competitive.Submissions.Single(s => s.IsYours).Prompt);

        var vote = await Assert.ThrowsAsync<HubException>(() => sam.Connection.InvokeAsync("CastVote", hostsCreation.Id));
        Assert.Contains("guess", vote.Message, StringComparison.Ordinal);

        await sam.Connection.InvokeAsync("GuessPrompt", hostsCreation.Id, options.ToList().IndexOf(hostView.Competitive.Prompt));
        var hostVoting = await host.WaitForAsync(s => s.Phase == RoomPhase.Voting);
        await host.Connection.InvokeAsync("GuessPrompt", hostVoting.Competitive!.Submissions.Single(s => !s.IsYours).Id, 0);

        var results = await sam.WaitForAsync(s => s.Phase == RoomPhase.RoundResults);
        var guessedRight = results.Competitive!.Submissions.Single(s => !s.IsYours);
        Assert.Equal(1, guessedRight.Votes);
        Assert.Equal(hostView.Competitive.Prompt, guessedRight.Prompt);
        Assert.True(results.Standings!.Single(s => s.PlayerId == sam.Guest.UserId).Score >= 100);
    }

    [Fact]
    public async Task Exquisite_stickers_reveals_creatures_made_by_both_players()
    {
        await using var game = await TwoPlayerGameAsync();
        var (host, sam) = (game.Host, game.Sam);
        await host.Connection.InvokeAsync("UpdateSettings", new RoomSettingsDto(GameMode.ExquisiteStickers, 1, 30, 15, 4));
        await sam.WaitForAsync(s => s.Settings.Mode == GameMode.ExquisiteStickers);
        await host.Connection.InvokeAsync("StartMatch");

        for (var step = 1; step <= 3; step++)
        {
            var view = await sam.WaitForAsync(s => s.Phase == RoomPhase.Creating && s.Exquisite!.Step == step);
            Assert.Equal(ExquisiteGame.SectionNames[step - 1], view.Exquisite!.Section);
            Assert.Equal(step > 1, view.Exquisite.PartAbove is not null);
            await host.Connection.InvokeAsync("SubmitComposition", Drawing("cat"));
            await sam.Connection.InvokeAsync("SubmitComposition", Drawing("frog"));
        }

        var reveal = await host.WaitForAsync(s => s.Phase == RoomPhase.ChainReveal);
        var creature = Assert.Single(reveal.Exquisite!.RevealedCreatures);
        Assert.Equal(["head", "body", "legs"], creature.Parts.Select(p => p.Section));
        Assert.Equal(2, creature.Parts.Select(p => p.PlayerId).Distinct().Count());
    }

    [Fact]
    public async Task Story_mode_alternates_a_picture_and_a_written_part()
    {
        await using var game = await TwoPlayerGameAsync();
        var (host, sam) = (game.Host, game.Sam);
        await host.Connection.InvokeAsync("UpdateSettings", new RoomSettingsDto(GameMode.Story, 1, 30, 15, 4));
        await sam.WaitForAsync(s => s.Settings.Mode == GameMode.Story);
        await host.Connection.InvokeAsync("StartMatch");

        var first = await host.WaitForAsync(s => s.Phase == RoomPhase.Creating && s.Telephone!.IsYourTurn);
        Assert.False(first.Telephone!.Story!.IsTextTurn);
        Assert.False(string.IsNullOrEmpty(first.Telephone.Story.TextToIllustrate));
        await host.Connection.InvokeAsync("SubmitComposition", Drawing("cat"));

        var writing = await sam.WaitForAsync(s => s.Telephone!.IsYourTurn);
        Assert.True(writing.Telephone!.Story!.IsTextTurn);
        Assert.Equal("cat", writing.Telephone.Story.PictureToContinue!.Items.Single().StickerId);
        Assert.Null(writing.Telephone.Prompt); // the opening stays hidden
        await sam.Connection.InvokeAsync("SubmitStoryText", "The cat opened a café");

        var reveal = await host.WaitForAsync(s => s.Phase is RoomPhase.ChainReveal or RoomPhase.MatchOver && s.Telephone!.TotalLinks == 2);
        Assert.Equal(GameMode.Story, reveal.MatchMode);
    }

    [Fact]
    public async Task Solo_lets_friends_watch_ask_to_help_and_draw_on_one_picture()
    {
        await using var game = await TwoPlayerGameAsync();
        var (host, sam) = (game.Host, game.Sam);
        await host.Connection.InvokeAsync("UpdateSettings", new RoomSettingsDto(GameMode.Solo, 1, 30, 15, 4));
        await sam.WaitForAsync(s => s.Settings.Mode == GameMode.Solo);
        await host.Connection.InvokeAsync("StartMatch");

        var start = await host.WaitForAsync(s => s.Phase == RoomPhase.Creating && s.Solo is not null);
        Assert.Null(start.PhaseEndsAt);
        var hostPicture = start.Solo!.YourPictureId!.Value;

        // The host draws; Sam watches it live but cannot change it yet.
        var ink = new CompositionItem
        {
            Id = "ink",
            Kind = CompositionItemKind.Drawing,
            Strokes = [new Stroke { Id = "s1", Color = "#FF0000", Width = 10, Points = [10, 10, 90, 90] }],
        };
        await host.Connection.InvokeAsync("EditSoloPicture", hostPicture, new CompositionEdit([ink], null, null, null));
        var watching = await sam.WaitForAsync(s => s.Solo!.Pictures.Any(p => p.Id == hostPicture && p.Version == 1));
        var seen = watching.Solo!.Pictures.Single(p => p.Id == hostPicture);
        Assert.False(seen.CanEdit);
        Assert.Equal("s1", seen.Composition!.Items.Single().Strokes!.Single().Id);
        await Assert.ThrowsAsync<HubException>(() =>
            sam.Connection.InvokeAsync("EditSoloPicture", hostPicture, new CompositionEdit([ink], null, null, null)));

        // Sam asks, the host says yes, and both draw on the same layer.
        await sam.Connection.InvokeAsync("AskToHelp", hostPicture);
        var asked = await host.WaitForAsync(s => s.Solo!.HelpRequests.Count == 1);
        Assert.Equal("Sam", asked.Solo!.HelpRequests.Single().RequesterNickname);
        await host.Connection.InvokeAsync("AnswerHelp", hostPicture, watching.YouId, true);
        await sam.WaitForAsync(s => s.Solo!.Pictures.Single(p => p.Id == hostPicture).CanEdit);
        await sam.Connection.InvokeAsync("OpenSoloPicture", hostPicture);

        var line = new Stroke { Id = "s2", Color = "#0000FF", Width = 10, Points = [500, 10, 600, 90] };
        await sam.Connection.InvokeAsync("EditSoloPicture", hostPicture, new CompositionEdit(null, null, [new StrokeChange("ink", [line], null)], null));
        var both = await host.WaitForAsync(s => s.Solo!.Pictures.Single(p => p.Id == hostPicture).Version == 2);
        var picture = both.Solo!.Pictures.Single(p => p.Id == hostPicture);
        Assert.Equal(["s1", "s2"], picture.Composition!.Items.Single().Strokes!.Select(s => s.Id));
        Assert.Contains(watching.YouId, picture.WorkingIds);

        // The host starts another picture, then ends the game: only pictures with something on them stay.
        var second = await host.Connection.InvokeAsync<Guid>("NewSoloPicture");
        await host.WaitForAsync(s => s.Solo!.YourPictureId == second);
        await Assert.ThrowsAsync<HubException>(() => sam.Connection.InvokeAsync("FinishSolo"));
        await host.Connection.InvokeAsync("FinishSolo");

        var over = await sam.WaitForAsync(s => s.Phase == RoomPhase.MatchOver);
        var kept = Assert.Single(over.Solo!.Pictures);
        Assert.Equal(hostPicture, kept.Id);
        Assert.Equal([watching.YouId], kept.MadeWithIds);
    }

    [Fact]
    public async Task Versus_duelists_get_opposite_sides_and_the_judge_votes()
    {
        await using var game = await TwoPlayerGameAsync();
        var (host, sam) = (game.Host, game.Sam);
        var kimGuest = await factory.CreateGuestAsync("Kim");
        (await factory.JoinRoomAsync(kimGuest, game.Code)).EnsureSuccessStatusCode();
        await using var kim = await PlayerClient.ConnectAsync(factory, kimGuest);
        await kim.JoinRoomAsync(game.Code);

        await host.Connection.InvokeAsync("UpdateSettings", new RoomSettingsDto(GameMode.Versus, 1, 30, 15, 4));
        await kim.WaitForAsync(s => s.Settings.Mode == GameMode.Versus);
        await host.Connection.InvokeAsync("StartMatch");

        var players = new[] { host, sam, kim };
        var views = new List<(PlayerClient Player, RoomStateDto View)>();
        foreach (var player in players)
        {
            views.Add((player, await player.WaitForAsync(s => s.Phase == RoomPhase.Creating)));
        }

        var duelists = views.Where(v => v.View.Competitive!.Versus!.YourSide is not null).ToList();
        var judge = Assert.Single(views, v => v.View.Competitive!.Versus!.YourSide is null);
        Assert.Equal(2, duelists.Count);
        Assert.NotEqual(duelists[0].View.Competitive!.Prompt, duelists[1].View.Competitive!.Prompt);
        Assert.True(judge.View.Players.Single(p => p.Id == judge.Player.Guest.UserId).IsJudge);

        await duelists[0].Player.Connection.InvokeAsync("SubmitComposition", Drawing("cat"));
        await duelists[1].Player.Connection.InvokeAsync("SubmitComposition", Drawing("frog"));

        var voting = await judge.Player.WaitForAsync(s => s.Phase == RoomPhase.Voting);
        var duel = Assert.Single(voting.Competitive!.Versus!.Duels);
        Assert.True(duel.CanVote);
        var left = voting.Competitive.Submissions.Single(s => s.Side == "left");
        Assert.Equal(voting.Competitive.Versus.Left, left.Prompt);
        await judge.Player.Connection.InvokeAsync("CastVote", left.Id);

        var results = await judge.Player.WaitForAsync(s => s.Phase == RoomPhase.RoundResults);
        var winner = results.Competitive!.Submissions.Single(s => s.Side == "left");
        Assert.Equal((1, 150), (winner.Votes, winner.Points));
    }

    [Fact]
    public async Task Own_prompts_reach_the_players()
    {
        await using var game = await TwoPlayerGameAsync();
        var (host, sam) = (game.Host, game.Sam);
        await host.Connection.InvokeAsync(
            "UpdateSettings",
            new RoomSettingsDto(GameMode.PosterBattle, 1, 30, 15, 4, CustomPrompts: ["  A poster for our   class trip "]));
        var hostLobby = await host.WaitForAsync(s => s.Settings.CustomPrompts is { Count: 1 });
        Assert.Equal("A poster for our class trip", hostLobby.Settings.CustomPrompts![0]);

        // The others only learn how many there are, so the prompts stay a surprise.
        var samLobby = await sam.WaitForAsync(s => s.Settings.CustomPromptCount == 1);
        Assert.Empty(samLobby.Settings.CustomPrompts!);

        await host.Connection.InvokeAsync("StartMatch");
        var creating = await sam.WaitForAsync(s => s.Phase == RoomPhase.Creating);

        Assert.Equal("A poster for our class trip", creating.Competitive!.Prompt);
    }

    [Fact]
    public async Task Players_write_the_prompts_before_the_first_round()
    {
        await using var game = await TwoPlayerGameAsync();
        var (host, sam) = (game.Host, game.Sam);
        await host.Connection.InvokeAsync(
            "UpdateSettings",
            new RoomSettingsDto(GameMode.Competitive, 1, 30, 15, 4, PlayersWritePrompts: true));
        await sam.WaitForAsync(s => s.Settings.PlayersWritePrompts);
        await host.Connection.InvokeAsync("StartMatch");

        var writing = await sam.WaitForAsync(s => s.Phase == RoomPhase.WritingPrompts);
        // Everyone gets the "3, 2, 1" first, and the writing timer only starts after it.
        Assert.NotNull(writing.PlayStartsAt);
        Assert.Equal(TimeSpan.FromSeconds(GameTiming.PromptWritingSeconds), writing.PhaseEndsAt - writing.PlayStartsAt);
        Assert.Equal((null, 0, 2, false), (writing.PromptWriting!.YourPrompt, writing.PromptWriting.Written, writing.PromptWriting.Writers, writing.PromptWriting.Sides));

        await sam.Connection.InvokeAsync("SubmitWrittenPrompt", "A frog  at the opera");
        var written = await sam.WaitForAsync(s => s.PromptWriting?.YourPrompt is not null);
        Assert.Equal("A frog at the opera", written.PromptWriting!.YourPrompt);
        Assert.True(written.Players.Single(p => p.Id == sam.Guest.UserId).HasSubmitted);

        // The host does not write one and skips the wait.
        await host.Connection.InvokeAsync("Advance");
        var creating = await host.WaitForAsync(s => s.Phase == RoomPhase.Creating);
        Assert.Equal("A frog at the opera", creating.Competitive!.Prompt);
        Assert.Null(creating.PromptWriting);
    }

    private static Composition Drawing(string stickerId) =>
        new([new CompositionItem { Id = "item-1", Kind = CompositionItemKind.Sticker, StickerId = stickerId, X = 0.5, Y = 0.5 }]);

    private static async Task VoteForOtherAsync(PlayerClient player)
    {
        var state = await player.WaitForAsync(s => s.Phase == RoomPhase.Voting);
        var other = state.Competitive!.Submissions.First(s => !s.IsYours);
        await player.Connection.InvokeAsync("CastVote", other.Id);
    }

    private async Task<Game> TwoPlayerGameAsync()
    {
        var hostGuest = await factory.CreateGuestAsync("Alex", "rocket");
        var code = await factory.CreateRoomAsync(hostGuest);
        var samGuest = await factory.CreateGuestAsync("Sam");
        (await factory.JoinRoomAsync(samGuest, code)).EnsureSuccessStatusCode();

        var host = await PlayerClient.ConnectAsync(factory, hostGuest);
        var sam = await PlayerClient.ConnectAsync(factory, samGuest);
        await host.JoinRoomAsync(code);
        await sam.JoinRoomAsync(code);
        return new Game(host, sam, code);
    }

    private sealed record Game(PlayerClient Host, PlayerClient Sam, string Code) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await Host.DisposeAsync();
            await Sam.DisposeAsync();
        }
    }
}
