using System.Text.Json;

namespace CarTrack.Application.Catalog;

public interface ICatalogModelReader
{
    Task<CatalogModelDetails?> ReadAsync(Guid modelId, CancellationToken cancellationToken);
}

public sealed record CatalogModelSummary(Guid Id, Guid ManufacturerId, string Manufacturer, Guid VehicleTypeId,
    string VehicleType, string Name, bool IsActive);

public sealed record CatalogSourceReference(Guid Id, string ExternalId, string Name, string Url, string License,
    string? LicenseUrl, bool IsActive);

public sealed record CatalogModelYearSourceReference(CatalogSourceReference Source, bool IsActive);

public sealed record CatalogModelYearOption(Guid Id, long Year, bool IsActive, IReadOnlyList<CatalogModelYearSourceReference> Sources);

public sealed record CatalogIdentityModelYearLink(Guid ModelYearId, long Year, string Relation, bool IsActive,
    IReadOnlyList<string> EvidenceIds);

public sealed record CatalogIdentityOption(Guid Id, string Kind, string Name, Guid? ParentId, bool IsActive, bool IsAvailableForSelection,
    string? AppearanceRevision, string? BodyStyle, JsonElement? Codes, JsonElement? Years, string? YearBasis,
    JsonElement? Markets, string? MarketBasis, IReadOnlyList<string> EvidenceIds, IReadOnlyList<CatalogIdentityModelYearLink> ModelYearLinks);

public sealed record CatalogEvidenceReference(Guid Id, string ExternalId, string ExternalSourceId, string Url,
    string RetrievedAt, string Note, bool IsActive, bool HasSourceMetadata, CatalogSourceReference? Source);

public sealed record CatalogModelDetails(CatalogModelSummary Model, IReadOnlyList<CatalogModelYearOption> ModelYears,
    IReadOnlyList<CatalogIdentityOption> Identities, IReadOnlyList<CatalogEvidenceReference> Evidence);
