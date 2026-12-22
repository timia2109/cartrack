using CarTrack.Api.Documentation;
using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Api.History;
using CarTrack.Application.Vehicles;
using CarTrack.Application.History;
using CarTrack.Application.Images;
using CarTrack.Application.Sharing;
using CarTrack.Domain.Vehicles;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class VehicleEndpoints
{
    public static void MapVehicleEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var vehicles = endpoints.MapGroup("/api/v1/vehicles").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        vehicles.MapGet("", GetVehiclesAsync).Produces<VehicleListResponse>().ProducesProblem(400);
        vehicles.MapGet("/{id:guid}", GetVehicleAsync).WithVersionContract().Produces<VehicleResponse>().Produces(404);
        vehicles.MapPost("", CreateVehicleAsync).WithVersionContract().Produces<VehicleResponse>(201).ProducesProblem(409);
        vehicles.MapPut("/{id:guid}", UpdateVehicleAsync).WithVersionContract(requiresMatch: true).Produces<VehicleResponse>().Produces(404);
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
        return Results.Ok(new VehicleListResponse(pageNumber, pageSize, result.Total,
            result.Vehicles.Select(vehicle => new VehicleListItem(vehicle.Id, vehicle.Version, vehicle.ManufacturerName,
                vehicle.ModelName, vehicle.VehicleType, vehicle.Nickname, vehicle.ModelYear, vehicle.BuildYear, vehicle.UpdatedAt,
                result.Plates.GetValueOrDefault(vehicle.Id), mainImages.TryGetValue(vehicle.Id, out var imageId) ? imageId : null))));
    }

    private static async Task<IResult> GetVehicleAsync(Guid id, HttpContext context, VehicleService vehicles, ISharedVehicleOwners owners, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var ownership = await owners.ReadAsync(userId, id, cancellationToken);
        var vehicle = await vehicles.FindActiveAsync(userId, id, cancellationToken);
        if (vehicle is null)
            return Results.NotFound();
        SetVersionHeaders(context, vehicle.Version);
        return Results.Ok(Detail(vehicle, [], ownership?.Owners.Count <= 1));
    }

    private static Task<IResult> CreateVehicleAsync(VehicleInput input, HttpContext context, VehicleService vehicles, ISharedVehicleOwners owners,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Task.FromResult(Results.Unauthorized());
        return WriteAsync(context, async () => await vehicles.CreateAsync(userId, input.ToProfile(), input.ConfirmHistoricalVin, cancellationToken),
            created: true, owners, cancellationToken);
    }

    private static Task<IResult> UpdateVehicleAsync(Guid id, VehicleInput input, HttpContext context, VehicleService vehicles, ISharedVehicleOwners owners,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Task.FromResult(Results.Unauthorized());
        if (ReadVersion(context, "vehicle_version_required", "invalid_vehicle_version", out var version) is { } invalid)
            return Task.FromResult(invalid);
        return WriteAsync(context, () => vehicles.UpdateAsync(userId, id, version, input.ToProfile(), input.ConfirmHistoricalVin, cancellationToken),
            created: false, owners, cancellationToken);
    }

    private static async Task<IResult> WriteAsync(HttpContext context, Func<Task<VehicleWriteResult?>> write, bool created,
        ISharedVehicleOwners owners, CancellationToken cancellationToken)
    {
        try
        {
            var result = await write();
            if (result is null)
                return Results.NotFound();
            SetVersionHeaders(context, result.Vehicle.Version);
            var ownership = await owners.ReadAsync(result.Vehicle.UserId, result.Vehicle.Id, cancellationToken);
            var response = Detail(result.Vehicle, result.Warnings, ownership?.Owners.Count <= 1);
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

    private static VehicleResponse Detail(Vehicle vehicle, IReadOnlyList<string> warnings, bool canDelete) => new(
        vehicle.Id, vehicle.Version, vehicle.CreatedAt, vehicle.UpdatedAt, vehicle.ManufacturerName, vehicle.ModelName,
        vehicle.CatalogModelId, vehicle.CatalogGenerationId, vehicle.CatalogFaceliftId, vehicle.CatalogModelYearId,
        vehicle.VehicleType, vehicle.GenerationName, vehicle.FaceliftName, vehicle.SeriesCode, vehicle.ModelYear, vehicle.BuildYear,
        HistoricalDateInput.From(vehicle.FirstRegistration), vehicle.Color, vehicle.Trim, vehicle.Vin, vehicle.Hsn, vehicle.Tsn,
        vehicle.Nickname, vehicle.Notes, warnings, vehicle.IsHistoricalSnapshot, canDelete);

    private sealed record VehicleResponse(Guid Id, Guid Version, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string ManufacturerName,
        string ModelName, Guid? CatalogModelId, Guid? CatalogGenerationId, Guid? CatalogFaceliftId, Guid? CatalogModelYearId,
        string? VehicleType, string? GenerationName, string? FaceliftName, string? SeriesCode, int? ModelYear, int? BuildYear,
        HistoricalDateInput? FirstRegistration, string? Color, string? Trim, string? Vin, string? Hsn, string? Tsn, string? Nickname,
        string? Notes, IReadOnlyList<string> Warnings, bool IsReadOnly, bool CanDelete);
    private sealed record VehicleListItem(Guid Id, Guid Version, string ManufacturerName, string ModelName, string? VehicleType, string? Nickname,
        int? ModelYear, int? BuildYear, DateTimeOffset UpdatedAt, CurrentPlateSummary? Plate, Guid? MainImageId);
    private sealed record VehicleListResponse(int Page, int Limit, long Total, IEnumerable<VehicleListItem> Vehicles);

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
