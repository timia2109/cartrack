using CarTrack.Api.History;
using CarTrack.Domain.Images;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Api.Profiles;

internal sealed record PortableProfile(int FormatVersion, PortableVehicle Vehicle, PortableCatalog? Catalog,
    TechnicalProfile? Technical, IReadOnlyList<PortablePlate> Plates, IReadOnlyList<PortableImage> Images);

internal sealed record PortableCatalog(string Provider, long VehicleTypeId, long MakeId, long ModelId, long? Year,
    string? GenerationId, string? FaceliftId);

internal sealed record PortableVehicle(string ManufacturerName, string ModelName, string? VehicleType, string? GenerationName,
    string? FaceliftName, string? SeriesCode, int? ModelYear, int? BuildYear, HistoricalDateInput? FirstRegistration,
    string? Color, string? Trim, string? Vin, string? Hsn, string? Tsn)
{
    public static PortableVehicle From(Vehicle vehicle, bool includeVin) => new(vehicle.ManufacturerName, vehicle.ModelName,
        vehicle.VehicleType, vehicle.GenerationName, vehicle.FaceliftName, vehicle.SeriesCode, vehicle.ModelYear, vehicle.BuildYear,
        HistoricalDateInput.From(vehicle.FirstRegistration), vehicle.Color, vehicle.Trim, includeVin ? vehicle.Vin : null, vehicle.Hsn, vehicle.Tsn);

    public VehicleProfile ToProfile() => new()
    {
        ManufacturerName = ManufacturerName, ModelName = ModelName, VehicleType = VehicleType, GenerationName = GenerationName,
        FaceliftName = FaceliftName, SeriesCode = SeriesCode, ModelYear = ModelYear, BuildYear = BuildYear,
        FirstRegistration = FirstRegistration?.ToHistoricalDate(), Color = Color, Trim = Trim, Vin = Vin, Hsn = Hsn, Tsn = Tsn,
    };
}

internal sealed record PortablePlate(string CountryCode, string DisplayValue, HistoricalDateInput ValidFrom,
    HistoricalDateInput? ValidUntil, bool IsPrimary);
internal sealed record PortableImage(bool IsPrimary, int Width, int Height, WikimediaAttribution? Attribution);
internal sealed record ProfileImportResult(Guid Id);
internal sealed class ProfileArchiveException(string code) : Exception("The portable profile archive could not be processed.")
{
    public string Code { get; } = code;
}
