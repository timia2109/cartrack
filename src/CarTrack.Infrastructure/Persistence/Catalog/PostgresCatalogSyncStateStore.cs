using CarTrack.Application.Catalog;
using CarTrack.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Catalog;

public sealed class PostgresCatalogSyncStateStore(CarTrackDbContext db, CatalogImportLease lease) : ICatalogSyncStateStore
{
    public Task<CatalogProviderState?> ReadAsync(string provider, CancellationToken cancellationToken) => db.CatalogProviderStates.AsNoTracking()
        .SingleOrDefaultAsync(row => row.Provider == provider, cancellationToken);

    public async Task<CatalogProviderState> GetOrCreateForImportAsync(string provider, CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        var state = db.CatalogProviderStates.Local.SingleOrDefault(row => row.Provider == provider)
            ?? await db.CatalogProviderStates.SingleOrDefaultAsync(row => row.Provider == provider, cancellationToken);
        if (state is null)
        {
            state = new CatalogProviderState(provider);
            db.CatalogProviderStates.Add(state);
        }
        return state;
    }

    public void AddRun(CatalogSyncRun run)
    {
        lease.EnsureDatabasePhase();
        db.CatalogSyncRuns.Add(run);
    }

    public Task<CatalogSyncRun?> GetRunForImportAsync(Guid id, CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        return db.CatalogSyncRuns.SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
    }

    public async Task MarkInterruptedRunsAsync(string provider, DateTimeOffset now, CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        var unfinished = await db.CatalogSyncRuns.Where(row => row.Provider == provider && row.Status == CatalogSyncRunStatus.Running)
            .ToListAsync(cancellationToken);
        foreach (var run in unfinished)
            run.MarkInterrupted(now < run.StartedAt ? run.StartedAt : now);
    }

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CatalogRunPage> GetRunsAsync(string provider, int offset, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        var query = db.CatalogSyncRuns.AsNoTracking().Where(row => row.Provider == provider);
        var total = await query.LongCountAsync(cancellationToken);
        var runs = await query.OrderByDescending(row => row.StartedAt).ThenByDescending(row => row.Id)
            .Skip(offset).Take(limit).ToArrayAsync(cancellationToken);
        return new CatalogRunPage(runs, total);
    }
}
