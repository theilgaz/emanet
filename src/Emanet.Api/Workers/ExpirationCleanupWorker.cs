using Emanet.Core.Configuration;
using Emanet.Core.Data;
using Emanet.Core.Storage;
using Microsoft.Extensions.Options;

namespace Emanet.Api.Workers;

public sealed class ExpirationCleanupWorker(
    IOptions<EmanetOptions> options,
    IMetadataRepository repo,
    IFileStore store,
    ILogger<ExpirationCleanupWorker> logger) : BackgroundService
{
    private const int BatchSize = 200;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = options.Value.Expiration.CleanupInterval;
        if (interval <= TimeSpan.Zero) interval = TimeSpan.FromMinutes(15);

        // Initial delay so the host can finish startup before the first sweep.
        try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(interval);
        do
        {
            try { await SweepAsync(stoppingToken); }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                logger.LogError(ex, "Expiration cleanup sweep failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SweepAsync(CancellationToken ct)
    {
        var removed = 0;
        while (true)
        {
            var expired = await repo.ListExpiredAsync(DateTimeOffset.UtcNow, BatchSize, ct);
            if (expired.Count == 0) break;

            foreach (var id in expired)
            {
                if (await repo.DeleteAsync(id, ct))
                {
                    await store.DeleteAsync(id, ct);
                    removed++;
                }
            }

            if (expired.Count < BatchSize) break;
        }
        if (removed > 0) logger.LogInformation("Cleanup removed {Count} expired pastes", removed);
    }
}
