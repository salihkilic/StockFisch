using StockFisch.Api.Counts;

namespace StockFisch.Api.Tests;

public class CountRulesTests
{
    [Theory]
    [InlineData("5", 5)]
    [InlineData(" 5 ", 5)]
    [InlineData("007", 7)]
    [InlineData("1", 1)]
    [InlineData("100000", 100000)]
    public void An_add_count_in_digits_from_1_to_100000_is_accepted(string text, int expected)
    {
        Assert.Equal(expected, CountRules.ParseAdd(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("+1")]
    [InlineData("1.5")]
    [InlineData("10.0")]
    [InlineData("1,000")]
    [InlineData("1e3")]
    [InlineData("abc")]
    [InlineData("100001")]
    [InlineData("\t5")]
    [InlineData("１")]
    [InlineData("99999999999999999999")]
    public void Anything_else_is_refused_as_an_add_count(string? text)
    {
        Assert.Null(CountRules.ParseAdd(text));
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData(" 000 ", 0)]
    [InlineData("1000000", 1000000)]
    public void A_set_count_from_0_to_1000000_is_accepted(string text, int expected)
    {
        Assert.Equal(expected, CountRules.ParseSet(text));
    }

    [Theory]
    [InlineData("1000001")]
    [InlineData("x")]
    [InlineData("")]
    [InlineData("-0")]
    [InlineData("99999999999999999999")]
    public void A_set_count_outside_0_to_1000000_is_refused(string text)
    {
        Assert.Null(CountRules.ParseSet(text));
    }

    [Fact]
    public void Messages_write_numbers_with_commas()
    {
        Assert.Equal("Enter a whole number from 1 to 100,000.", CountRules.AddCountInvalidError().Message);
        Assert.Equal("Enter a whole number from 0 to 1,000,000.", CountRules.SetCountInvalidError().Message);
        Assert.Equal(
            "A part can have at most 1,000,000 in one place; Box 3 has 999,990 of it now.",
            CountRules.OverLimitError("Box 3", 999_990).Message);
    }
}
