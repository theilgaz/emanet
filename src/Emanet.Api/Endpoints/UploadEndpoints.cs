using System.Globalization;
using Emanet.Api.Middleware;
using Emanet.Core.Configuration;
using Emanet.Core.Data;
using Emanet.Core.IdGeneration;
using Emanet.Core.Models;
using Emanet.Core.Storage;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace Emanet.Api.Endpoints;

public static class UploadEndpoints
{
    private const int MaxIdAttempts = 8;
    public const string ExpirationHeader = "X-Expires-In";

    public static RouteGroupBuilder MapUploadEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/", HandleRawUpload).DisableAntiforgery();
        group.MapPost("/api/upload", HandleMultipartUpload).DisableAntiforgery();
        return group;
    }

    private static async Task<IResult> HandleRawUpload(
        HttpContext ctx,
        IOptions<EmanetOptions> options,
        IShortIdGenerator ids,
        IFileStore store,
        IMetadataRepository repo,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        if (ApiKeyAuth.RequireUpload(ctx, options) is { } unauthorized) return unauthorized;

        var maxBytes = options.Value.Storage.MaxFileSizeBytes;
        var feature = ctx.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = maxBytes;

        var contentLength = ctx.Request.ContentLength;
        if (contentLength is > 0 && contentLength > maxBytes)
            return Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "File too large");

        var contentType = string.IsNullOrEmpty(ctx.Request.ContentType)
            ? "application/octet-stream"
            : ctx.Request.ContentType;

        var expiry = ResolveExpiry(ctx, options.Value.Expiration);
        var logger = loggerFactory.CreateLogger("Emanet.Upload");

        var (metadata, error) = await StoreAsync(
            ctx.Request.Body, contentType, originalName: null, maxBytes, expiry, ids, store, repo, logger, ct);
        if (error is not null) return error;

        return Results.Text(BuildUrl(ctx, metadata!.Id) + "\n", "text/plain");
    }

    private static async Task<IResult> HandleMultipartUpload(
        HttpContext ctx,
        IOptions<EmanetOptions> options,
        IShortIdGenerator ids,
        IFileStore store,
        IMetadataRepository repo,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        if (ApiKeyAuth.RequireUpload(ctx, options) is { } unauthorized) return unauthorized;
        if (!ctx.Request.HasFormContentType)
            return Results.Problem(statusCode: StatusCodes.Status415UnsupportedMediaType, title: "Expected multipart/form-data");

        var form = await ctx.Request.ReadFormAsync(ct);
        var file = form.Files.Count > 0 ? form.Files[0] : null;
        if (file is null || file.Length == 0)
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Missing file");

        var maxBytes = options.Value.Storage.MaxFileSizeBytes;
        if (file.Length > maxBytes)
            return Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "File too large");

        var contentType = string.IsNullOrEmpty(file.ContentType) ? "application/octet-stream" : file.ContentType;
        var expiry = ResolveExpiry(ctx, options.Value.Expiration);
        var logger = loggerFactory.CreateLogger("Emanet.Upload");

        await using var stream = file.OpenReadStream();
        var (metadata, error) = await StoreAsync(
            stream, contentType, file.FileName, maxBytes, expiry, ids, store, repo, logger, ct);
        if (error is not null) return error;

        return Results.Text(BuildUrl(ctx, metadata!.Id) + "\n", "text/plain");
    }

    private static async Task<(PasteMetadata? Metadata, IResult? Error)> StoreAsync(
        Stream content,
        string contentType,
        string? originalName,
        long maxBytes,
        TimeSpan? expiry,
        IShortIdGenerator ids,
        IFileStore store,
        IMetadataRepository repo,
        ILogger logger,
        CancellationToken ct)
    {
        // Buffer to a temp file so we know size and can retry id collisions
        // without re-reading the request body.
        var tempPath = Path.GetTempFileName();
        long size;
        try
        {
            await using (var temp = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                size = await CopyWithLimitAsync(content, temp, maxBytes, ct);
            }
            if (size == 0)
                return (null, Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Empty body"));
            if (size < 0)
                return (null, Results.Problem(statusCode: StatusCodes.Status413PayloadTooLarge, title: "File too large"));

            var now = DateTimeOffset.UtcNow;
            for (var attempt = 0; attempt < MaxIdAttempts; attempt++)
            {
                var id = ids.Next();
                var metadata = new PasteMetadata
                {
                    Id = id,
                    OriginalName = originalName,
                    ContentType = contentType,
                    Size = size,
                    CreatedAt = now,
                    ExpiresAt = expiry.HasValue ? now.Add(expiry.Value) : null,
                };

                if (!await repo.InsertAsync(metadata, ct)) continue;

                try
                {
                    await using var src = new FileStream(tempPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
                    await store.WriteAsync(id, src, ct);
                }
                catch
                {
                    await repo.DeleteAsync(id, CancellationToken.None);
                    throw;
                }

                logger.LogInformation("Stored paste {Id} ({Size} bytes, expires {Expires})", id, size, metadata.ExpiresAt);
                return (metadata, null);
            }

            return (null, Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Could not allocate id"));
        }
        finally
        {
            try { File.Delete(tempPath); } catch { /* best effort */ }
        }
    }

    private static async Task<long> CopyWithLimitAsync(Stream source, Stream destination, long limit, CancellationToken ct)
    {
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = await source.ReadAsync(buffer, ct)) > 0)
        {
            total += read;
            if (total > limit) return -1;
            await destination.WriteAsync(buffer.AsMemory(0, read), ct);
        }
        return total;
    }

    private static TimeSpan? ResolveExpiry(HttpContext ctx, ExpirationOptions options)
    {
        var requested = ctx.Request.Headers[ExpirationHeader].ToString();
        if (string.IsNullOrEmpty(requested)) return options.Default;
        if (requested.Equals("never", StringComparison.OrdinalIgnoreCase)) return null;
        if (TimeSpan.TryParse(requested, CultureInfo.InvariantCulture, out var ts))
        {
            if (ts <= TimeSpan.Zero) return options.Default;
            return ts > options.Max ? options.Max : ts;
        }
        return options.Default;
    }

    private static string BuildUrl(HttpContext ctx, string id)
    {
        var req = ctx.Request;
        return $"{req.Scheme}://{req.Host}{req.PathBase}/{id}";
    }
}
