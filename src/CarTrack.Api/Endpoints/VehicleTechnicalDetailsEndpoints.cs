using CarTrack.Api.Documentation;
using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.Vehicles;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class VehicleTechnicalDetailsEndpoints
{
    public static void MapVehicleTechnicalDetailsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/vehicles/{id:guid}/technical-details").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        group.MapGet("", GetAsync).WithVersionContract().Produces<TechnicalResponse>().Produces(404);
        group.MapPost("", CreateAsync).WithVersionContract().Produces<TechnicalResponse>(201).ProducesProblem(409).Produces(404);
        group.MapPut("", UpdateAsync).WithVersionContract(requiresMatch: true).Produces<TechnicalResponse>().ProducesProblem(409).Produces(404);
    }

    private static async Task<IResult> GetAsync(Guid id, HttpContext context, VehicleTechnicalDetailsService service, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var details = await service.FindAsync(userId, id, cancellationToken);
        return details is null ? Results.NotFound() : Response(context, details, false);
    }

    private static Task<IResult> CreateAsync(Guid id, TechnicalInput input, HttpContext context, VehicleTechnicalDetailsService service,
        CancellationToken cancellationToken) => WriteAsync(id, input, context, service, null, cancellationToken);

    private static Task<IResult> UpdateAsync(Guid id, TechnicalInput input, HttpContext context, VehicleTechnicalDetailsService service,
        CancellationToken cancellationToken)
    {
        if (ReadVersion(context, "technical_details_version_required", "invalid_technical_details_version", out var version) is { } invalid)
            return Task.FromResult(invalid);
        return WriteAsync(id, input, context, service, version, cancellationToken);
    }

    private static async Task<IResult> WriteAsync(Guid id, TechnicalInput input, HttpContext context, VehicleTechnicalDetailsService service,
        Guid? version, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        try
        {
            var details = await service.WriteAsync(userId, id, version, input.ToProfile(), cancellationToken);
            return details is null ? Results.NotFound() : Response(context, details, version is null);
        }
        catch (TechnicalDetailsConflictException conflict)
        {
            return Problem(409, conflict.Code);
        }
        catch (ArgumentException)
        {
            return Problem(400, "invalid_technical_details");
        }
    }

    private static IResult Response(HttpContext context, VehicleTechnicalDetails details, bool created)
    {
        SetVersionHeaders(context, details.Version);
        var response = new TechnicalResponse(details.VehicleId, details.Version, details.GetProfile());
        return created ? Results.Created($"/api/v1/vehicles/{details.VehicleId}/technical-details", response) : Results.Ok(response);
    }

    private sealed record TechnicalResponse(Guid VehicleId, Guid Version, TechnicalProfile Profile);

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record TechnicalInput
    {
        public decimal? DisplacementCc { get; init; }
        public decimal? PowerKw { get; init; }
        public PowertrainType? PowertrainType { get; init; }
        public string? OtherPowertrainDescription { get; init; }
        public IReadOnlyList<EnergySource> EnergySources { get; init; } = [];
        public string? OtherEnergySourceDescription { get; init; }
        public TransmissionType? Transmission { get; init; }
        public string? OtherTransmissionDescription { get; init; }
        public VehicleDriveType? DriveType { get; init; }
        public string? OtherDriveDescription { get; init; }
        public string? EngineCode { get; init; }
        public int? Cylinders { get; init; }
        public decimal? TorqueNm { get; init; }
        public int? GearCount { get; init; }
        public decimal? BatteryCapacityKWh { get; init; }
        public decimal? ElectricRangeKm { get; init; }
        public decimal? ChargingPowerKw { get; init; }
        public decimal? TopSpeedKmh { get; init; }
        public decimal? Acceleration0To100KmhSeconds { get; init; }
        public decimal? LengthMm { get; init; }
        public decimal? WidthMm { get; init; }
        public decimal? HeightMm { get; init; }
        public decimal? WheelbaseMm { get; init; }
        public decimal? CurbWeightKg { get; init; }
        public decimal? GrossVehicleWeightRatingKg { get; init; }
        public string? BodyStyle { get; init; }
        public int? DoorCount { get; init; }
        public int? SeatCount { get; init; }

        public TechnicalProfile ToProfile() => new()
        {
            DisplacementCc = DisplacementCc,
            PowerKw = PowerKw,
            PowertrainType = PowertrainType,
            OtherPowertrainDescription = OtherPowertrainDescription,
            EnergySources = EnergySources,
            OtherEnergySourceDescription = OtherEnergySourceDescription,
            Transmission = Transmission,
            OtherTransmissionDescription = OtherTransmissionDescription,
            DriveType = DriveType,
            OtherDriveDescription = OtherDriveDescription,
            EngineCode = EngineCode,
            Cylinders = Cylinders,
            TorqueNm = TorqueNm,
            GearCount = GearCount,
            BatteryCapacityKWh = BatteryCapacityKWh,
            ElectricRangeKm = ElectricRangeKm,
            ChargingPowerKw = ChargingPowerKw,
            TopSpeedKmh = TopSpeedKmh,
            Acceleration0To100KmhSeconds = Acceleration0To100KmhSeconds,
            LengthMm = LengthMm,
            WidthMm = WidthMm,
            HeightMm = HeightMm,
            WheelbaseMm = WheelbaseMm,
            CurbWeightKg = CurbWeightKg,
            GrossVehicleWeightRatingKg = GrossVehicleWeightRatingKg,
            BodyStyle = BodyStyle,
            DoorCount = DoorCount,
            SeatCount = SeatCount,
        };
    }
}
