namespace CarTrack.Domain.Catalog;

public sealed class CatalogSource
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public required string ExternalId { get; init; }
    public required string Name { get; set; }
    public required string Url { get; set; }
    public required string License { get; set; }
    public string? LicenseUrl { get; set; }
    public required string Region { get; set; }
    public required string Description { get; set; }
    public required string RetrievedAt { get; set; }
    public string? YearBasis { get; set; }
    public long YearFrom { get; set; }
    public long YearTo { get; set; }
    public string? Markets { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogVehicleType
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public long ExternalId { get; init; }
    public required string Name { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogManufacturer
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public long ExternalId { get; init; }
    public required string Name { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogModel
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public long ExternalModelId { get; init; }
    public long ExternalVehicleTypeId { get; init; }
    public long ExternalMakeId { get; set; }
    public Guid ManufacturerId { get; set; }
    public Guid VehicleTypeId { get; init; }
    public required string MakeName { get; set; }
    public required string Name { get; set; }
    public long FirstYear { get; set; }
    public long LastYear { get; set; }
    public long YearCount { get; set; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogModelYear
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public long Year { get; init; }
    public long ExternalModelId { get; init; }
    public long ExternalVehicleTypeId { get; init; }
    public long ExternalMakeId { get; set; }
    public Guid ModelId { get; init; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class CatalogModelYearSource
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public required string Provider { get; init; }
    public long Year { get; init; }
    public long ExternalModelId { get; init; }
    public long ExternalVehicleTypeId { get; init; }
    public required string ExternalSourceId { get; init; }
    public Guid ModelYearId { get; init; }
    public Guid SourceId { get; init; }
    public required string ContentHash { get; set; }
    public bool IsActive { get; set; } = true;
}
