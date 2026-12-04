using System.Globalization;

namespace StockFisch.Api.Parts;

/// <summary>The rules for the one-line text fields of a part: tidying, required and length.</summary>
public static class PartText
{
    public const int ArticleNumberMaxLength = 20;
    public const int NameMaxLength = 100;

    /// <summary>
    /// Tidies a one-line field: null becomes empty, each line break (CRLF counts as one) becomes one space,
    /// then U+0020 spaces at both ends are removed.
    /// </summary>
    public static string Normalize(string? value)
    {
        if (value is null) return "";
        return value
            .Replace("\r\n", " ")
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim(' ');
    }

    /// <summary>The number of characters as a person sees them (an emoji counts as one).</summary>
    public static int Length(string value) => new StringInfo(value).LengthInTextElements;

    /// <summary>The error for an already normalized article number, or null when it is fine.</summary>
    public static PartError? CheckArticleNumber(string normalized) =>
        normalized.Length == 0 ? PartErrors.ArticleNumberRequiredError()
        : Length(normalized) > ArticleNumberMaxLength ? PartErrors.ArticleNumberTooLongError()
        : null;

    /// <summary>The error for an already normalized name, or null when it is fine.</summary>
    public static PartError? CheckName(string normalized) =>
        normalized.Length == 0 ? PartErrors.NameRequiredError()
        : Length(normalized) > NameMaxLength ? PartErrors.NameTooLongError()
        : null;
}
