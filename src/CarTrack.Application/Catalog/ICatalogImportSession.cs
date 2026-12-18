namespace CarTrack.Application.Catalog;

public interface ICatalogImportSession : IAsyncDisposable
{
    Task<bool> TryAcquireAsync(CancellationToken cancellationToken);
    Task<bool> TryEnterDatabasePhaseAsync(CancellationToken cancellationToken);
    Task ExitDatabasePhaseAsync();
    void EnsureDatabasePhase();
    Task<ICatalogImportTransaction> BeginTransactionAsync(CancellationToken cancellationToken);
    void ClearTrackedState();
}

public interface ICatalogImportTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
