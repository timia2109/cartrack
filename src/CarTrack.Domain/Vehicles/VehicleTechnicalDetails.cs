namespace CarTrack.Domain.Vehicles;

public sealed class VehicleTechnicalDetails
{
    private EnergySource[] energySources = [];
    private VehicleTechnicalDetails() { }

    public Guid VehicleId { get; private set; }
    public Guid UserId { get; private set; }
    public Guid Version { get; private set; }
    public decimal? DisplacementCc { get; private set; }
    public decimal? PowerKw { get; private set; }
    public PowertrainType? PowertrainType { get; private set; }
    public string? OtherPowertrainDescription { get; private set; }
    public IReadOnlyList<EnergySource> EnergySources => Array.AsReadOnly(energySources);
    public string? OtherEnergySourceDescription { get; private set; }
    public TransmissionType? Transmission { get; private set; }
    public string? OtherTransmissionDescription { get; private set; }
    public VehicleDriveType? DriveType { get; private set; }
    public string? OtherDriveDescription { get; private set; }
    public string? EngineCode { get; private set; }
    public int? Cylinders { get; private set; }
    public decimal? TorqueNm { get; private set; }
    public int? GearCount { get; private set; }
    public decimal? BatteryCapacityKWh { get; private set; }
    public decimal? ElectricRangeKm { get; private set; }
    public decimal? ChargingPowerKw { get; private set; }
    public decimal? TopSpeedKmh { get; private set; }
    public decimal? Acceleration0To100KmhSeconds { get; private set; }
    public decimal? LengthMm { get; private set; }
    public decimal? WidthMm { get; private set; }
    public decimal? HeightMm { get; private set; }
    public decimal? WheelbaseMm { get; private set; }
    public decimal? CurbWeightKg { get; private set; }
    public decimal? GrossVehicleWeightRatingKg { get; private set; }
    public string? BodyStyle { get; private set; }
    public int? DoorCount { get; private set; }
    public int? SeatCount { get; private set; }

    public static VehicleTechnicalDetails Create(Guid userId, Guid vehicleId, TechnicalProfile profile)
    {
        if (userId == Guid.Empty || vehicleId == Guid.Empty)
            throw new ArgumentException("Technical details require an owned vehicle.");
        var details = new VehicleTechnicalDetails { UserId = userId, VehicleId = vehicleId };
        details.Change(profile);
        return details;
    }

    public void Change(TechnicalProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        decimal?[] measurements =
        [
            profile.DisplacementCc, profile.PowerKw, profile.TorqueNm, profile.BatteryCapacityKWh,
            profile.ElectricRangeKm, profile.ChargingPowerKw, profile.TopSpeedKmh, profile.Acceleration0To100KmhSeconds,
            profile.LengthMm, profile.WidthMm, profile.HeightMm, profile.WheelbaseMm,
            profile.CurbWeightKg, profile.GrossVehicleWeightRatingKg,
        ];
        int?[] counts = [profile.Cylinders, profile.GearCount, profile.DoorCount, profile.SeatCount];
        if (measurements.Any(value => value is < 0m) || counts.Any(value => value is < 0))
            throw new ArgumentOutOfRangeException(nameof(profile), "Technical measurements must be non-negative.");
        ArgumentNullException.ThrowIfNull(profile.EnergySources);
        if (profile.PowertrainType is { } powertrain && !Enum.IsDefined(powertrain) ||
            profile.Transmission is { } transmission && !Enum.IsDefined(transmission) ||
            profile.DriveType is { } drive && !Enum.IsDefined(drive) ||
            profile.EnergySources.Any(source => !Enum.IsDefined(source)) || profile.EnergySources.Distinct().Count() != profile.EnergySources.Count)
            throw new ArgumentException("Unsupported or duplicate technical category.", nameof(profile));
        if (HasText(profile.OtherPowertrainDescription) && profile.PowertrainType != global::CarTrack.Domain.Vehicles.PowertrainType.Other ||
            HasText(profile.OtherTransmissionDescription) && profile.Transmission != TransmissionType.Other ||
            HasText(profile.OtherDriveDescription) && profile.DriveType != global::CarTrack.Domain.Vehicles.VehicleDriveType.Other ||
            HasText(profile.OtherEnergySourceDescription) && !profile.EnergySources.Contains(EnergySource.Other))
            throw new ArgumentException("Other descriptions require the corresponding Other category.", nameof(profile));

        DisplacementCc = profile.DisplacementCc;
        PowerKw = profile.PowerKw;
        PowertrainType = profile.PowertrainType;
        OtherPowertrainDescription = OptionalText(profile.OtherPowertrainDescription);
        energySources = profile.EnergySources.Order().ToArray();
        OtherEnergySourceDescription = OptionalText(profile.OtherEnergySourceDescription);
        Transmission = profile.Transmission;
        OtherTransmissionDescription = OptionalText(profile.OtherTransmissionDescription);
        DriveType = profile.DriveType;
        OtherDriveDescription = OptionalText(profile.OtherDriveDescription);
        EngineCode = OptionalText(profile.EngineCode);
        Cylinders = profile.Cylinders;
        TorqueNm = profile.TorqueNm;
        GearCount = profile.GearCount;
        BatteryCapacityKWh = profile.BatteryCapacityKWh;
        ElectricRangeKm = profile.ElectricRangeKm;
        ChargingPowerKw = profile.ChargingPowerKw;
        TopSpeedKmh = profile.TopSpeedKmh;
        Acceleration0To100KmhSeconds = profile.Acceleration0To100KmhSeconds;
        LengthMm = profile.LengthMm;
        WidthMm = profile.WidthMm;
        HeightMm = profile.HeightMm;
        WheelbaseMm = profile.WheelbaseMm;
        CurbWeightKg = profile.CurbWeightKg;
        GrossVehicleWeightRatingKg = profile.GrossVehicleWeightRatingKg;
        BodyStyle = OptionalText(profile.BodyStyle);
        DoorCount = profile.DoorCount;
        SeatCount = profile.SeatCount;
        Version = Guid.CreateVersion7();
    }

    public TechnicalProfile GetProfile() => new()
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

    private static bool HasText(string? value) => !string.IsNullOrWhiteSpace(value);
    private static string? OptionalText(string? value) => HasText(value) ? value!.Trim() : null;
}
