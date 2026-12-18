namespace CarTrack.Domain.Catalog;

public sealed class CatalogModelYearMarket
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public long Year { get; init; }
    public long ExternalModelId { get; init; }
    public long ExternalVehicleTypeId { get; init; }
    public required string Market { get; init; }
    public Guid ModelYearId { get; init; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogReviewedMake
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public long ExternalMakeId { get; init; }
    public Guid ManufacturerId { get; init; }
    public long YearFrom { get; set; }
    public long YearTo { get; set; }
    public required string ReviewedAt { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogMarketLine
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public long ExternalMakeId { get; init; }
    public long Line { get; init; }
    public required string ModelName { get; init; }
    public Guid ManufacturerId { get; init; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogMarketOffer
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public required string ExternalOfferId { get; init; }
    public long ExternalMakeId { get; set; }
    public Guid ManufacturerId { get; set; }
    public long YearFrom { get; set; }
    public long YearTo { get; set; }
    public string? Markets { get; set; }
    public string? ModelNames { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}
