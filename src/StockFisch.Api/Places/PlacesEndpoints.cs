using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StockFisch.Api.Data;

namespace StockFisch.Api.Places;

/// <summary>A place as the API returns it; pieces is the sum of its counts over all parts.</summary>
public record PlaceResponse(int Id, string Name, long Pieces);

public static class PlacesEndpoints
{
    public static IEndpointRouteBuilder MapPlacesEndpoints(this IEndpointRouteBuilder app)
    {
        var places = app.MapGroup("/api/places");

        places.MapGet("", ListPlaces);
        places.MapPost("", AddPlace).DisableAntiforgery();
        places.MapPut("/{id:int}", RenamePlace).DisableAntiforgery();
        places.MapDelete("/{id:int}", RemovePlace);

        return app;
    }

    private static async Task<IResult> ListPlaces(StockFischDb db, CancellationToken cancellationToken)
    {
        var places = await db.Places
            .AsNoTracking()
            .Select(p => new PlaceResponse(
                p.Id,
                p.Name,
                db.PartCounts.Where(c => c.PlaceId == p.Id).Sum(c => (long?)c.Count) ?? 0))
            .ToListAsync(cancellationToken);

        return Results.Ok(places
            .OrderBy(p => p.Name, PlaceNameComparer.Instance)
            .ThenBy(p => p.Id)
            .ToList());
    }

    private static async Task<IResult> AddPlace(HttpContext context, StockFischDb db, CancellationToken cancellationToken)
    {
        var typed = await ReadName(context.Request, cancellationToken);
        var (errors, name, key) = await CheckName(db, typed, null, cancellationToken);
        if (errors.Count > 0) return Refuse(errors);

        var place = new Place { Name = name, NameKey = key };
        db.Places.Add(place);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another request saved the same name in the meantime.
            db.ChangeTracker.Clear();
            var existing = await FindByKey(db, key, null, cancellationToken);
            if (existing is null) throw;
            return Refuse([existing]);
        }

        return Results.Created($"/api/places/{place.Id}", new PlaceResponse(place.Id, place.Name, 0));
    }

    private static async Task<IResult> RenamePlace(int id, HttpContext context, StockFischDb db, CancellationToken cancellationToken)
    {
        var typed = await ReadName(context.Request, cancellationToken);

        // A place that no longer exists is reported before, and instead of, any check of the name.
        var place = await db.Places.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (place is null) return Gone();

        var (errors, name, key) = await CheckName(db, typed, id, cancellationToken);
        if (errors.Count > 0) return Refuse(errors);

        place.Name = name;
        place.NameKey = key;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The place was removed in the meantime.
            return Gone();
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            db.ChangeTracker.Clear();
            var existing = await FindByKey(db, key, id, cancellationToken);
            if (existing is null) throw;
            return Refuse([existing]);
        }

        return Results.Ok(new PlaceResponse(place.Id, place.Name, await PiecesIn(db, id, cancellationToken)));
    }

    private static async Task<IResult> RemovePlace(int id, StockFischDb db, CancellationToken cancellationToken)
    {
        try
        {
            // Removes the place only when it holds nothing, in one statement.
            var removed = await db.Places
                .Where(p => p.Id == id && !db.PartCounts.Any(c => c.PlaceId == id))
                .ExecuteDeleteAsync(cancellationToken);
            if (removed == 1) return Results.NoContent();
        }
        catch (Exception e) when (IsForeignKeyViolation(e))
        {
            // A count was added to the place in the meantime: answered below as a place that holds parts.
        }

        var place = await db.Places.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (place is null) return Gone();

        var pieces = await PiecesIn(db, id, cancellationToken);
        return Results.Conflict(new PlaceErrorsResponse([PlaceRules.NotEmptyError(place.Name, pieces)]));
    }

    private static bool IsForeignKeyViolation(Exception e) =>
        e is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation }
        || (e.InnerException is not null && IsForeignKeyViolation(e.InnerException));

    private static Task<long> PiecesIn(StockFischDb db, int placeId, CancellationToken cancellationToken) =>
        db.PartCounts.Where(c => c.PlaceId == placeId).SumAsync(c => (long)c.Count, cancellationToken);

    private static IResult Gone() => Results.NotFound(new PlaceErrorsResponse([PlaceRules.GoneError()]));

    /// <summary>The taken error first; a taken name answers 409, any other refusal 400.</summary>
    private static IResult Refuse(List<PlaceError> errors)
    {
        var ordered = errors.OrderBy(e => e.Code == PlaceRules.PlaceNameTaken ? 0 : 1).ToList();
        var body = new PlaceErrorsResponse(ordered);
        return ordered[0].Code == PlaceRules.PlaceNameTaken ? Results.Conflict(body) : Results.BadRequest(body);
    }

    /// <summary>Tidies and checks a name; the place <paramref name="ownId"/>, when given, never counts as taking it.</summary>
    private static async Task<(List<PlaceError> Errors, string Name, string Key)> CheckName(
        StockFischDb db, string? typed, int? ownId, CancellationToken cancellationToken)
    {
        var errors = new List<PlaceError>();
        var name = PlaceRules.Normalize(typed);
        var key = PlaceRules.Key(name);

        if (name.Length > 0)
        {
            var existing = await FindByKey(db, key, ownId, cancellationToken);
            if (existing is not null) errors.Add(existing);
        }
        var nameError = PlaceRules.CheckName(name);
        if (nameError is not null) errors.Add(nameError);

        return (errors, name, key);
    }

    private static async Task<PlaceError?> FindByKey(StockFischDb db, string key, int? ownId, CancellationToken cancellationToken)
    {
        var existing = await db.Places
            .Where(p => p.NameKey == key && (ownId == null || p.Id != ownId))
            .Select(p => new { p.Id, p.Name })
            .FirstOrDefaultAsync(cancellationToken);
        return existing is null ? null : PlaceRules.TakenError(existing.Id, existing.Name);
    }

    /// <summary>
    /// The name from a JSON body { name }; null when the body is not a JSON object or the name is missing or not a string.
    /// </summary>
    private static async Task<string?> ReadName(HttpRequest request, CancellationToken cancellationToken)
    {
        using var document = await JsonBody.ReadAsync(request, cancellationToken);
        if (document is null) return null;
        var root = document.RootElement;
        return root.ValueKind == JsonValueKind.Object
            && root.TryGetProperty("name", out var name)
            && name.ValueKind == JsonValueKind.String
            ? name.GetString()
            : null;
    }
}

/// <summary>Reads a request body as a JSON document by hand, whatever its content type.</summary>
public static class JsonBody
{
    /// <summary>The parsed body, or null when it is empty or not valid JSON.</summary>
    public static async Task<JsonDocument?> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await JsonDocument.ParseAsync(request.Body, default, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
