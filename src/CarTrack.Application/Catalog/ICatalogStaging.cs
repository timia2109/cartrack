namespace CarTrack.Application.Catalog;

public interface ICatalogStaging
{
    // The catalog persistence operation owns the import lease and database transaction.
    Task<CatalogStagingResult> StageAsync(CatalogGraphSnapshot snapshot, CancellationToken cancellationToken);
    Task StageCoreAsync(CatalogCoreSnapshot snapshot, CancellationToken cancellationToken);
    Task StageMarketsAsync(CatalogGraphSnapshot snapshot, CancellationToken cancellationToken);
    Task StageIdentitiesAsync(CatalogGraphSnapshot snapshot, CancellationToken cancellationToken);
    Task<long> StageEvidenceAsync(CatalogGraphSnapshot snapshot, CancellationToken cancellationToken);
}

public sealed record CatalogStagingResult(long MissingEvidenceSources);
