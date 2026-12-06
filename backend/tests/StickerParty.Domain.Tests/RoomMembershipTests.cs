using StickerParty.Domain.Players;
using StickerParty.Domain.Rooms;

namespace StickerParty.Domain.Tests;

public class RoomMembershipTests
{
    [Fact]
    public void Creator_is_host_and_room_starts_in_lobby()
    {
        var test = TestRoom.Create();

        Assert.Equal(test.Host, test.Room.HostId);
        Assert.Equal(RoomPhase.Lobby, test.Room.Phase);
        Assert.Single(test.Room.Players);
    }

    [Fact]
    public void Players_keep_their_character_and_can_change_it_when_rejoining()
    {
        var test = TestRoom.Create();
        var sam = Guid.NewGuid();

        test.Room.Join(sam, "Sam", test.Now, "frog");
        Assert.Equal("frog", test.Room.FindPlayer(sam)!.Avatar);

        test.Room.Join(sam, "Sam", test.Now, "ghost");
        Assert.Equal("ghost", test.Room.FindPlayer(sam)!.Avatar);
    }

    [Fact]
    public void Unknown_character_is_rejected_and_missing_one_gets_a_stable_default()
    {
        var test = TestRoom.Create();
        var sam = Guid.NewGuid();

        var error = Assert.Throws<GameRuleException>(() => test.Room.Join(sam, "Sam", test.Now, "dragon"));
        Assert.Equal(ErrorCodes.InvalidAvatar, error.Code);

        test.Room.Join(sam, "Sam", test.Now);
        Assert.Equal(Avatar.DefaultFor(sam), test.Room.FindPlayer(sam)!.Avatar);
        Assert.Equal(Avatar.DefaultFor(sam), Avatar.DefaultFor(sam));
    }

    [Fact]
    public void Every_avatar_has_a_unique_id_a_name_and_a_picture()
    {
        Assert.Equal(Avatar.All.Count, Avatar.All.Distinct(StringComparer.Ordinal).Count());
        Assert.All(Avatar.Characters, c =>
        {
            Assert.Matches("^[a-z]+(-[a-z]+)*$", c.Id);
            Assert.True(c.Id.Length <= Avatar.MaxLength);
            Assert.False(string.IsNullOrWhiteSpace(c.Name));
            Assert.False(string.IsNullOrWhiteSpace(c.Description));
            Assert.EndsWith($"/{c.Id}.svg", c.AssetPath);
        });
    }

    [Fact]
    public void The_original_sticker_characters_stay_valid_so_saved_profiles_keep_working()
    {
        Assert.All(Avatar.StickerCharacters, id =>
        {
            Assert.True(Avatar.IsKnown(id));
            Assert.Equal(StickerParty.Domain.Stickers.StickerCatalog.Find(id)!.AssetPath, Avatar.Find(id)!.AssetPath);
        });
        Assert.All(Avatar.All.Except(Avatar.StickerCharacters), id => Assert.Equal($"/avatars/{id}.svg", Avatar.Find(id)!.AssetPath));
    }

    [Fact]
    public void Join_adds_player_and_rejoin_keeps_the_same_player()
    {
        var test = TestRoom.Create();
        var sam = test.AddPlayer("Sam");

        test.Room.Join(sam, "Sammy", test.Now);

        Assert.Equal(2, test.Room.Players.Count);
        Assert.Equal("Sammy", test.Room.FindPlayer(sam)!.Nickname);
    }

    [Fact]
    public void Join_rejects_nickname_already_used_in_room()
    {
        var test = TestRoom.Create("Alex");

        var ex = Assert.Throws<GameRuleException>(() => test.Room.Join(Guid.NewGuid(), "alex", test.Now));

        Assert.Equal(ErrorCodes.NicknameTaken, ex.Code);
    }

    [Fact]
    public void Join_rejects_new_players_when_room_is_full()
    {
        var (test, _) = TestRoom.WithPlayers(1, RoomSettings.Default with { MaxPlayers = 2 });

        var ex = Assert.Throws<GameRuleException>(() => test.Room.Join(Guid.NewGuid(), "Late", test.Now));

        Assert.Equal(ErrorCodes.RoomFull, ex.Code);
    }

    [Fact]
    public void Join_rejects_new_players_during_a_match()
    {
        var (test, _) = TestRoom.WithPlayers(1);
        test.Start();

        var ex = Assert.Throws<GameRuleException>(() => test.Room.Join(Guid.NewGuid(), "Late", test.Now));

        Assert.Equal(ErrorCodes.MatchInProgress, ex.Code);
    }

    [Fact]
    public void Leaving_host_hands_host_role_to_next_connected_player()
    {
        var (test, players) = TestRoom.WithPlayers(2);

        test.Room.Leave(test.Host, test.Now);

        Assert.Equal(players[1], test.Room.HostId);
        Assert.Null(test.Room.FindPlayer(test.Host));
    }

    [Fact]
    public void Disconnected_host_keeps_role_during_grace_period_then_hands_it_over()
    {
        var (test, players) = TestRoom.WithPlayers(1);
        test.Room.SetConnected(test.Host, connected: false, test.Now);

        test.Advance(GameTiming.HostReconnectGrace - TimeSpan.FromSeconds(1));
        Assert.Equal(test.Host, test.Room.HostId);

        test.AdvanceSeconds(2);
        Assert.Equal(players[1], test.Room.HostId);
    }

    [Fact]
    public void Players_disconnected_too_long_are_removed_from_the_lobby()
    {
        var test = TestRoom.Create();
        test.AddPlayer("Ghost", connect: false);

        test.Advance(GameTiming.LobbyDisconnectTimeout + TimeSpan.FromSeconds(1));

        Assert.Single(test.Room.Players);
    }

    [Fact]
    public void Only_host_can_change_settings()
    {
        var (test, players) = TestRoom.WithPlayers(1);

        var ex = Assert.Throws<GameRuleException>(() =>
            test.Room.UpdateSettings(players[1], RoomSettings.Default with { Rounds = 5 }, test.Now));

        Assert.Equal(ErrorCodes.NotHost, ex.Code);
    }

    [Theory]
    [InlineData(0, 90, 30, 8)]
    [InlineData(3, 10, 30, 8)]
    [InlineData(3, 90, 500, 8)]
    [InlineData(3, 90, 30, 1)]
    public void Invalid_settings_are_rejected(int rounds, int creation, int voting, int maxPlayers)
    {
        var test = TestRoom.Create();
        var settings = new RoomSettings(GameMode.Competitive, rounds, creation, voting, maxPlayers);

        var ex = Assert.Throws<GameRuleException>(() => test.Room.UpdateSettings(test.Host, settings, test.Now));

        Assert.Equal(ErrorCodes.InvalidSettings, ex.Code);
    }

    [Fact]
    public void Settings_are_locked_while_a_match_is_running()
    {
        var (test, _) = TestRoom.WithPlayers(1);
        test.Start();

        var ex = Assert.Throws<GameRuleException>(() =>
            test.Room.UpdateSettings(test.Host, RoomSettings.Default, test.Now));

        Assert.Equal(ErrorCodes.WrongPhase, ex.Code);
    }

    [Theory]
    [InlineData("  Sam   the   Player ", "Sam the Player")]
    [InlineData("Jamie", "Jamie")]
    public void Nickname_is_trimmed_and_collapsed(string input, string expected) =>
        Assert.Equal(expected, Nickname.Normalize(input));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ThisNicknameIsWayTooLong")]
    [InlineData("Zero\u200BWidth")]
    public void Invalid_nicknames_are_rejected(string input) =>
        Assert.Equal(ErrorCodes.InvalidNickname, Assert.Throws<GameRuleException>(() => Nickname.Normalize(input)).Code);

    [Theory]
    [InlineData(" abcde ", true, "ABCDE")]
    [InlineData("ab2de", true, "AB2DE")]
    [InlineData("ABCD", false, "ABCD")]
    [InlineData("ABCD0", false, "ABCD0")] // 0 is excluded from the alphabet
    public void Room_codes_are_normalized_and_validated(string input, bool valid, string normalized)
    {
        Assert.Equal(valid, RoomCode.TryNormalize(input, out var code));
        Assert.Equal(normalized, code);
    }

    [Fact]
    public void Generated_room_codes_are_valid()
    {
        var random = new Random(42);
        for (var i = 0; i < 100; i++)
        {
            Assert.True(RoomCode.TryNormalize(RoomCode.Generate(random), out _));
        }
    }
}
