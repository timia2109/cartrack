using CarTrack.Application.RecycleBin;

namespace CarTrack.Api.RecycleBin;

internal sealed class RecycleCleanupService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider, RecycleBinPolicy policy,
    ILogger<RecycleCleanupService> logger) : BackgroundService
{
    private const int BatchSize = 100;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15), timeProvider);
        do
        {
            try
            {
                var cutoff = timeProvider.GetUtcNow().AddDays(-policy.RetentionDays);
                var removed = await SweepAsync(cutoff, stoppingToken);
                if (removed > 0)
                    logger.LogInformation("Removed {Count} expired recycle bin entries.", removed);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("Recycle bin cleanup failed ({ExceptionType}).", exception.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task<int> SweepAsync(DateTimeOffset cutoff, CancellationToken cancellationToken)
    {
        var total = 0;
        while (true)
        {
            IReadOnlyList<ExpiredRecycleEntry> candidates;
            await using (var scope = scopeFactory.CreateAsyncScope())
                candidates = await scope.ServiceProvider.GetRequiredService<IRecyclePurgeStore>().ReadExpiredAsync(cutoff, BatchSize, cancellationToken);
            var removed = 0;
            foreach (var candidate in candidates)
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    if (await scope.ServiceProvider.GetRequiredService<RecyclePurgeService>().PurgeExpiredAsync(candidate, cutoff, cancellationToken))
                        removed++;
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    logger.LogError("An expired recycle bin entry could not be removed ({ExceptionType}).", exception.GetType().Name);
                }
            }
            total += removed;
            if (candidates.Count < BatchSize || removed == 0)
                return total;
        }
    }
}
