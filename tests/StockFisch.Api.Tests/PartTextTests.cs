using StockFisch.Api.Parts;

namespace StockFisch.Api.Tests;

public class PartTextTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("Bolt\r\n", "Bolt")]
    [InlineData("Bolt\n", "Bolt")]
    [InlineData("Bolt\r", "Bolt")]
    [InlineData("a\r\nb", "a b")]
    [InlineData("a\rb", "a b")]
    [InlineData("a\nb", "a b")]
    [InlineData("a\n\rb", "a  b")]
    [InlineData("  35a  ", "35a")]
    [InlineData(" 35a \n", "35a")]
    [InlineData(" \n \r\n ", "")]
    [InlineData("\tBolt\t", "\tBolt\t")]
    public void Normalize_turns_line_breaks_into_spaces_then_trims_spaces(string? input, string expected)
    {
        Assert.Equal(expected, PartText.Normalize(input));
    }

    [Fact]
    public void Length_counts_an_emoji_as_one()
    {
        Assert.Equal(1, PartText.Length("😀"));
        Assert.Equal(1, PartText.Length("👨‍👩‍👧‍👦"));
        Assert.Equal(1, PartText.Length("👍🏽"));
        Assert.Equal(3, PartText.Length("a😀b"));
    }

    [Fact]
    public void Article_number_of_20_characters_is_accepted_and_21_is_too_long()
    {
        Assert.Null(PartText.CheckArticleNumber(string.Concat(Enumerable.Repeat("👨‍👩‍👧‍👦", 20))));
        Assert.Null(PartText.CheckArticleNumber(new string('1', 20)));
        Assert.Equal(PartErrors.ArticleNumberTooLong, PartText.CheckArticleNumber(string.Concat(Enumerable.Repeat("😀", 21)))?.Code);
        Assert.Equal(PartErrors.ArticleNumberTooLong, PartText.CheckArticleNumber(new string('1', 21))?.Code);
    }

    [Fact]
    public void Name_of_100_characters_is_accepted_and_101_is_too_long()
    {
        Assert.Null(PartText.CheckName(string.Concat(Enumerable.Repeat("😀", 100))));
        Assert.Equal(PartErrors.NameTooLong, PartText.CheckName(string.Concat(Enumerable.Repeat("😀", 101)))?.Code);
        Assert.Equal(PartErrors.NameTooLong, PartText.CheckName(new string('x', 101))?.Code);
    }

    [Fact]
    public void Empty_fields_are_required()
    {
        Assert.Equal(PartErrors.ArticleNumberRequired, PartText.CheckArticleNumber(PartText.Normalize(" \r\n "))?.Code);
        Assert.Equal(PartErrors.NameRequired, PartText.CheckName(PartText.Normalize(null))?.Code);
    }

    [Fact]
    public void Errors_have_their_messages_and_fixed_order()
    {
        var errors = PartErrors.InOrder([
            PartErrors.PhotoTooLargeError(),
            PartErrors.NameRequiredError(),
            PartErrors.PhotoTypeError(),
            PartErrors.ArticleNumberTooLongError(),
            PartErrors.Taken("35A", "Bolt"),
        ]);

        Assert.Equal(
            ["articleNumberTaken", "articleNumberTooLong", "nameRequired", "photoType", "photoTooLarge"],
            errors.Select(e => e.Code));
        Assert.Equal("Article number \"35A\" is already in the catalogue: Bolt.", errors[0].Message);
        Assert.Equal(new ExistingPart("35A", "Bolt"), errors[0].ExistingPart);
        Assert.Equal("Only JPEG, PNG and WebP photos are accepted.", errors[3].Message);
        Assert.Equal("A photo may be at most 10 MB.", errors[4].Message);
    }
}
