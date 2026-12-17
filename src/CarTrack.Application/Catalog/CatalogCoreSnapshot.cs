namespace CarTrack.Application.Catalog;

// Transient provider records for staging. The IDs are external source keys.
public sealed record CatalogSourceRow(string SourceId, string Name, string Url, string License,
    string? LicenseUrl, string Region, string Description, string RetrievedAt, string? YearBasis,
    long YearFrom, long YearTo, string? Markets);

public sealed record CatalogVehicleTypeRow(long VehicleTypeId, string Name);

public sealed record CatalogManufacturerRow(long MakeId, string Name);

public sealed record CatalogModelRow(long ModelId, long VehicleTypeId, long MakeId, string MakeName,
    string Name, long FirstYear, long LastYear, long YearCount);

public sealed record CatalogModelYearRow(long Year, long ModelId, long VehicleTypeId, long MakeId);

public sealed record CatalogModelYearSourceRow(long Year, long ModelId, long VehicleTypeId, string SourceId);

public sealed record CatalogCoreSnapshot(
    IEnumerable<CatalogSourceRow> Sources,
    IEnumerable<CatalogVehicleTypeRow> VehicleTypes,
    IEnumerable<CatalogManufacturerRow> Manufacturers,
    IEnumerable<CatalogModelRow> Models,
    IEnumerable<CatalogModelYearRow> ModelYears,
    IEnumerable<CatalogModelYearSourceRow> ModelYearSources);
