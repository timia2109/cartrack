using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Api.History;
using CarTrack.Application.Vehicles;
using CarTrack.Application.Images;
using CarTrack.Domain.Vehicles;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class VehicleEndpoints
{
    public static void MapVehicleEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var vehicles = endpoints.MapGroup("/api/v1/vehicles").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        vehicles.MapGet("", GetVehiclesAsync);
        vehicles.MapGet("/{id:guid}", GetVehicleAsync);
        vehicles.MapPost("", CreateVehicleAsync);
        vehicles.MapPut("/{id:guid}", UpdateVehicleAsync);
    }

    private static async Task<IResult> GetVehiclesAsync(HttpContext context, VehicleService vehicles, IMainVehicleImages images, int? page, int? limit,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var pageNumber = page ?? 1;
        var pageSize = limit ?? 25;
        if (!IsValidPagination(pageNumber, pageSize))
            return Problem(400, "invalid_pagination");
        var result = await vehicles.ReadActiveAsync(userId, (pageNumber - 1) * pageSize, pageSize, cancellationToken);
        var mainImages = await images.ReadAsync(userId, result.Vehicles.Select(vehicle => vehicle.Id).ToArray(), cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new
        {
            Page = pageNumber, Limit = pageSize, result.Total,
            Vehicles = result.Vehicles.Select(vehicle => new
            {
                vehicle.Id, vehicle.Version, vehicle.ManufacturerName, vehicle.ModelName, vehicle.VehicleType,
                vehicle.Nickname, vehicle.ModelYear, vehicle.BuildYear, vehicle.UpdatedAt,
                Plate = result.Plates.GetValueOrDefault(vehicle.Id),
                MainImageId = mainImages.TryGetValue(vehicle.Id, out var imageId) ? (Guid?)imageId : null,
            }),
        });
    }

    private static async Task<IResult> GetVehicleAsync(Guid id, HttpContext context, VehicleService vehicles, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var vehicle = await vehicles.FindActiveAsync(userId, id, cancellationToken);
        if (vehicle is null)
            return Results.NotFound();
        SetVersionHeaders(context, vehicle.Version);
        return Results.Ok(Detail(vehicle, []));
    }

    private static Task<IResult> CreateVehicleAsync(VehicleInput input, HttpContext context, VehicleService vehicles,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Task.FromResult(Results.Unauthorized());
        return WriteAsync(context, async () => await vehicles.CreateAsync(userId, input.ToProfile(), input.ConfirmHistoricalVin, cancellationToken),
            created: true);
    }

    private static Task<IResult> UpdateVehicleAsync(Guid id, VehicleInput input, HttpContext context, VehicleService vehicles,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Task.FromResult(Results.Unauthorized());
        if (ReadVersion(context, "vehicle_version_required", "invalid_vehicle_version", out var version) is { } invalid)
            return Task.FromResult(invalid);
        return WriteAsync(context, () => vehicles.UpdateAsync(userId, id, version, input.ToProfile(), input.ConfirmHistoricalVin, cancellationToken),
            created: false);
    }

    private static async Task<IResult> WriteAsync(HttpContext context, Func<Task<VehicleWriteResult?>> write, bool created)
    {
        try
        {
            var result = await write();
            if (result is null)
                return Results.NotFound();
            SetVersionHeaders(context, result.Vehicle.Version);
            var response = Detail(result.Vehicle, result.Warnings);
            return created ? Results.Created($"/api/v1/vehicles/{result.Vehicle.Id}", response) : Results.Ok(response);
        }
        catch (DuplicateVehicleVinException duplicate)
        {
            return Results.Problem(statusCode: 409, extensions: new Dictionary<string, object?>
            {
                ["code"] = "duplicate_vin", ["existingVehicleId"] = duplicate.ExistingVehicleId,
            });
        }
        catch (VehicleVersionConflictException)
        {
            return Problem(409, "vehicle_version_conflict");
        }
        catch (HistoricalVinConfirmationRequiredException)
        {
            return Problem(400, "historical_vin_confirmation_required");
        }
        catch (VehicleValidationException invalid)
        {
            return Problem(400, invalid.Code);
        }
        catch (ArgumentException)
        {
            return Problem(400, "invalid_vehicle");
        }
    }

    private static object Detail(Vehicle vehicle, IReadOnlyList<string> warnings) => new
    {
        vehicle.Id, vehicle.Version, vehicle.CreatedAt, vehicle.UpdatedAt, vehicle.ManufacturerName, vehicle.ModelName,
        vehicle.CatalogModelId, vehicle.CatalogGenerationId, vehicle.CatalogFaceliftId, vehicle.CatalogModelYearId,
        vehicle.VehicleType, vehicle.GenerationName, vehicle.FaceliftName, vehicle.SeriesCode, vehicle.ModelYear, vehicle.BuildYear,
        FirstRegistration = HistoricalDateInput.From(vehicle.FirstRegistration),
        vehicle.Color, vehicle.Trim, vehicle.Vin, vehicle.Hsn, vehicle.Tsn, vehicle.Nickname, vehicle.Notes, Warnings = warnings,
    };

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record VehicleInput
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
        public HistoricalDateInput? FirstRegistration { get; init; }
        public string? Color { get; init; }
        public string? Trim { get; init; }
        public string? Vin { get; init; }
        public string? Hsn { get; init; }
        public string? Tsn { get; init; }
        public string? Nickname { get; init; }
        public string? Notes { get; init; }
        public bool ConfirmHistoricalVin { get; init; }

        public VehicleProfile ToProfile() => new()
        {
            ManufacturerName = ManufacturerName, ModelName = ModelName, CatalogModelId = CatalogModelId,
            CatalogGenerationId = CatalogGenerationId, CatalogFaceliftId = CatalogFaceliftId, CatalogModelYearId = CatalogModelYearId,
            VehicleType = VehicleType, GenerationName = GenerationName, FaceliftName = FaceliftName, SeriesCode = SeriesCode,
            ModelYear = ModelYear, BuildYear = BuildYear, FirstRegistration = FirstRegistration?.ToHistoricalDate(),
            Color = Color, Trim = Trim, Vin = Vin, Hsn = Hsn, Tsn = Tsn, Nickname = Nickname, Notes = Notes,
        };
    }
}
