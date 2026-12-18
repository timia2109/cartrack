namespace CarTrack.Domain.Catalog;

public sealed class CatalogIdentity
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public required string ExternalIdentityId { get; init; }
    public required string Kind { get; set; }
    public long ExternalMakeId { get; init; }
    public Guid ManufacturerId { get; init; }
    public long ExternalVehicleTypeId { get; init; }
    public Guid VehicleTypeId { get; init; }
    public required string Name { get; set; }
    public string? ExternalParentId { get; set; }
    public Guid? ParentId { get; set; }
    public string? BodyStyle { get; set; }
    public string? AppearanceRevision { get; set; }
    public string? Names { get; set; }
    public string? Codes { get; set; }
    public string? Specification { get; set; }
    public string? ExteriorDifferences { get; set; }
    public string? Years { get; set; }
    public string? Markets { get; set; }
    public string? YearBasis { get; set; }
    public string? MarketBasis { get; set; }
    public string? EvidenceIds { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogIdentityLink
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public required string ExternalIdentityId { get; init; }
    public Guid IdentityId { get; init; }
    public long Year { get; init; }
    public long ExternalModelId { get; init; }
    public long ExternalVehicleTypeId { get; init; }
    public long ExternalMakeId { get; init; }
    public Guid ModelYearId { get; init; }
    public required string Relation { get; init; }
    public string? EvidenceIds { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogIdentityAlias
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public long ExternalAliasId { get; init; }
    public required string Text { get; set; }
    public required string ExternalIdentityId { get; set; }
    public Guid IdentityId { get; set; }
    public required string Kind { get; set; }
    public string? Years { get; set; }
    public string? Markets { get; set; }
    public string? YearBasis { get; set; }
    public string? MarketBasis { get; set; }
    public string? EvidenceIds { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogMakeAlias
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public long ExternalAliasId { get; init; }
    public required string Text { get; set; }
    public long ExternalMakeId { get; set; }
    public Guid ManufacturerId { get; set; }
    public string? Years { get; set; }
    public string? Markets { get; set; }
    public string? YearBasis { get; set; }
    public string? MarketBasis { get; set; }
    public string? EvidenceIds { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogVisualCompatibility
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public required string ExternalRuleId { get; init; }
    public required string ExternalRequestedIdentityId { get; set; }
    public Guid RequestedIdentityId { get; set; }
    public required string ExternalAssetIdentityId { get; set; }
    public Guid AssetIdentityId { get; set; }
    public required string Decision { get; set; }
    public required string Rationale { get; set; }
    public required string ReviewedBy { get; set; }
    public required string ReviewedAt { get; set; }
    public required string Revision { get; set; }
    public string? Years { get; set; }
    public string? Markets { get; set; }
    public string? YearBasis { get; set; }
    public string? MarketBasis { get; set; }
    public string? EvidenceIds { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogEvidence
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public required string ExternalEvidenceId { get; init; }
    public required string ExternalSourceId { get; set; }
    public Guid? SourceId { get; set; }
    public required string Url { get; set; }
    public required string RetrievedAt { get; set; }
    public required string Note { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;

    public bool HasSourceMetadata => SourceId.HasValue;
}
