using StickerParty.Domain.Players;

namespace StickerParty.Domain.Tests;

public sealed class AccountRulesTests
{
    [Theory]
    [InlineData("  robin_92  ", "robin_92")]
    [InlineData("Sticker-Queen", "Sticker-Queen")]
    public void Valid_user_names_are_trimmed(string input, string expected) =>
        Assert.Equal(expected, Username.Normalize(input));

    [Theory]
    [InlineData(null)]
    [InlineData("ab")]
    [InlineData("a_name_that_is_far_too_long")]
    [InlineData("has space")]
    [InlineData("åsa")]
    [InlineData("robin!")]
    public void Invalid_user_names_are_rejected(string? input)
    {
        var error = Assert.Throws<GameRuleException>(() => Username.Normalize(input));
        Assert.Equal(ErrorCodes.InvalidUsername, error.Code);
    }

    [Fact]
    public void User_name_keys_ignore_case() =>
        Assert.Equal(Username.ToKey("Robin"), Username.ToKey("rOBIN"));

    [Theory]
    [InlineData(null)]
    [InlineData("1234567")]
    public void Short_passwords_are_rejected(string? password)
    {
        var error = Assert.Throws<GameRuleException>(() => Password.Validate(password));
        Assert.Equal(ErrorCodes.InvalidPassword, error.Code);
    }

    [Fact]
    public void Long_passwords_are_allowed_up_to_the_limit()
    {
        Password.Validate("12345678");
        Password.Validate(new string('x', Password.MaxLength));
        Assert.Throws<GameRuleException>(() => Password.Validate(new string('x', Password.MaxLength + 1)));
    }
}

public sealed class NameFilterTests
{
    [Theory]
    [InlineData("Robin")]
    [InlineData("Sticker Queen")]
    [InlineData("Glass Cass")]
    [InlineData("Peacock")]
    [InlineData("The therapist")]
    [InlineData("Profitable")]
    [InlineData("Slutspel")]
    [InlineData("Åsa 92")]
    [InlineData("Scunthorpe")]
    public void Ordinary_names_are_allowed(string name) => Assert.True(NameFilter.IsAllowed(name));

    [Theory]
    [InlineData("fuck")]
    [InlineData("xXFuckXx")]
    [InlineData("f.u.c.k")]
    [InlineData("f u c k")]
    [InlineData("fuuuuck")]
    [InlineData("FITTA")]
    [InlineData("big ass")]
    [InlineData("b1tch")]
    [InlineData("p0rn king")]
    [InlineData("kuk")]
    [InlineData("1488")]
    public void Offensive_names_are_blocked(string name) => Assert.False(NameFilter.IsAllowed(name));

    [Fact]
    public void Nicknames_use_the_filter()
    {
        var error = Assert.Throws<GameRuleException>(() => Nickname.Normalize("f u c k"));
        Assert.Equal(ErrorCodes.InvalidNickname, error.Code);
    }

    [Fact]
    public void User_names_use_the_filter()
    {
        var error = Assert.Throws<GameRuleException>(() => Username.Normalize("b1tch_99"));
        Assert.Equal(ErrorCodes.InvalidUsername, error.Code);
    }
}
