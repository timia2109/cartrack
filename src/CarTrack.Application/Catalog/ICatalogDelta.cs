namespace CarTrack.Application.Catalog;

public interface ICatalogDelta
{
    // Called after staging, within the same import lease and transaction.
    Task<CatalogDeltaResult> ApplyAsync(string provider, decimal retirementLimitPercent, CancellationToken cancellationToken);
    Task<CatalogDeltaResult> ApplyCoreAsync(string provider, decimal retirementLimitPercent, CancellationToken cancellationToken);
}

public sealed record CatalogChangeCounts(long Inserted, long Updated, long Retired, long Reactivated, long Unchanged);

public sealed record CatalogDeltaResult(IReadOnlyDictionary<string, CatalogChangeCounts> Resources);

public sealed class CatalogIdentityConflictException(string resourceName)
    : Exception("A catalog external identity conflicts with the last known catalog.")
{
    public string ResourceName { get; } = resourceName;
}
