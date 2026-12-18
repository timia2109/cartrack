using CarTrack.Application.Catalog;
using CarTrack.Domain.Catalog;
using CarTrack.VehicleCatalog;
using Microsoft.Extensions.Options;

namespace CarTrack.Api.Catalog;

public sealed class CatalogSyncBackgroundService(IServiceScopeFactory scopeFactory, CatalogSyncCoordinator coordinator,
    IOptions<CatalogSyncOptions> syncOptions, CatalogSyncSchedule schedule, TimeProvider timeProvider,
    ILogger<CatalogSyncBackgroundService> logger) : BackgroundService
{
    private CatalogSyncOptions Options => syncOptions.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        DateTimeOffset? localRetryAt = null;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                if (coordinator.TryTakeManual(out var request))
                {
                    var result = await ExecuteJobAsync(CatalogSyncTrigger.Manual, request, stoppingToken);
                    localRetryAt = result.RetryIsLocal ? result.NextCheckAt : null;
                    continue;
                }

                if (!Options.Enabled)
                {
                    await coordinator.WaitAsync(Timeout.InfiniteTimeSpan, stoppingToken);
                    continue;
                }

                var now = timeProvider.GetUtcNow();
                DateTimeOffset next;
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var store = scope.ServiceProvider.GetRequiredService<ICatalogSyncStateStore>();
                    var state = await store.ReadAsync(Options.ProviderKey, stoppingToken);
                    next = state?.NextCheckAt ?? now;
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning("Catalog scheduler could not read import state ({FailureType}).", exception.GetType().Name);
                    next = now + Options.LockRetryDelay;
                }

                now = timeProvider.GetUtcNow();
                if (localRetryAt is { } retry && retry > next)
                    next = retry;

                if (next <= now)
                {
                    if (coordinator.TryBeginScheduled())
                    {
                        var result = await ExecuteJobAsync(CatalogSyncTrigger.Scheduled, null, stoppingToken);
                        localRetryAt = result.RetryIsLocal ? result.NextCheckAt : null;
                    }
                    continue;
                }

                // Periodically reread persistent state even when a configured interval exceeds a normal timer delay.
                var delay = next - now;
                await coordinator.WaitAsync(delay > TimeSpan.FromDays(1) ? TimeSpan.FromDays(1) : delay, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
        finally
        {
            coordinator.Stop();
        }
    }

    private async Task<CatalogJobResult> ExecuteJobAsync(CatalogSyncTrigger trigger, TaskCompletionSource<CatalogJobAdmission>? request,
        CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var job = scope.ServiceProvider.GetRequiredService<CatalogImportJob>();
            return await job.RunAsync(trigger, admission => { request?.TrySetResult(admission); }, stoppingToken);
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            logger.LogWarning("Catalog scheduler could not complete its import job ({FailureType}).", exception.GetType().Name);
            return new CatalogJobResult(CatalogJobOutcome.Failed, schedule.AfterFailure(CatalogSyncScheduleState.Initial).NextCheckAt,
                RetryIsLocal: true);
        }
        catch (Exception) when (stoppingToken.IsCancellationRequested)
        {
            return new CatalogJobResult(CatalogJobOutcome.Cancelled, null);
        }
        finally
        {
            request?.TrySetResult(CatalogJobAdmission.Unavailable);
            coordinator.Complete();
        }
    }
}
