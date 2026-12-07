namespace StockFisch.Api.Data;

/// <summary>A place where parts are kept, such as a sorting box.</summary>
public class Place
{
    public int Id { get; set; }

    /// <summary>The name as saved (tidied, letter case kept).</summary>
    public string Name { get; set; } = "";

    /// <summary>The name upper-cased with ToUpperInvariant; unique among places.</summary>
    public string NameKey { get; set; } = "";
}
