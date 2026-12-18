namespace CarTrack.Application.Catalog;

public interface ICatalogStaging
{
    // The catalog persistence operation owns the import lease and database transaction.
    Task StageCoreAsync(CatalogCoreSnapshot snapshot, CancellationToken cancellationToken);
    Task StageMarketsAsync(CatalogGraphSnapshot snapshot, CancellationToken cancellationToken);
    Task StageIdentitiesAsync(CatalogGraphSnapshot snapshot, CancellationToken cancellationToken);
}
