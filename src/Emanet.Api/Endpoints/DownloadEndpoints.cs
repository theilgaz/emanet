using Emanet.Core.Data;
using Emanet.Core.Storage;

namespace Emanet.Api.Endpoints;

public static class DownloadEndpoints
{
    public static RouteGroupBuilder MapDownloadEndpoints(this RouteGroupBuilder group)
    {
        group.MapGet("/{id}", HandleDownload);
        group.MapGet("/{id}/raw", HandleRaw);
        return group;
    }

    private static async Task<IResult> HandleDownload(
        string id,
        IMetadataRepository repo,
        IFileStore store,
        CancellationToken ct)
    {
        var metadata = await repo.GetAsync(id, ct);
        if (metadata is null) return Results.NotFound();
        if (metadata.ExpiresAt is { } e && e <= DateTimeOffset.UtcNow) return Results.NotFound();

        var stream = await store.OpenReadAsync(id, ct);
        if (stream is null) return Results.NotFound();

        return Results.Stream(stream, metadata.ContentType, metadata.OriginalName);
    }

    private static async Task<IResult> HandleRaw(
        string id,
        IMetadataRepository repo,
        IFileStore store,
        CancellationToken ct)
    {
        var metadata = await repo.GetAsync(id, ct);
        if (metadata is null) return Results.NotFound();
        if (metadata.ExpiresAt is { } e && e <= DateTimeOffset.UtcNow) return Results.NotFound();

        var stream = await store.OpenReadAsync(id, ct);
        if (stream is null) return Results.NotFound();

        return Results.Stream(stream, "text/plain; charset=utf-8");
    }
}
