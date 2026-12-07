using System.Text;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;
using Npgsql;
using StockFisch.Api.Data;

namespace StockFisch.Api.Parts;

/// <summary>The size of a part's kept photo, as displayed, and its version, which changes whenever the photo is replaced or removed.</summary>
public record PhotoSize(int Width, int Height, int Version);

/// <summary>A part as the API returns it.</summary>
public record PartResponse(int Id, string ArticleNumber, string Name, PhotoSize? Photo);

/// <summary>The body of a refusal.</summary>
public record ErrorsResponse(IReadOnlyList<PartError> Errors);

public static class PartsEndpoints
{
    /// <summary>How many characters of the article number and the name are read; the rest is discarded.</summary>
    public const int MaxFieldChars = 65_536;

    public static IEndpointRouteBuilder MapPartsEndpoints(this IEndpointRouteBuilder app)
    {
        var parts = app.MapGroup("/api/parts");

        parts.MapPost("", AddPart).DisableAntiforgery();
        parts.MapGet("", ListParts);
        parts.MapGet("/{id:int}/photo", GetPhoto);
        parts.MapGet("/{id:int}/thumbnail", GetThumbnail);

        // Unknown API addresses are not answered with the front end.
        app.Map("/api/{**rest}", () => Results.NotFound());

        return app;
    }

    private sealed class Upload
    {
        public string? ArticleNumber;
        public bool ArticleNumberCut;
        public string? Name;
        public bool NameCut;
        public byte[]? Photo;
        public bool PhotoOverLimit;
        public bool PhotoSent;
    }

    private static async Task<IResult> AddPart(HttpContext context, StockFischDb db, CancellationToken cancellationToken)
    {
        // No body is refused for its size: a photo of any size is answered with its errors.
        var sizeFeature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (sizeFeature is { IsReadOnly: false }) sizeFeature.MaxRequestBodySize = null;

        var upload = await ReadUpload(context.Request, cancellationToken);
        if (upload is null)
        {
            return Results.BadRequest(new ErrorsResponse([PartErrors.ArticleNumberRequiredError(), PartErrors.NameRequiredError()]));
        }

        var errors = new List<PartError>();

        var articleNumber = upload.ArticleNumberCut ? upload.ArticleNumber! : PartText.Normalize(upload.ArticleNumber);
        var articleNumberError = upload.ArticleNumberCut ? PartErrors.ArticleNumberTooLongError() : PartText.CheckArticleNumber(articleNumber);
        if (articleNumberError is not null) errors.Add(articleNumberError);

        var name = upload.NameCut ? upload.Name! : PartText.Normalize(upload.Name);
        var nameError = upload.NameCut ? PartErrors.NameTooLongError() : PartText.CheckName(name);
        if (nameError is not null) errors.Add(nameError);

        var articleNumberKey = articleNumber.ToUpperInvariant();
        if (articleNumber.Length > 0)
        {
            var existing = await FindByKey(db, articleNumberKey, cancellationToken);
            if (existing is not null) errors.Add(existing);
        }

        KeptPhoto? photo = null;
        if (upload.PhotoSent)
        {
            var result = PhotoProcessor.Process(upload.Photo!, upload.PhotoOverLimit);
            upload.Photo = null;
            errors.AddRange(result.Errors);
            photo = result.Photo;
        }

        if (errors.Count > 0) return Refuse(errors);

        var part = new Part
        {
            ArticleNumber = articleNumber,
            ArticleNumberKey = articleNumberKey,
            Name = name,
            Photo = photo?.Bytes,
            PhotoContentType = photo?.ContentType,
            PhotoWidth = photo?.Width,
            PhotoHeight = photo?.Height,
            Thumbnail = photo?.Thumbnail,
        };
        db.Parts.Add(part);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another request saved the same article number in the meantime.
            db.ChangeTracker.Clear();
            var existing = await FindByKey(db, articleNumberKey, cancellationToken);
            if (existing is null) throw;
            return Refuse([existing]);
        }

        return Results.Created($"/api/parts/{part.Id}", ToResponse(part));
    }

    private static IResult Refuse(List<PartError> errors)
    {
        var ordered = PartErrors.InOrder(errors);
        var body = new ErrorsResponse(ordered);
        return ordered[0].Code == PartErrors.ArticleNumberTaken ? Results.Conflict(body) : Results.BadRequest(body);
    }

    private static async Task<PartError?> FindByKey(StockFischDb db, string key, CancellationToken cancellationToken)
    {
        var existing = await db.Parts
            .Where(p => p.ArticleNumberKey == key)
            .Select(p => new { p.ArticleNumber, p.Name })
            .FirstOrDefaultAsync(cancellationToken);
        return existing is null ? null : PartErrors.Taken(existing.ArticleNumber, existing.Name);
    }

    /// <summary>
    /// Reads the multipart body section by section, holding at most the first bytes of the photo and the first
    /// characters of each text field. Returns null when the body is not multipart/form-data or is broken.
    /// </summary>
    private static async Task<Upload?> ReadUpload(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var contentType)
            || !contentType.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }
        var boundary = HeaderUtilities.RemoveQuotes(contentType.Boundary).Value;
        if (string.IsNullOrWhiteSpace(boundary)) return null;

        var upload = new Upload();
        var seen = new HashSet<string>();
        try
        {
            var reader = new MultipartReader(boundary, request.Body);
            while (await reader.ReadNextSectionAsync(cancellationToken) is { } section)
            {
                var disposition = section.GetContentDispositionHeader();
                var fieldName = disposition is null ? null : HeaderUtilities.RemoveQuotes(disposition.Name).Value;

                // Only the first section of each field counts; anything else is read and discarded.
                if (fieldName is null || !seen.Add(fieldName))
                {
                    await Discard(section.Body, cancellationToken);
                    continue;
                }

                switch (fieldName)
                {
                    case "articleNumber":
                        (upload.ArticleNumber, upload.ArticleNumberCut) = await ReadText(section.Body, cancellationToken);
                        break;
                    case "name":
                        (upload.Name, upload.NameCut) = await ReadText(section.Body, cancellationToken);
                        break;
                    case "photo":
                        var (bytes, total) = await ReadHead(section.Body, PhotoProcessor.BytesToHold, cancellationToken);
                        var fileName = disposition!.FileName.HasValue ? HeaderUtilities.RemoveQuotes(disposition.FileName).Value : null;
                        var fileNameStar = disposition.FileNameStar.HasValue ? disposition.FileNameStar.Value : null;
                        // An empty file input: no file chosen.
                        if (total == 0 && string.IsNullOrEmpty(fileName) && string.IsNullOrEmpty(fileNameStar)) break;
                        upload.PhotoSent = true;
                        upload.Photo = bytes;
                        upload.PhotoOverLimit = total > PhotoProcessor.MaxUploadBytes;
                        break;
                    default:
                        await Discard(section.Body, cancellationToken);
                        break;
                }
            }
        }
        catch (Exception e) when (e is IOException or InvalidDataException or FormatException)
        {
            return null;
        }
        return upload;
    }

    /// <summary>Reads at most <see cref="MaxFieldChars"/> characters; the rest is discarded and the text marked as cut.</summary>
    private static async Task<(string Text, bool Cut)> ReadText(Stream body, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
        var buffer = new char[MaxFieldChars + 1];
        var count = 0;
        while (count < buffer.Length)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(count), cancellationToken);
            if (read == 0) break;
            count += read;
        }
        if (count <= MaxFieldChars) return (new string(buffer, 0, count), false);

        await Discard(body, cancellationToken);
        return (new string(buffer, 0, MaxFieldChars), true);
    }

    /// <summary>Holds at most the first <paramref name="limit"/> bytes, and counts all bytes to the end.</summary>
    private static async Task<(byte[] Bytes, long Total)> ReadHead(Stream body, int limit, CancellationToken cancellationToken)
    {
        using var held = new MemoryStream();
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await body.ReadAsync(buffer, cancellationToken)) > 0)
        {
            var keep = (int)Math.Min(read, Math.Max(0, limit - held.Length));
            if (keep > 0) held.Write(buffer, 0, keep);
            total += read;
        }
        return (held.ToArray(), total);
    }

    private static async Task Discard(Stream body, CancellationToken cancellationToken)
    {
        var buffer = new byte[81920];
        while (await body.ReadAsync(buffer, cancellationToken) > 0) { }
    }

    private static async Task<IResult> ListParts(StockFischDb db, CancellationToken cancellationToken)
    {
        var parts = await db.Parts
            .AsNoTracking()
            .Select(p => new { p.Id, p.ArticleNumber, p.Name, p.PhotoWidth, p.PhotoHeight, p.PhotoVersion })
            .ToListAsync(cancellationToken);

        return Results.Ok(parts
            .OrderBy(p => p.ArticleNumber, NaturalArticleNumberComparer.Instance)
            .Select(p => ToResponse(p.Id, p.ArticleNumber, p.Name, p.PhotoWidth, p.PhotoHeight, p.PhotoVersion))
            .ToList());
    }

    /// <summary>Photos are served with no-cache: the browser asks again each time, so a replaced photo never shows stale.</summary>
    private static void NoCache(HttpContext context) =>
        context.Response.Headers.CacheControl = "no-cache";

    private static async Task<IResult> GetPhoto(int id, HttpContext context, StockFischDb db, CancellationToken cancellationToken)
    {
        NoCache(context);
        var photo = await db.Parts
            .Where(p => p.Id == id && p.Photo != null)
            .Select(p => new { p.Photo, p.PhotoContentType })
            .FirstOrDefaultAsync(cancellationToken);
        return photo is null ? Results.NotFound() : Results.File(photo.Photo!, photo.PhotoContentType);
    }

    private static async Task<IResult> GetThumbnail(int id, HttpContext context, StockFischDb db, CancellationToken cancellationToken)
    {
        NoCache(context);
        var thumbnail = await db.Parts
            .Where(p => p.Id == id && p.Thumbnail != null)
            .Select(p => p.Thumbnail)
            .FirstOrDefaultAsync(cancellationToken);
        return thumbnail is null ? Results.NotFound() : Results.File(thumbnail, "image/png");
    }

    private static PartResponse ToResponse(Part part) =>
        ToResponse(part.Id, part.ArticleNumber, part.Name, part.PhotoWidth, part.PhotoHeight, part.PhotoVersion);

    private static PartResponse ToResponse(int id, string articleNumber, string name, int? width, int? height, int version) =>
        new(id, articleNumber, name, width is { } w && height is { } h ? new PhotoSize(w, h, version) : null);
}
