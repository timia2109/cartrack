using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Domain.Catalog;
using CarTrack.Domain.History;
using CarTrack.Domain.Images;
using CarTrack.Domain.Plates;
using CarTrack.Infrastructure.Persistence.Authentication;
using CarTrack.Infrastructure.Persistence.Catalog;
using CarTrack.Infrastructure.Persistence.Users;
using CarTrack.Infrastructure.Persistence.Vehicles;
using CarTrack.Infrastructure.Persistence.History;
using CarTrack.Infrastructure.Persistence.Images;
using CarTrack.Infrastructure.Persistence.Plates;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence;

public sealed class CarTrackDbContext(DbContextOptions<CarTrackDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<CarTrackUser> Users => Set<CarTrackUser>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<PhysicalVehicle> PhysicalVehicles => Set<PhysicalVehicle>();
    public DbSet<VehicleTechnicalDetails> VehicleTechnicalDetails => Set<VehicleTechnicalDetails>();
    public DbSet<VehicleImage> VehicleImages => Set<VehicleImage>();
    public DbSet<PublicVehicleImageContent> PublicVehicleImageContents => Set<PublicVehicleImageContent>();
    public DbSet<DrivingEvent> DrivingEvents => Set<DrivingEvent>();
    public DbSet<OwnershipPeriod> OwnershipPeriods => Set<OwnershipPeriod>();
    public DbSet<OdometerReading> OdometerReadings => Set<OdometerReading>();
    public DbSet<VehicleOdometerMeasurement> VehicleOdometerMeasurements => Set<VehicleOdometerMeasurement>();
    public DbSet<LicensePlate> LicensePlates => Set<LicensePlate>();
    public DbSet<PlateAssignment> PlateAssignments => Set<PlateAssignment>();
    public DbSet<PlateObservation> PlateObservations => Set<PlateObservation>();
    public DbSet<UserCatalogVehicleTypePreference> UserCatalogVehicleTypePreferences => Set<UserCatalogVehicleTypePreference>();
    public DbSet<CatalogSource> CatalogSources => Set<CatalogSource>();
    public DbSet<CatalogVehicleType> CatalogVehicleTypes => Set<CatalogVehicleType>();
    public DbSet<CatalogManufacturer> CatalogManufacturers => Set<CatalogManufacturer>();
    public DbSet<CatalogModel> CatalogModels => Set<CatalogModel>();
    public DbSet<CatalogModelYear> CatalogModelYears => Set<CatalogModelYear>();
    public DbSet<CatalogModelYearSource> CatalogModelYearSources => Set<CatalogModelYearSource>();
    public DbSet<CatalogModelYearMarket> CatalogModelYearMarkets => Set<CatalogModelYearMarket>();
    public DbSet<CatalogReviewedMake> CatalogReviewedMakes => Set<CatalogReviewedMake>();
    public DbSet<CatalogMarketLine> CatalogMarketLines => Set<CatalogMarketLine>();
    public DbSet<CatalogMarketOffer> CatalogMarketOffers => Set<CatalogMarketOffer>();
    public DbSet<CatalogIdentity> CatalogIdentities => Set<CatalogIdentity>();
    public DbSet<CatalogIdentityLink> CatalogIdentityLinks => Set<CatalogIdentityLink>();
    public DbSet<CatalogIdentityAlias> CatalogIdentityAliases => Set<CatalogIdentityAlias>();
    public DbSet<CatalogMakeAlias> CatalogMakeAliases => Set<CatalogMakeAlias>();
    public DbSet<CatalogVisualCompatibility> CatalogVisualCompatibility => Set<CatalogVisualCompatibility>();
    public DbSet<CatalogEvidence> CatalogEvidence => Set<CatalogEvidence>();
    public DbSet<CatalogProviderState> CatalogProviderStates => Set<CatalogProviderState>();
    public DbSet<CatalogSyncRun> CatalogSyncRuns => Set<CatalogSyncRun>();
    internal DbSet<UserSession> UserSessions => Set<UserSession>();
    internal DbSet<PersonalApiKey> PersonalApiKeys => Set<PersonalApiKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("public");
        modelBuilder.Entity<DataProtectionKey>().ToTable("DataProtectionKeys");
        modelBuilder.ApplyConfiguration(new CarTrackUserConfiguration());
        modelBuilder.ApplyConfiguration(new UserCatalogVehicleTypePreferenceConfiguration());
        modelBuilder.ApplyConfiguration(new UserSessionConfiguration());
        modelBuilder.ApplyConfiguration(new PersonalApiKeyConfiguration());
        CatalogConfiguration.Configure(modelBuilder);
        modelBuilder.ApplyConfiguration(new VehicleConfiguration());
        modelBuilder.Entity<PhysicalVehicle>(builder =>
        {
            builder.ToTable("PhysicalVehicles");
            builder.HasKey(vehicle => vehicle.Id);
            builder.Property(vehicle => vehicle.Id).ValueGeneratedNever();
        });
        modelBuilder.ApplyConfiguration(new VehicleTechnicalDetailsConfiguration());
        modelBuilder.ApplyConfiguration(new VehicleImageConfiguration());
        modelBuilder.ApplyConfiguration(new PublicVehicleImageContentConfiguration());
        modelBuilder.ApplyConfiguration(new DrivingEventConfiguration());
        modelBuilder.ApplyConfiguration(new OwnershipPeriodConfiguration());
        modelBuilder.ApplyConfiguration(new OdometerReadingConfiguration());
        modelBuilder.ApplyConfiguration(new VehicleOdometerMeasurementConfiguration());
        PlateConfiguration.Configure(modelBuilder);
        CatalogSyncConfiguration.Configure(modelBuilder);
    }
}
