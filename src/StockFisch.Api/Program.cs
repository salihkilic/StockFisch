using Microsoft.EntityFrameworkCore;
using StockFisch.Api.Data;
using StockFisch.Api.Counts;
using StockFisch.Api.Parts;
using StockFisch.Api.Places;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("stockfisch")
    ?? throw new InvalidOperationException("Connection string 'stockfisch' is missing.");
builder.Services.AddDbContext<StockFischDb>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks().AddDbContextCheck<StockFischDb>("database");

var app = builder.Build();

if (app.Configuration.GetValue("Database:MigrateOnStartup", true))
{
    await MigrateDatabaseAsync(app);
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapDefaultEndpoints();
app.MapPlacesEndpoints();
app.MapCountsEndpoints();
app.MapPartsEndpoints();

// The built front end is placed in wwwroot when the application is published (see the AppHost).
app.UseFileServer();
app.MapFallbackToFile("index.html");

app.Run();

// Applies the database migrations, retrying for up to 60 seconds while the database cannot be reached.
static async Task MigrateDatabaseAsync(WebApplication app)
{
    var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("StockFisch.Api.Migrations");
    var deadline = DateTime.UtcNow.AddSeconds(60);
    while (true)
    {
        try
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<StockFischDb>();
            await db.Database.MigrateAsync();
            return;
        }
        catch (Exception e) when (IsUnreachable(e) && DateTime.UtcNow < deadline)
        {
            logger.LogWarning("The database cannot be reached yet ({Message}); retrying.", e.Message);
            await Task.Delay(TimeSpan.FromSeconds(2));
        }
    }
}

static bool IsUnreachable(Exception e) => e switch
{
    Npgsql.NpgsqlException { IsTransient: true } => true,
    Npgsql.PostgresException { SqlState: "57P03" or "3D000" } => true, // starting up, or database not yet created
    System.Net.Sockets.SocketException => true,
    TimeoutException => true,
    _ => e.InnerException is not null && IsUnreachable(e.InnerException),
};

public partial class Program;
