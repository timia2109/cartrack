using CarTrack.Domain.Catalog;

namespace CarTrack.Application.Catalog;

public interface ICatalogSyncStateStore
{
    Task<CatalogProviderState?> ReadAsync(string provider, CancellationToken cancellationToken);
    Task<CatalogProviderState> GetOrCreateForImportAsync(string provider, CancellationToken cancellationToken);
    Task<CatalogSyncRun?> GetRunForImportAsync(Guid id, CancellationToken cancellationToken);
    void AddRun(CatalogSyncRun run);
    Task MarkInterruptedRunsAsync(string provider, DateTimeOffset now, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
    Task<CatalogRunPage> GetRunsAsync(string provider, int offset, int limit, CancellationToken cancellationToken);
}

public sealed record CatalogRunPage(IReadOnlyList<CatalogSyncRun> Runs, long Total);
