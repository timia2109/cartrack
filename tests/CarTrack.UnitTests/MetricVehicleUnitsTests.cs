using CarTrack.Domain.Vehicles;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class MetricVehicleUnitsTests
{
    [Fact]
    public void HorsepowerIsConvertedToTheCanonicalMetricPowerWithoutDisplayRounding()
    {
        Assert.Equal(0.73549875m, MetricVehicleUnits.MetricHorsepowerToKilowatts(1m));
        Assert.Equal(73.549875m, MetricVehicleUnits.MetricHorsepowerToKilowatts(100m));
        Assert.Equal(100m, MetricVehicleUnits.KilowattsToMetricHorsepower(73.549875m));
        Assert.Equal(150m, decimal.Round(MetricVehicleUnits.KilowattsToMetricHorsepower(110m), 0));
    }

    [Fact]
    public void LitersConvertToCubicCentimetersWithoutChangingTheExactStoredValue()
    {
        Assert.Equal(1968m, MetricVehicleUnits.LitersToCubicCentimeters(1.968m));
        Assert.Equal(1.968m, MetricVehicleUnits.CubicCentimetersToLiters(1968m));
        Assert.Equal(2.0m, decimal.Round(MetricVehicleUnits.CubicCentimetersToLiters(1968m), 1));
        Assert.Equal(0m, MetricVehicleUnits.LitersToCubicCentimeters(0m));
    }
}
