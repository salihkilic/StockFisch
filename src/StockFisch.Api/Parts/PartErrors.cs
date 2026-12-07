using System.Text.Json.Serialization;

namespace StockFisch.Api.Parts;

/// <summary>The article number and name of a part already in the catalogue.</summary>
public record ExistingPart(string ArticleNumber, string Name);

/// <summary>One reason a part was refused.</summary>
public record PartError(
    string Code,
    string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ExistingPart? ExistingPart = null)
{
    /// <summary>The place of this error in the fixed order of errors.</summary>
    [JsonIgnore]
    public int Order => PartErrors.OrderOf(Code);
}

/// <summary>The codes and messages for refusing a part, in their fixed order.</summary>
public static class PartErrors
{
    public const string ArticleNumberTaken = "articleNumberTaken";
    public const string ArticleNumberRequired = "articleNumberRequired";
    public const string ArticleNumberTooLong = "articleNumberTooLong";
    public const string NameRequired = "nameRequired";
    public const string NameTooLong = "nameTooLong";
    public const string PhotoType = "photoType";
    public const string PhotoTooLarge = "photoTooLarge";

    /// <summary>The part to edit or delete no longer exists; never combined with other errors, so outside the fixed order.</summary>
    public const string PartGone = "partGone";

    private static readonly string[] FixedOrder =
    [
        ArticleNumberTaken,
        ArticleNumberRequired,
        ArticleNumberTooLong,
        NameRequired,
        NameTooLong,
        PhotoType,
        PhotoTooLarge,
    ];

    public static int OrderOf(string code)
    {
        var index = Array.IndexOf(FixedOrder, code);
        return index < 0 ? FixedOrder.Length : index;
    }

    /// <summary>The errors sorted into the fixed order.</summary>
    public static List<PartError> InOrder(IEnumerable<PartError> errors) =>
        errors.OrderBy(e => e.Order).ToList();

    public static PartError Taken(string savedArticleNumber, string savedName) =>
        new(ArticleNumberTaken,
            $"Article number \"{savedArticleNumber}\" is already in the catalogue: {savedName}.",
            new ExistingPart(savedArticleNumber, savedName));

    public static PartError ArticleNumberRequiredError() => new(ArticleNumberRequired, "Article number is required.");
    public static PartError ArticleNumberTooLongError() => new(ArticleNumberTooLong, "Article number has at most 20 characters.");
    public static PartError NameRequiredError() => new(NameRequired, "Name is required.");
    public static PartError NameTooLongError() => new(NameTooLong, "Name has at most 100 characters.");
    public static PartError PhotoTypeError() => new(PhotoType, "Only JPEG, PNG and WebP photos are accepted.");
    public static PartError PhotoTooLargeError() => new(PhotoTooLarge, "A photo may be at most 10 MB.");
    public static PartError PartGoneError() => new(PartGone, "This part no longer exists.");
}
