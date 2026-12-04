using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace StockFisch.Api.Tests;

public class HealthTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Alive_answers_without_a_database()
    {
        var client = factory
            .WithWebHostBuilder(b => b
                .UseSetting("ConnectionStrings:stockfisch", "Host=localhost;Database=unused")
                .UseSetting("Database:MigrateOnStartup", "false"))
            .CreateClient();

        var response = await client.GetAsync("/alive");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
