using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace StockFisch.Api.Data;

/// <summary>Lets 'dotnet ef migrations add' build the model without a database.</summary>
public class DesignTimeDbFactory : IDesignTimeDbContextFactory<StockFischDb>
{
    public StockFischDb CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<StockFischDb>()
            .UseNpgsql("Host=localhost;Database=design_time")
            .Options;
        return new StockFischDb(options);
    }
}
