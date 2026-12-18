using CarTrack.Domain.Catalog;

namespace CarTrack.VehicleCatalog.Providers.MeterApp;

public sealed class MeterAppCatalogSnapshotProvider(MeterAppReleaseClient client, MeterAppSnapshotLoader loader,
    CatalogSyncOptions options) : ICatalogSnapshotProvider
{
    public async Task<CatalogReleaseObservation> CheckLatestAsync(string? etag, CancellationToken cancellationToken)
    {
        var result = await client.CheckLatestAsync(etag, options.MetadataTimeout, cancellationToken);
        return new CatalogReleaseObservation(result.Release?.ToMetadata(), result.ETag);
    }

    public async Task<IPreparedCatalogSnapshot> PrepareAsync(CatalogReleaseMetadata release, CancellationToken cancellationToken) =>
        await loader.PrepareAsync(MeterAppRelease.FromMetadata(release), cancellationToken);
}
