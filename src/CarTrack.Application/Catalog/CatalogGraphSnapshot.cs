namespace CarTrack.Application.Catalog;

public sealed record CatalogModelYearMarketRow(long Year, long ModelId, long VehicleTypeId, string Market);

public sealed record CatalogReviewedMakeRow(long MakeId, long YearFrom, long YearTo, string ReviewedAt);

public sealed record CatalogMarketLineRow(long MakeId, long Line, string ModelName);

public sealed record CatalogMarketOfferRow(string OfferId, long MakeId, long YearFrom, long YearTo,
    string? Markets, string? ModelNames);

// Optional structured fields retain the distinction between absent columns, empty cells and JSON values.
public sealed record CatalogIdentityConditions(string? Years, string? Markets, string? YearBasis,
    string? MarketBasis, string? EvidenceIds);

public sealed record CatalogIdentityRow(string IdentityId, string Kind, long MakeId, long VehicleTypeId, string Name,
    string? ParentId, string? BodyStyle, string? AppearanceRevision, string? Names, string? Codes,
    string? Specification, string? ExteriorDifferences, CatalogIdentityConditions Conditions);

public sealed record CatalogIdentityLinkRow(string IdentityId, long Year, long ModelId, long VehicleTypeId,
    long MakeId, string Relation, string? EvidenceIds);

public sealed record CatalogIdentityAliasRow(long AliasId, string Text, string IdentityId, string Kind,
    CatalogIdentityConditions Conditions);

public sealed record CatalogMakeAliasRow(long AliasId, string Text, long MakeId, CatalogIdentityConditions Conditions);

public sealed record CatalogVisualCompatibilityRow(string RuleId, string RequestedIdentityId, string AssetIdentityId,
    string Decision, string Rationale, string ReviewedBy, string ReviewedAt, string Revision, CatalogIdentityConditions Conditions);

public sealed record CatalogEvidenceRow(string EvidenceId, string SourceId, string Url, string RetrievedAt, string Note);

public sealed record CatalogGraphSnapshot(
    CatalogCoreSnapshot Core,
    IEnumerable<CatalogModelYearMarketRow> ModelYearMarkets,
    IEnumerable<CatalogReviewedMakeRow> ReviewedMakes,
    IEnumerable<CatalogMarketLineRow> MarketLines,
    IEnumerable<CatalogMarketOfferRow> MarketOffers,
    IEnumerable<CatalogIdentityRow> Identities,
    IEnumerable<CatalogIdentityLinkRow> IdentityLinks,
    IEnumerable<CatalogIdentityAliasRow> IdentityAliases,
    IEnumerable<CatalogMakeAliasRow> MakeAliases,
    IEnumerable<CatalogVisualCompatibilityRow> VisualCompatibility,
    IEnumerable<CatalogEvidenceRow> Evidence);
