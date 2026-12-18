namespace CarTrack.Application.Catalog;

public sealed record CatalogSearchQuery(string? Text, Guid? ManufacturerId, Guid? ModelId, int? ModelYear, int Page, int Limit);

public sealed record CatalogSearchPage(IReadOnlyList<CatalogModelSummary> Models, long Total);

public interface ICatalogSearch
{
    Task<CatalogSearchPage> SearchAsync(string provider, IReadOnlyCollection<Guid> allowedVehicleTypeIds,
        CatalogSearchQuery query, CancellationToken cancellationToken);
}
