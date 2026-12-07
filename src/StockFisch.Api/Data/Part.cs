namespace StockFisch.Api.Data;

/// <summary>A fischertechnik part in the catalogue.</summary>
public class Part
{
    public int Id { get; set; }

    /// <summary>The article number as saved (tidied, letter case kept).</summary>
    public string ArticleNumber { get; set; } = "";

    /// <summary>The article number upper-cased with ToUpperInvariant; unique in the catalogue.</summary>
    public string ArticleNumberKey { get; set; } = "";

    public string Name { get; set; } = "";

    // The photo fields are either all set or all null.
    public byte[]? Photo { get; set; }
    public string? PhotoContentType { get; set; }
    public int? PhotoWidth { get; set; }
    public int? PhotoHeight { get; set; }
    public byte[]? Thumbnail { get; set; }

    /// <summary>Goes up by one whenever the photo is replaced or removed, so a browser never shows a stale photo.</summary>
    public int PhotoVersion { get; set; }
}
