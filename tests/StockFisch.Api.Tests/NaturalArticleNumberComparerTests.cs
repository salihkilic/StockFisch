using StockFisch.Api.Parts;

namespace StockFisch.Api.Tests;

public class NaturalArticleNumberComparerTests
{
    private static int Compare(string x, string y) => NaturalArticleNumberComparer.Instance.Compare(x, y);

    [Theory]
    [InlineData("31982", "130593")]
    [InlineData("35A", "135A")]
    [InlineData("35-1", "35A")]
    [InlineData("1A", "A1")]
    [InlineData("35", "35A")]
    [InlineData("35a", "35B")]
    [InlineData("35A", "35b")]
    [InlineData("035", "35")]
    [InlineData("35 1", "35-1")]
    [InlineData("35-1", "35.1")]
    [InlineData("-", "0")]
    [InlineData("9", "a")]
    [InlineData("99999999999999999999999999999", "100000000000000000000000000000")]
    [InlineData("0000000000000000000000000000001", "2")]
    public void First_comes_before_second(string first, string second)
    {
        Assert.True(Compare(first, second) < 0, $"{first} < {second}");
        Assert.True(Compare(second, first) > 0, $"{second} > {first}");
    }

    [Fact]
    public void Equal_values_are_equal()
    {
        Assert.Equal(0, Compare("35A", "35A"));
        Assert.Equal(0, Compare("", ""));
    }

    [Fact]
    public void Sorts_a_list_in_natural_order()
    {
        string[] values = ["A1", "135A", "35.1", "35a", "35B", "35-1", "035", "35", "35 1", "31982", "130593", "1A"];
        var sorted = values.Order(NaturalArticleNumberComparer.Instance).ToArray();
        Assert.Equal(["1A", "035", "35", "35 1", "35-1", "35.1", "35a", "35B", "135A", "31982", "130593", "A1"], sorted);
    }
}
