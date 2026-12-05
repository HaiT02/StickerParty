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
