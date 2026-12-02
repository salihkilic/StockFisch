# StockFisch

A parts inventory for fischertechnik: which parts you have, how many, and which sorting box they are in.

## Layout

- `src/StockFisch.AppHost` — the Aspire AppHost: describes the application (API, front end, PostgreSQL) for running it locally and for publishing it as a Compose project.
- `src/StockFisch.Api` — ASP.NET Core API on .NET 10, EF Core with PostgreSQL. Serves the built front end in the published application.
- `src/StockFisch.ServiceDefaults` — health checks (`/health`, `/alive`, in every environment) and telemetry.
- `src/frontend` — Vue 3 + TypeScript, Vite, Vitest.
- `tests/StockFisch.Api.Tests` — xUnit.

## Commands

From the repository root:

- `dotnet tool restore`, then `dotnet aspire run` — runs everything. Needs Docker for PostgreSQL, unless a database is handed in with `ConnectionStrings__stockfisch`.
- `dotnet build StockFisch.slnx`, `dotnet test StockFisch.slnx`

From `src/frontend`:

- `npm ci`, `npm run build` (type-check and build), `npx vitest run`, `npm run lint`
