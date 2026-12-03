using Microsoft.Extensions.Configuration;

var builder = DistributedApplication.CreateBuilder(args);

// No Aspire dashboard in published environments: the factory keeps its own record.
builder.AddDockerComposeEnvironment("env").WithDashboard(false);

// When a database is handed in (ConnectionStrings__stockfisch), the application runs against it.
// This is how an agent runs it in a container without Docker. Otherwise PostgreSQL starts as a container.
IResourceBuilder<IResourceWithConnectionString> db =
    builder.ExecutionContext.IsRunMode && builder.Configuration.GetConnectionString("stockfisch") is not null
        ? builder.AddConnectionString("stockfisch")
        // POSTGRES_DB: the published Compose project does not create the database by itself.
        : builder.AddPostgres("postgres").WithEnvironment("POSTGRES_DB", "stockfisch").AddDatabase("stockfisch");

var api = builder.AddDotnetProject("api", "../StockFisch.Api/StockFisch.Api.csproj")
    .WithReference(db)
    .WaitFor(db)
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

var frontend = builder.AddViteApp("frontend", "../frontend")
    .WithReference(api)
    .WaitFor(api);

api.PublishWithContainerFiles(frontend, "wwwroot");

builder.Build().Run();
