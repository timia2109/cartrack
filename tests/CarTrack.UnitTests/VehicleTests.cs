using CarTrack.Domain.History;
using CarTrack.Domain.Vehicles;
using Xunit;

namespace CarTrack.UnitTests;

public sealed class VehicleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 12, 0, 0, TimeSpan.Zero);
    private static readonly VehicleProfile Minimal = new() { ManufacturerName = "Fiktiver Hersteller", ModelName = "Fiktives Modell" };

    [Fact]
    public void MinimalManualVehiclePreservesUnknownFieldsAndHasStablePrivateIdentity()
    {
        var owner = Guid.CreateVersion7();
        var vehicle = Vehicle.Create(owner, Minimal, Now);
        Assert.Equal(7, vehicle.Id.Version);
        Assert.Equal(7, vehicle.Version.Version);
        Assert.Equal(owner, vehicle.UserId);
        Assert.Null(vehicle.CatalogModelId);
        Assert.Null(vehicle.Vin);
        Assert.Null(vehicle.FirstRegistration);
        Assert.Equal(Now, vehicle.CreatedAt);
        Assert.Equal(Now, vehicle.UpdatedAt);
        Assert.Equal(Minimal, vehicle.GetProfile());
    }

    [Fact]
    public void EditPreservesDatePrecisionAndRequiresConfirmationForNewHistoricalVin()
    {
        var vehicle = Vehicle.Create(Guid.CreateVersion7(), Minimal, Now);
        var version = vehicle.Version;
        var profile = Minimal with { FirstRegistration = new HistoricalDate(2020, 6), Vin = " fiktiv 42 " };
        Assert.Throws<HistoricalVinConfirmationRequiredException>(() => vehicle.ChangeProfile(profile, Now));
        Assert.Equal(version, vehicle.Version);
        Assert.Null(vehicle.FirstRegistration);
        vehicle.ChangeProfile(profile, Now.AddMinutes(1), confirmHistoricalVin: true);
        Assert.Equal("FIKTIV42", vehicle.Vin);
        Assert.Equal(new HistoricalDate(2020, 6), vehicle.FirstRegistration);
        Assert.Null(vehicle.FirstRegistrationDay);
        Assert.NotEqual(version, vehicle.Version);
        vehicle.ChangeProfile(vehicle.GetProfile() with { Color = " Blau " }, Now.AddMinutes(2));
        Assert.Equal("Blau", vehicle.Color);
        Assert.Equal("FIKTIV42", vehicle.Vin);
    }

    [Fact]
    public void RecycleBinPreservesOperationIdAndOriginalIdentity()
    {
        var vehicle = Vehicle.Create(Guid.CreateVersion7(), Minimal, Now);
        var originalId = vehicle.Id;
        var operation = Guid.CreateVersion7();
        vehicle.Delete(operation, Now.AddDays(1));
        Assert.Equal(operation, vehicle.DeletionOperationId);
        Assert.Equal(Now.AddDays(1), vehicle.DeletedAt);
        Assert.Throws<InvalidOperationException>(() => vehicle.Delete(Guid.CreateVersion7(), Now.AddDays(2)));
        Assert.Throws<InvalidOperationException>(() => vehicle.ChangeProfile(Minimal, Now.AddDays(2)));
        vehicle.Restore(Now.AddDays(3), Minimal with { ModelName = "Korrigiertes Modell" });
        Assert.Equal(originalId, vehicle.Id);
        Assert.Null(vehicle.DeletedAt);
        Assert.Null(vehicle.DeletionOperationId);
        Assert.Equal("Korrigiertes Modell", vehicle.ModelName);
    }

    [Fact]
    public void InvalidNamesAndUnattachedCatalogOptionsAreRejected()
    {
        var owner = Guid.CreateVersion7();
        Assert.Throws<ArgumentException>(() => Vehicle.Create(owner, Minimal with { ManufacturerName = " " }, Now));
        Assert.Throws<ArgumentException>(() => Vehicle.Create(owner, Minimal with { CatalogModelYearId = Guid.CreateVersion7() }, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => Vehicle.Create(owner, Minimal with { BuildYear = 0 }, Now));
    }
}
