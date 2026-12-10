using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using StockFisch.Api.Parts;

namespace StockFisch.Api.Places;

/// <summary>The id and name of a place already saved.</summary>
public record ExistingPlace(int Id, string Name);

/// <summary>One reason a place was refused.</summary>
public record PlaceError(
    string Code,
    string Message,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ExistingPlace? ExistingPlace = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? Pieces = null);

/// <summary>The body of a refusal of a place.</summary>
public record PlaceErrorsResponse(IReadOnlyList<PlaceError> Errors);

/// <summary>The rules for place names: tidying, checks, error messages and the sort order.</summary>
public static class PlaceRules
{
    public const int NameMaxLength = 100;

    public const string PlaceNameTaken = "placeNameTaken";
    public const string PlaceNameRequired = "placeNameRequired";
    public const string PlaceNameTooLong = "placeNameTooLong";
    public const string PlaceGone = "placeGone";
    public const string PlaceNotEmpty = "placeNotEmpty";

    private static readonly CultureInfo NumberCulture = CultureInfo.GetCultureInfo("en-US");

    /// <summary>A whole number with a comma between thousands, such as 1,230.</summary>
    public static string FormatNumber(long value) => value.ToString("N0", NumberCulture);

    /// <summary>Each line break (CRLF counts as one) becomes one space, then spaces at the ends are removed.</summary>
    public static string Normalize(string? name) => PartText.Normalize(name);

    /// <summary>The key two names are compared by for uniqueness.</summary>
    public static string Key(string normalized) => normalized.ToUpperInvariant();

    /// <summary>The error for an already tidied name, or null when it is fine (taken is checked against the database).</summary>
    public static PlaceError? CheckName(string normalized) =>
        normalized.Length == 0 ? NameRequiredError()
        : PartText.Length(normalized) > NameMaxLength ? NameTooLongError()
        : null;

    public static PlaceError NameRequiredError() => new(PlaceNameRequired, "A place needs a name.");

    public static PlaceError NameTooLongError() => new(PlaceNameTooLong, "A place name has at most 100 characters.");

    public static PlaceError TakenError(int id, string savedName) =>
        new(PlaceNameTaken, $"There is already a place named \"{savedName}\".", new ExistingPlace(id, savedName));

    public static PlaceError GoneError() => new(PlaceGone, "This place no longer exists.");

    public static PlaceError NotEmptyError(string name, long pieces) =>
        new(PlaceNotEmpty, $"\"{name}\" still holds {FormatNumber(pieces)} pieces, so it can't be removed.", Pieces: pieces);
}

/// <summary>
/// The order of place names: accents removed (FormD, non-spacing marks dropped) and lower-cased, compared by code point;
/// ties by the lower-cased name with accents, then by the name as saved. Ties beyond that are broken by id by the caller.
/// </summary>
public sealed class PlaceNameComparer : IComparer<string>
{
    public static readonly PlaceNameComparer Instance = new();

    public static string SortKey(string name)
    {
        var decomposed = name.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(c);
        }
        return builder.ToString().ToLowerInvariant();
    }

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;

        var byKey = CompareCodePoints(SortKey(x), SortKey(y));
        if (byKey != 0) return byKey;
        var byLower = CompareCodePoints(x.ToLowerInvariant(), y.ToLowerInvariant());
        if (byLower != 0) return byLower;
        return CompareCodePoints(x, y);
    }

    /// <summary>Compares two strings character by character by Unicode code point.</summary>
    private static int CompareCodePoints(string a, string b)
    {
        var ea = a.EnumerateRunes();
        var eb = b.EnumerateRunes();
        while (true)
        {
            var hasA = ea.MoveNext();
            var hasB = eb.MoveNext();
            if (!hasA || !hasB) return hasA == hasB ? 0 : hasA ? 1 : -1;
            var diff = ea.Current.Value.CompareTo(eb.Current.Value);
            if (diff != 0) return diff;
        }
    }
}
