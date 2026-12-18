namespace CarTrack.Domain.Vehicles;

public enum PowertrainType { Combustion, BatteryElectric, MildHybrid, FullHybrid, PlugInHybrid, RangeExtender, FuelCell, Other }
public enum EnergySource { Gasoline, Diesel, Electricity, Lpg, Cng, Hydrogen, Ethanol, Other }
public enum TransmissionType { Manual, Automatic, DualClutch, AutomatedManual, ContinuouslyVariable, SingleSpeed, Other }
public enum VehicleDriveType { FrontWheelDrive, RearWheelDrive, AllWheelDrive, PartTimeFourWheelDrive, Other }

public sealed record TechnicalProfile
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
}
