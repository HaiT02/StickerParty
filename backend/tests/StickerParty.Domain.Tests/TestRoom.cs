using StickerParty.Domain.Compositions;
using StickerParty.Domain.Content;
using StickerParty.Domain.Prompts;
using StickerParty.Domain.Rooms;

namespace StickerParty.Domain.Tests;

/// <summary>Builds rooms in a known state and controls time for deterministic tests.</summary>
internal sealed class TestRoom
{
    public static readonly DateTimeOffset Epoch = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private TestRoom(GameRoom room, Guid host)
    {
        Room = room;
        Host = host;
        Now = Epoch;
    }

    public GameRoom Room { get; }

    public Guid Host { get; }

    public DateTimeOffset Now { get; private set; }

    public static TestRoom Create(string hostName = "Alex", bool connectHost = true)
    {
        var host = Guid.NewGuid();
        // A fixed seed keeps the random scenes, pictures and sticker packs the same in every run.
        // The start countdown is off, so a match's first timer starts at once; CountdownTests cover it.
        var room = new GameRoom(Guid.NewGuid(), "ABCDE", host, hostName, Epoch, new FixedPrompts(), content: new RandomGameContent(new Random(42)))
        {
            StartCountdown = TimeSpan.Zero,
        };
        var test = new TestRoom(room, host);
        if (connectHost)
        {
            room.SetConnected(host, connected: true, Epoch);
        }

        return test;
    }

    /// <summary>Host plus the given number of extra connected players, with the given settings applied.</summary>
    public static (TestRoom Test, Guid[] Players) WithPlayers(int extraPlayers, RoomSettings? settings = null)
    {
        var test = Create();
        var players = new List<Guid> { test.Host };
        for (var i = 0; i < extraPlayers; i++)
        {
            players.Add(test.AddPlayer($"Player {i + 1}"));
        }

        if (settings is not null)
        {
            test.Room.UpdateSettings(test.Host, settings, test.Now);
        }

        return (test, players.ToArray());
    }

    public Guid AddPlayer(string nickname, bool connect = true)
    {
        var id = Guid.NewGuid();
        Room.Join(id, nickname, Now);
        if (connect)
        {
            Room.SetConnected(id, connected: true, Now);
        }

        return id;
    }

    public bool Advance(TimeSpan by)
    {
        Now = Now.Add(by);
        return Room.Tick(Now);
    }

    public bool AdvanceSeconds(double seconds) => Advance(TimeSpan.FromSeconds(seconds));

    public void Start() => Room.StartMatch(Host, Now);

    public void Submit(Guid player) => Room.Submit(player, Drawing(), Now);

    public void Vote(Guid voter, Guid author)
    {
        var submission = Room.CurrentMatch!.CurrentRound!.SubmissionBy(author)!;
        Room.CastVote(voter, submission.Id, Now);
    }

    public static Composition Drawing(string stickerId = "star") =>
        new([Sticker(stickerId)]);

    public static Composition Drawing(params CompositionItem[] items) => new(items);

    public static CompositionItem Sticker(string stickerId = "star") =>
        new() { Id = Guid.NewGuid().ToString("N")[..8], Kind = CompositionItemKind.Sticker, StickerId = stickerId };

    public static CompositionItem Text(string text) =>
        new() { Id = Guid.NewGuid().ToString("N")[..8], Kind = CompositionItemKind.Text, Text = text };

    internal sealed class FixedPrompts : IPromptSource
    {
        private int _count;

        public string Next() => $"Prompt {++_count}";
    }
}
