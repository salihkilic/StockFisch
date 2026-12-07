namespace StockFisch.Api.Data;

/// <summary>How many pieces of one part are in one place. A part not held by a place has no row for it, never a 0.</summary>
public class PartCount
{
    public int PartId { get; set; }
    public int PlaceId { get; set; }

    /// <summary>From 1 to 1,000,000.</summary>
    public int Count { get; set; }
}
