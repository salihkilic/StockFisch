using StockFisch.Api.Places;

namespace StockFisch.Api.Tests;

public class PlaceRulesTests
{
    [Theory]
    [InlineData("Box\n", "Box")]
    [InlineData("Box\r\n", "Box")]
    [InlineData("  Box 3  ", "Box 3")]
    [InlineData("Box\r\n3", "Box 3")]
    [InlineData("Box\n3", "Box 3")]
    [InlineData(null, "")]
    public void Normalize_turns_line_breaks_into_one_space_then_trims(string? input, string expected)
    {
        Assert.Equal(expected, PlaceRules.Normalize(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \r\n ")]
    public void An_empty_name_is_required(string input)
    {
        Assert.Equal(PlaceRules.PlaceNameRequired, PlaceRules.CheckName(PlaceRules.Normalize(input))?.Code);
        Assert.Equal("A place needs a name.", PlaceRules.CheckName("")?.Message);
    }

    [Fact]
    public void A_name_of_100_characters_is_accepted_and_101_is_too_long()
    {
        Assert.Null(PlaceRules.CheckName(new string('a', 100)));
        Assert.Null(PlaceRules.CheckName(string.Concat(Enumerable.Repeat("👨‍👩‍👧‍👦", 100))));
        Assert.Null(PlaceRules.CheckName(new string('a', 99) + "😀"));
        var tooLong = PlaceRules.CheckName(new string('a', 100) + "😀");
        Assert.Equal(PlaceRules.PlaceNameTooLong, tooLong?.Code);
        Assert.Equal("A place name has at most 100 characters.", tooLong?.Message);
    }

    [Fact]
    public void The_not_empty_message_writes_pieces_with_commas()
    {
        Assert.Equal("\"Box 3\" still holds 1,230 pieces, so it can't be removed.", PlaceRules.NotEmptyError("Box 3", 1230).Message);
    }

    [Theory]
    [InlineData("box 2", "Box 3")]
    [InlineData("Oben", "Ölkiste")]
    [InlineData("Ölkiste", "Pappe")]
    [InlineData("Abc", "Äbc")]
    [InlineData("Äbc", "Abd")]
    [InlineData("Box", "box")]
    [InlineData("Box", "Boxes")]
    public void Names_sort_ignoring_case_with_accents_filed_by_their_plain_letter(string first, string second)
    {
        Assert.True(PlaceNameComparer.Instance.Compare(first, second) < 0, $"{first} < {second}");
        Assert.True(PlaceNameComparer.Instance.Compare(second, first) > 0, $"{second} > {first}");
    }

    [Fact]
    public void Sorting_a_list_gives_the_place_order()
    {
        string[] names = ["Pappe", "Ölkiste", "Oben", "Box 3", "box 2", "Abd", "Äbc", "Abc"];
        Assert.Equal(
            ["Abc", "Äbc", "Abd", "box 2", "Box 3", "Oben", "Ölkiste", "Pappe"],
            names.Order(PlaceNameComparer.Instance));
    }
}
