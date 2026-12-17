namespace CarTrack.Domain.Vehicles;

public static class MetricVehicleUnits
{
    public const decimal KilowattsPerMetricHorsepower = 0.73549875m;
    public const decimal CubicCentimetersPerLiter = 1000m;

    public static decimal MetricHorsepowerToKilowatts(decimal horsepower) => horsepower * KilowattsPerMetricHorsepower;
    public static decimal KilowattsToMetricHorsepower(decimal kilowatts) => kilowatts / KilowattsPerMetricHorsepower;
    public static decimal LitersToCubicCentimeters(decimal liters) => liters * CubicCentimetersPerLiter;
    public static decimal CubicCentimetersToLiters(decimal cubicCentimeters) => cubicCentimeters / CubicCentimetersPerLiter;
}
