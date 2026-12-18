using CarTrack.Application.Catalog;
using CarTrack.Domain.Catalog;

namespace CarTrack.VehicleCatalog;

public sealed record CatalogReleaseObservation(CatalogReleaseMetadata? Release, string? ETag);

public interface ICatalogSnapshotProvider
{
    Task<CatalogReleaseObservation> CheckLatestAsync(string? etag, CancellationToken cancellationToken);
    Task<IPreparedCatalogSnapshot> PrepareAsync(CatalogReleaseMetadata release, CancellationToken cancellationToken);
}

public interface IPreparedCatalogSnapshot : IDisposable
{
    CatalogReleaseMetadata Metadata { get; }
    string ManifestDigest { get; }
    string ArchiveDigest { get; }
    CatalogGraphSnapshot ReadGraph(CancellationToken cancellationToken);
}

public class CatalogProviderRateLimitException(string message, DateTimeOffset? retryAt) : Exception(message)
{
    public DateTimeOffset? RetryAt { get; } = retryAt;
}
