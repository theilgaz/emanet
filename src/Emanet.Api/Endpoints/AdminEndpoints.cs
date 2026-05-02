using Emanet.Api.Middleware;
using Emanet.Core.Configuration;
using Emanet.Core.Data;
using Emanet.Core.Storage;
using Microsoft.Extensions.Options;

namespace Emanet.Api.Endpoints;

public static class AdminEndpoints
{
    public static RouteGroupBuilder MapAdminEndpoints(this RouteGroupBuilder group)
    {
        group.MapDelete("/{id}", HandleDelete);
        group.MapGet("/stats", HandleStats);
        return group;
    }

    private static async Task<IResult> HandleDelete(
        string id,
        HttpContext ctx,
        IOptions<EmanetOptions> options,
        IMetadataRepository repo,
        IFileStore store,
        CancellationToken ct)
    {
        if (ApiKeyAuth.RequireAdmin(ctx, options) is { } unauthorized) return unauthorized;

        var existed = await repo.DeleteAsync(id, ct);
        if (!existed) return Results.NotFound();
        await store.DeleteAsync(id, ct);
        return Results.NoContent();
    }

    private static async Task<IResult> HandleStats(
        HttpContext ctx,
        IOptions<EmanetOptions> options,
        IMetadataRepository repo,
        CancellationToken ct)
    {
        if (ApiKeyAuth.RequireAdmin(ctx, options) is { } unauthorized) return unauthorized;
        return Results.Ok(new { count = await repo.CountAsync(ct) });
    }
}
