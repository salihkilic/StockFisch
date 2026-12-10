using System.Text.Json;
using System.Text.Json.Serialization;
using StockFisch.Api.Places;

namespace StockFisch.Api.Counts;

/// <summary>One reason an add or a set was refused.</summary>
public record CountError(
    string Code,
    string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Current = null);

/// <summary>The body of a refusal of an add or a set.</summary>
public record CountErrorsResponse(IReadOnlyList<CountError> Errors);

/// <summary>The rules for typed counts: parsing, ranges and error messages.</summary>
public static class CountRules
{
    public const int AddMin = 1;
    public const int AddMax = 100_000;
    public const int SetMin = 0;
    public const int CountMax = 1_000_000;

    public const string PlaceRequired = "placeRequired";
    public const string PartRequired = "partRequired";
    public const string PlaceGone = PlaceRules.PlaceGone;
    public const string PartGone = "partGone";
    public const string AddCountInvalid = "addCountInvalid";
    public const string SetCountInvalid = "setCountInvalid";
    public const string CountOverLimit = "countOverLimit";

    /// <summary>A whole number with a comma between thousands, such as 1,230.</summary>
    public static string FormatNumber(long value) => PlaceRules.FormatNumber(value);

    /// <summary>
    /// The number in a typed count: U+0020 spaces at the ends are removed, then only ASCII digits 0-9 (at least one) are
    /// accepted; leading zeros are allowed. Null when the text is not such a number or is too big for a 64-bit number.
    /// </summary>
    public static long? Parse(string? text)
    {
        if (text is null) return null;
        var trimmed = text.Trim(' ');
        if (trimmed.Length == 0) return null;
        long value = 0;
        foreach (var c in trimmed)
        {
            if (c is < '0' or > '9') return null;
            var digit = c - '0';
            if (value > (long.MaxValue - digit) / 10) return null;
            value = value * 10 + digit;
        }
        return value;
    }

    /// <summary>A count to add, from 1 to 100,000; null when refused.</summary>
    public static int? ParseAdd(string? text) =>
        Parse(text) is { } value && value is >= AddMin and <= AddMax ? (int)value : null;

    /// <summary>A count to set, from 0 to 1,000,000; null when refused.</summary>
    public static int? ParseSet(string? text) =>
        Parse(text) is { } value && value is >= SetMin and <= CountMax ? (int)value : null;

    /// <summary>The string in a JSON property, or null when it is missing or not a string.</summary>
    public static string? StringProperty(JsonDocument? document, string name) =>
        document is { RootElement.ValueKind: JsonValueKind.Object }
        && document.RootElement.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    public static CountError PlaceRequiredError() => new(PlaceRequired, "A place must be picked.");
    public static CountError PartRequiredError() => new(PartRequired, "A part must be picked.");
    public static CountError PlaceGoneError() => new(PlaceGone, "This place no longer exists.");
    public static CountError PartGoneError() => new(PartGone, "This part no longer exists.");
    public static CountError AddCountInvalidError() => new(AddCountInvalid, "Enter a whole number from 1 to 100,000.");
    public static CountError SetCountInvalidError() => new(SetCountInvalid, "Enter a whole number from 0 to 1,000,000.");

    public static CountError OverLimitError(string placeName, int current) =>
        new(CountOverLimit,
            $"A part can have at most 1,000,000 in one place; {placeName} has {FormatNumber(current)} of it now.",
            current);
}
