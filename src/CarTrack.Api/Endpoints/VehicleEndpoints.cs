using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Application.Authentication;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.History;
using CarTrack.Domain.Vehicles;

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

    private static async Task<IResult> GetVehiclesAsync(HttpContext context, VehicleService vehicles, int? page, int? limit,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var pageNumber = page ?? 1;
        var pageSize = limit ?? 25;
        if (pageNumber < 1 || pageSize is < 1 or > 100 || (long)(pageNumber - 1) * pageSize > int.MaxValue)
            return Problem(400, "invalid_pagination");
        var result = await vehicles.ReadActiveAsync(userId, (pageNumber - 1) * pageSize, pageSize, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new
        {
            Page = pageNumber, Limit = pageSize, result.Total,
            Vehicles = result.Vehicles.Select(vehicle => new
            {
                vehicle.Id, vehicle.Version, vehicle.ManufacturerName, vehicle.ModelName, vehicle.VehicleType,
                vehicle.Nickname, vehicle.ModelYear, vehicle.BuildYear, vehicle.UpdatedAt,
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
        SetVehicleHeaders(context, vehicle);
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
        var header = context.Request.Headers.IfMatch;
        if (header.Count == 0)
            return Task.FromResult(Problem(428, "vehicle_version_required"));
        var value = header.Count == 1 ? header[0] : null;
        if (value is not { Length: 38 } || value[0] != '"' || value[^1] != '"' || !Guid.TryParseExact(value[1..^1], "D", out var version))
            return Task.FromResult(Problem(400, "invalid_vehicle_version"));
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
            SetVehicleHeaders(context, result.Vehicle);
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

    private static Guid? GetUserId(HttpContext context) => context.Items[CarTrackCookieEvents.SessionAccessKey] is SessionAccess { User: { } user }
        ? user.Id : null;

    private static void SetVehicleHeaders(HttpContext context, Vehicle vehicle)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.ETag = $"\"{vehicle.Version:D}\"";
    }

    private static object Detail(Vehicle vehicle, IReadOnlyList<string> warnings) => new
    {
        vehicle.Id, vehicle.Version, vehicle.CreatedAt, vehicle.UpdatedAt, vehicle.ManufacturerName, vehicle.ModelName,
        vehicle.CatalogModelId, vehicle.CatalogGenerationId, vehicle.CatalogFaceliftId, vehicle.CatalogModelYearId,
        vehicle.VehicleType, vehicle.GenerationName, vehicle.FaceliftName, vehicle.SeriesCode, vehicle.ModelYear, vehicle.BuildYear,
        FirstRegistration = vehicle.FirstRegistration is { } date ? new DateInput(date.Year, date.Month, date.Day) : null,
        vehicle.Color, vehicle.Trim, vehicle.Vin, vehicle.Hsn, vehicle.Tsn, vehicle.Nickname, vehicle.Notes, Warnings = warnings,
    };

    private static IResult Problem(int status, string code) => Results.Problem(statusCode: status,
        extensions: new Dictionary<string, object?> { ["code"] = code });

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record DateInput(int Year, int? Month, int? Day)
    {
        public HistoricalDate ToHistoricalDate() => new(Year, Month, Day);
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record VehicleInput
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
        public DateInput? FirstRegistration { get; init; }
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
