using CarTrack.VehicleCatalog;

namespace CarTrack.Api.Catalog;

public sealed class CatalogSyncCoordinator : IDisposable
{
    private readonly object gate = new();
    private readonly SemaphoreSlim signal = new(0, 1);
    private TaskCompletionSource<CatalogJobAdmission>? pending;
    private bool active;
    private bool stopped;

    public Task<CatalogJobAdmission>? TryRequest()
    {
        lock (gate)
        {
            if (stopped)
                return Task.FromResult(CatalogJobAdmission.Unavailable);
            if (active || pending is not null)
                return null;

            pending = new TaskCompletionSource<CatalogJobAdmission>(TaskCreationOptions.RunContinuationsAsynchronously);
            signal.Release();
            return pending.Task;
        }
    }

    internal bool TryTakeManual(out TaskCompletionSource<CatalogJobAdmission>? request)
    {
        lock (gate)
        {
            request = pending;
            if (request is null || active || stopped)
                return false;

            pending = null;
            active = true;
            signal.Wait(0);
            return true;
        }
    }

    internal bool TryBeginScheduled()
    {
        lock (gate)
        {
            if (active || pending is not null || stopped)
                return false;
            active = true;
            return true;
        }
    }

    internal void Complete()
    {
        lock (gate)
            active = false;
    }

    internal Task<bool> WaitAsync(TimeSpan delay, CancellationToken cancellationToken) => signal.WaitAsync(delay, cancellationToken);

    internal void Stop()
    {
        lock (gate)
        {
            stopped = true;
            pending?.TrySetResult(CatalogJobAdmission.Unavailable);
            pending = null;
        }
    }

    public void Dispose()
    {
        Stop();
        signal.Dispose();
    }
}
