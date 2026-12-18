using CarTrack.Domain.Vehicles;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class VehicleTechnicalDetailsTests
{
    [Fact]
    public void HybridPreservesIndependentOptionalCategoriesAndStableMetricValues()
    {
        var details = VehicleTechnicalDetails.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), new TechnicalProfile
        {
            PowertrainType = PowertrainType.PlugInHybrid,
            EnergySources = [EnergySource.Electricity, EnergySource.Gasoline],
            PowerKw = 120.5m,
            BatteryCapacityKWh = 0m,
        });
        Assert.Equal(PowertrainType.PlugInHybrid, details.PowertrainType);
        Assert.Equal([EnergySource.Gasoline, EnergySource.Electricity], details.EnergySources);
        Assert.Null(details.Transmission);
        Assert.Null(details.DriveType);
        Assert.Equal(0m, details.BatteryCapacityKWh);
        Assert.Null(details.ElectricRangeKm);
        var version = details.Version;
        details.Change(details.GetProfile() with { DriveType = VehicleDriveType.Other, OtherDriveDescription = " Experimental " });
        Assert.Equal("Experimental", details.OtherDriveDescription);
        Assert.NotEqual(version, details.Version);
    }

    [Fact]
    public void InvalidMeasurementsCategoriesAndMisplacedDescriptionsAreRejectedBeforeMutation()
    {
        var details = VehicleTechnicalDetails.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), new TechnicalProfile());
        var version = details.Version;
        Assert.Throws<ArgumentOutOfRangeException>(() => details.Change(new() { PowerKw = -1m }));
        Assert.Throws<ArgumentException>(() => details.Change(new() { EnergySources = [EnergySource.Diesel, EnergySource.Diesel] }));
        Assert.Throws<ArgumentException>(() => details.Change(new() { PowertrainType = (PowertrainType)999 }));
        Assert.Throws<ArgumentException>(() => details.Change(new() { OtherEnergySourceDescription = "Example" }));
        Assert.Equal(version, details.Version);
        Assert.Null(details.PowerKw);
        Assert.Empty(details.EnergySources);
    }
}
