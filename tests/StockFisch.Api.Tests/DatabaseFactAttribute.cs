namespace StockFisch.Api.Tests;

/// <summary>A test that needs PostgreSQL: skipped when ConnectionStrings__stockfisch is not set.</summary>
public sealed class DatabaseFactAttribute : FactAttribute
{
    public const string Variable = "ConnectionStrings__stockfisch";

    public DatabaseFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
        {
            Skip = $"Needs a PostgreSQL database in {Variable}.";
        }
    }
}
