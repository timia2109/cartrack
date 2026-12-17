namespace CarTrack.Application.Catalog;

public interface ICatalogCoreStaging
{
    // The catalog persistence operation owns the import lease and database transaction.
    Task StageAsync(CatalogCoreSnapshot snapshot, CancellationToken cancellationToken);
}
