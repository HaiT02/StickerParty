using StickerParty.Domain.Compositions;
using StickerParty.Domain.Scoring;
using StickerParty.Domain.Stickers;

namespace StickerParty.Domain.Tests;

public class ScoreCalculatorTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();
    private static readonly Guid SubA = Guid.NewGuid();
    private static readonly Guid SubB = Guid.NewGuid();
    private static readonly Guid SubC = Guid.NewGuid();

    private static readonly (Guid, Guid)[] Submissions = [(SubA, A), (SubB, B), (SubC, C)];

    [Fact]
    public void Votes_give_points_and_the_leader_gets_a_bonus()
    {
        var points = ScoreCalculator.CalculateRoundPoints(Submissions, [SubA, SubA, SubB]);

        Assert.Equal(250, points[A]);
        Assert.Equal(100, points[B]);
        Assert.Equal(0, points[C]);
    }

    [Fact]
    public void Tied_leaders_all_get_the_bonus()
    {
        var points = ScoreCalculator.CalculateRoundPoints(Submissions, [SubA, SubB]);

        Assert.Equal(150, points[A]);
        Assert.Equal(150, points[B]);
        Assert.Equal(0, points[C]);
    }

    [Fact]
    public void No_votes_means_no_bonus()
    {
        var points = ScoreCalculator.CalculateRoundPoints(Submissions, []);

        Assert.All(points.Values, p => Assert.Equal(0, p));
    }

    [Fact]
    public void Ranking_shares_placement_on_ties()
    {
        var standings = ScoreCalculator.Rank([(A, "Alex", 300), (B, "Sam", 300), (C, "Jamie", 100)]);

        Assert.Equal([1, 1, 3], standings.Select(s => s.Placement));
        Assert.Equal("Jamie", standings[^1].Nickname);
    }
}

public class CompositionTests
{
    [Fact]
    public void Sanitize_clamps_positions_scale_and_rotation()
    {
        var input = new Composition([
            new CompositionItem { Id = "a", Kind = CompositionItemKind.Sticker, StickerId = "star", X = 2, Y = -1, Scale = 99, Rotation = 270 },
        ]);

        var item = Composition.Sanitize(input, StickerCatalog.Contains).Items[0];

        Assert.Equal(1, item.X);
        Assert.Equal(0, item.Y);
        Assert.Equal(Composition.MaxScale, item.Scale);
        Assert.Equal(-90, item.Rotation);
    }

    [Fact]
    public void Sanitize_handles_non_finite_numbers()
    {
        var input = new Composition([
            new CompositionItem { Id = "a", Kind = CompositionItemKind.Sticker, StickerId = "star", X = double.NaN, Scale = double.PositiveInfinity },
        ]);

        var item = Composition.Sanitize(input, StickerCatalog.Contains).Items[0];

        Assert.Equal(0.5, item.X);
        Assert.Equal(1, item.Scale);
    }

    [Fact]
    public void Sanitize_rejects_unknown_stickers()
    {
        var input = new Composition([new CompositionItem { Id = "a", Kind = CompositionItemKind.Sticker, StickerId = "nope" }]);

        Assert.Throws<GameRuleException>(() => Composition.Sanitize(input, StickerCatalog.Contains));
    }

    [Fact]
    public void Sanitize_rejects_too_many_items_and_duplicate_ids()
    {
        var tooMany = new Composition(Enumerable.Range(0, Composition.MaxItems + 1)
            .Select(i => new CompositionItem { Id = $"i{i}", Kind = CompositionItemKind.Sticker, StickerId = "star" })
            .ToList());
        var duplicates = new Composition([
            new CompositionItem { Id = "same", Kind = CompositionItemKind.Sticker, StickerId = "star" },
            new CompositionItem { Id = "same", Kind = CompositionItemKind.Sticker, StickerId = "heart" },
        ]);

        Assert.Throws<GameRuleException>(() => Composition.Sanitize(tooMany, StickerCatalog.Contains));
        Assert.Throws<GameRuleException>(() => Composition.Sanitize(duplicates, StickerCatalog.Contains));
    }

    [Fact]
    public void Sanitize_keeps_a_drawing_on_the_canvas_and_covering_all_of_it()
    {
        var input = new Composition([
            new CompositionItem
            {
                Id = "d",
                Kind = CompositionItemKind.Drawing,
                X = 0.1,
                Scale = 3,
                Rotation = 45,
                Text = "sneaky",
                Strokes =
                [
                    new Stroke { Color = "#c0392b", Width = 999, Points = [-5, 10, 2000, 900] },
                    new Stroke { Color = "#C0392B", Erase = true, Width = 0, Points = [500, 300] },
                ],
            },
        ]);

        var item = Composition.Sanitize(input, StickerCatalog.Contains).Items[0];

        Assert.Equal((0.5, 0.5, 1d, 0d), (item.X, item.Y, item.Scale, item.Rotation));
        Assert.Null(item.Text);
        var ink = item.Strokes![0];
        Assert.Equal("#C0392B", ink.Color);
        Assert.Equal(Composition.MaxStrokeWidth, ink.Width);
        Assert.Equal([0, 10, Composition.DrawingWidth, Composition.DrawingHeight], ink.Points);
        var eraser = item.Strokes[1];
        Assert.Null(eraser.Color);
        Assert.Equal(Composition.MinStrokeWidth, eraser.Width);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void Sanitize_rejects_drawings_without_whole_points(int numbers)
    {
        var input = new Composition([
            new CompositionItem
            {
                Id = "d",
                Kind = CompositionItemKind.Drawing,
                Strokes = [new Stroke { Color = "#000000", Points = Enumerable.Repeat(5, numbers).ToArray() }],
            },
        ]);

        Assert.Throws<GameRuleException>(() => Composition.Sanitize(input, StickerCatalog.Contains));
        Assert.Throws<GameRuleException>(() => Composition.Sanitize(
            new Composition([new CompositionItem { Id = "e", Kind = CompositionItemKind.Drawing }]), StickerCatalog.Contains));
    }

    [Fact]
    public void Sanitize_limits_how_detailed_a_drawing_can_be_over_all_layers()
    {
        static CompositionItem Layer(string id, int points) => new()
        {
            Id = id,
            Kind = CompositionItemKind.Drawing,
            Strokes = [new Stroke { Color = "#000000", Points = Enumerable.Repeat(100, points * 2).ToArray() }],
        };
        var half = Composition.MaxDrawingPoints / 2;

        Composition.Sanitize(new Composition([Layer("a", half), Layer("b", half)]), StickerCatalog.Contains);
        Assert.Throws<GameRuleException>(() =>
            Composition.Sanitize(new Composition([Layer("a", half), Layer("b", half + 1)]), StickerCatalog.Contains));
    }

    [Fact]
    public void A_drawing_with_new_strokes_is_not_the_same_as_before()
    {
        var before = new CompositionItem
        {
            Id = "d",
            Kind = CompositionItemKind.Drawing,
            Strokes = [new Stroke { Color = "#000000", Points = [1, 2, 3, 4] }],
        };
        var same = before with { Strokes = [new Stroke { Color = "#000000", Points = [1, 2, 3, 4] }] };
        var more = before with { Strokes = [.. before.Strokes, new Stroke { Erase = true, Points = [1, 2] }] };

        Assert.True(before.SameContentAs(same));
        Assert.False(before.SameContentAs(more));
    }

    [Fact]
    public void Sanitize_trims_text_and_defaults_invalid_colours()
    {
        var input = new Composition([new CompositionItem { Id = "t", Kind = CompositionItemKind.Text, Text = "  hello  ", Color = "red; background:url(x)", StickerId = "star" }]);

        var item = Composition.Sanitize(input, StickerCatalog.Contains).Items[0];

        Assert.Equal("hello", item.Text);
        Assert.Equal(Composition.DefaultTextColor, item.Color);
        Assert.Null(item.StickerId);
    }

    [Fact]
    public void Sanitize_rejects_long_text()
    {
        var input = new Composition([new CompositionItem { Id = "t", Kind = CompositionItemKind.Text, Text = new string('x', Composition.MaxTextLength + 1) }]);

        Assert.Throws<GameRuleException>(() => Composition.Sanitize(input, StickerCatalog.Contains));
    }

    [Fact]
    public void Sticker_catalog_ids_are_unique_and_every_sticker_has_an_image_or_emoji()
    {
        Assert.Equal(StickerCatalog.BuiltIn.Count, StickerCatalog.BuiltIn.Select(s => s.Id).Distinct().Count());
        Assert.All(StickerCatalog.BuiltIn, s => Assert.True(s.AssetPath is not null ^ s.Emoji is not null));
    }
}
