using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StockFisch.Api.Data;
using StockFisch.Api.Parts;
using StockFisch.Api.Places;

namespace StockFisch.Api.Counts;

/// <summary>The answer to a successful add: the new count of the part in the place.</summary>
public record AddCountResponse(int PartId, string ArticleNumber, int PlaceId, string PlaceName, int Count);

public static class CountsEndpoints
{
    public static IEndpointRouteBuilder MapCountsEndpoints(this IEndpointRouteBuilder app)
    {
        var counts = app.MapGroup("/api/counts");

        counts.MapPost("", AddToCount).DisableAntiforgery();
        counts.MapPut("/{partId:int}/{placeId:int}", SetCount).DisableAntiforgery();

        return app;
    }

    /// <summary>An id given in the body: missing (null), or given with its value (null when it is no valid id).</summary>
    private readonly record struct GivenId(bool Given, int? Value);

    private static GivenId IdProperty(JsonDocument? document, string name)
    {
        if (document is not { RootElement.ValueKind: JsonValueKind.Object }
            || !document.RootElement.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Number)
        {
            return new GivenId(false, null);
        }
        return new GivenId(true, value.TryGetInt32(out var id) ? id : null);
    }

    private static async Task<IResult> AddToCount(HttpContext context, StockFischDb db, CancellationToken cancellationToken)
    {
        using var document = await JsonBody.ReadAsync(context.Request, cancellationToken);
        var placeId = IdProperty(document, "placeId");
        var partId = IdProperty(document, "partId");
        var added = CountRules.ParseAdd(CountRules.StringProperty(document, "count"));

        var errors = new List<CountError>();

        string? placeName = null;
        if (!placeId.Given) errors.Add(CountRules.PlaceRequiredError());
        else
        {
            placeName = placeId.Value is { } id
                ? await db.Places.Where(p => p.Id == id).Select(p => p.Name).FirstOrDefaultAsync(cancellationToken)
                : null;
            if (placeName is null) errors.Add(CountRules.PlaceGoneError());
        }

        string? articleNumber = null;
        if (!partId.Given) errors.Add(CountRules.PartRequiredError());
        else
        {
            articleNumber = partId.Value is { } id
                ? await db.Parts.Where(p => p.Id == id).Select(p => p.ArticleNumber).FirstOrDefaultAsync(cancellationToken)
                : null;
            if (articleNumber is null) errors.Add(CountRules.PartGoneError());
        }

        if (added is null) errors.Add(CountRules.AddCountInvalidError());

        if (errors.Count > 0) return Refuse(errors);

        int? newCount;
        try
        {
            newCount = await AddInOneStatement(db, partId.Value!.Value, placeId.Value!.Value, added!.Value, cancellationToken);
        }
        catch (Exception e) when (IsForeignKeyViolation(e))
        {
            // The part or the place was deleted in the meantime.
            var gone = new List<CountError>();
            if (!await db.Places.AnyAsync(p => p.Id == placeId.Value, cancellationToken)) gone.Add(CountRules.PlaceGoneError());
            if (!await db.Parts.AnyAsync(p => p.Id == partId.Value, cancellationToken)) gone.Add(CountRules.PartGoneError());
            if (gone.Count == 0) throw;
            return Results.NotFound(new CountErrorsResponse(gone));
        }

        if (newCount is null)
        {
            var current = await db.PartCounts
                .Where(c => c.PartId == partId.Value && c.PlaceId == placeId.Value)
                .Select(c => c.Count)
                .FirstOrDefaultAsync(cancellationToken);
            return Results.Conflict(new CountErrorsResponse([CountRules.OverLimitError(placeName!, current)]));
        }

        return Results.Ok(new AddCountResponse(partId.Value!.Value, articleNumber!, placeId.Value!.Value, placeName!, newCount.Value));
    }

    /// <summary>Adds to the count in one statement; null when the new count would be over the limit (nothing changes then).</summary>
    private static async Task<int?> AddInOneStatement(StockFischDb db, int partId, int placeId, int added, CancellationToken cancellationToken)
    {
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var opened = connection.State != System.Data.ConnectionState.Open;
        if (opened) await connection.OpenAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText =
                """
                INSERT INTO part_counts ("PartId", "PlaceId", "Count") VALUES (@partId, @placeId, @added)
                ON CONFLICT ("PartId", "PlaceId") DO UPDATE SET "Count" = part_counts."Count" + EXCLUDED."Count"
                WHERE part_counts."Count" + EXCLUDED."Count" <= @max
                RETURNING "Count"
                """;
            command.Parameters.AddWithValue("partId", partId);
            command.Parameters.AddWithValue("placeId", placeId);
            command.Parameters.AddWithValue("added", added);
            command.Parameters.AddWithValue("max", CountRules.CountMax);
            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result is int count ? count : null;
        }
        finally
        {
            if (opened) await connection.CloseAsync();
        }
    }

    private static async Task<IResult> SetCount(int partId, int placeId, HttpContext context, StockFischDb db, CancellationToken cancellationToken)
    {
        using var document = await JsonBody.ReadAsync(context.Request, cancellationToken);

        if (!await db.Parts.AnyAsync(p => p.Id == partId, cancellationToken))
            return Results.NotFound(new CountErrorsResponse([CountRules.PartGoneError()]));
        if (!await db.Places.AnyAsync(p => p.Id == placeId, cancellationToken))
            return Results.NotFound(new CountErrorsResponse([CountRules.PlaceGoneError()]));
        var count = CountRules.ParseSet(CountRules.StringProperty(document, "count"));
        if (count is null) return Results.BadRequest(new CountErrorsResponse([CountRules.SetCountInvalidError()]));

        try
        {
            if (count == 0)
            {
                await db.PartCounts.Where(c => c.PartId == partId && c.PlaceId == placeId).ExecuteDeleteAsync(cancellationToken);
            }
            else
            {
                await db.Database.ExecuteSqlAsync(
                    $"""
                    INSERT INTO part_counts ("PartId", "PlaceId", "Count") VALUES ({partId}, {placeId}, {count.Value})
                    ON CONFLICT ("PartId", "PlaceId") DO UPDATE SET "Count" = EXCLUDED."Count"
                    """,
                    cancellationToken);
            }
        }
        catch (Exception e) when (IsForeignKeyViolation(e))
        {
            // The part or the place was deleted in the meantime.
            if (!await db.Parts.AnyAsync(p => p.Id == partId, cancellationToken))
                return Results.NotFound(new CountErrorsResponse([CountRules.PartGoneError()]));
            return Results.NotFound(new CountErrorsResponse([CountRules.PlaceGoneError()]));
        }

        var detail = await PartsEndpoints.LoadDetail(db, partId, cancellationToken);
        return detail is null
            ? Results.NotFound(new CountErrorsResponse([CountRules.PartGoneError()]))
            : Results.Ok(detail);
    }

    private static bool IsForeignKeyViolation(Exception e) =>
        e is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation }
        || (e.InnerException is not null && IsForeignKeyViolation(e.InnerException));

    /// <summary>A refusal of an add: 404 when a given place or part does not exist, else 400.</summary>
    private static IResult Refuse(List<CountError> errors)
    {
        var body = new CountErrorsResponse(errors);
        return errors.Any(e => e.Code is CountRules.PlaceGone or CountRules.PartGone)
            ? Results.NotFound(body)
            : Results.BadRequest(body);
    }
}
