using Microsoft.EntityFrameworkCore;
using StockFisch.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var connectionString = builder.Configuration.GetConnectionString("stockfisch")
    ?? throw new InvalidOperationException("Connection string 'stockfisch' is missing.");
builder.Services.AddDbContext<StockFischDb>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks().AddDbContextCheck<StockFischDb>("database");

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapDefaultEndpoints();

// The built front end is placed in wwwroot when the application is published (see the AppHost).
app.UseFileServer();
app.MapFallbackToFile("index.html");

app.Run();

public partial class Program;
