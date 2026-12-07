using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockFisch.Api.Data;

namespace StockFisch.Api.Tests;

/// <summary>
/// The application running against the database in ConnectionStrings__stockfisch, with its migrations applied.
/// </summary>
public sealed class PartsApiFixture : WebApplicationFactory<Program>
{
    /// <summary>Empties the counts, places and parts tables.</summary>
    public async Task ResetAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<StockFischDb>();
        await db.PartCounts.ExecuteDeleteAsync();
        await db.Places.ExecuteDeleteAsync();
        await db.Parts.ExecuteDeleteAsync();
    }

    /// <summary>The part as stored, photo bytes included; null when there is none with this id.</summary>
    public async Task<Part?> FindPartAsync(int id)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<StockFischDb>().Parts.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<int> CountPartsAsync()
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<StockFischDb>().Parts.CountAsync();
    }
}

[CollectionDefinition(Name)]
public sealed class PartsApiCollection : ICollectionFixture<PartsApiFixture>
{
    public const string Name = "Parts API";
}
