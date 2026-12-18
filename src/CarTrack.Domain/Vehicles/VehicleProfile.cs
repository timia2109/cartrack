using CarTrack.Domain.History;

namespace CarTrack.Domain.Vehicles;

public sealed record VehicleProfile
{
    public required string ManufacturerName { get; init; }
    public required string ModelName { get; init; }
    public Guid? CatalogModelId { get; init; }
    public Guid? CatalogGenerationId { get; init; }
    public Guid? CatalogFaceliftId { get; init; }
    public Guid? CatalogModelYearId { get; init; }
    public string? VehicleType { get; init; }
    public string? GenerationName { get; init; }
    public string? FaceliftName { get; init; }
    public string? SeriesCode { get; init; }
    public int? ModelYear { get; init; }
    public int? BuildYear { get; init; }
    public HistoricalDate? FirstRegistration { get; init; }
    public string? Color { get; init; }
    public string? Trim { get; init; }
    public string? Vin { get; init; }
    public string? Hsn { get; init; }
    public string? Tsn { get; init; }
    public string? Nickname { get; init; }
    public string? Notes { get; init; }
}
