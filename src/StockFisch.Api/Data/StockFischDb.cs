using Microsoft.EntityFrameworkCore;

namespace StockFisch.Api.Data;

public class StockFischDb(DbContextOptions<StockFischDb> options) : DbContext(options)
{
}
