using CarTrack.Domain.Users;
using CarTrack.Domain.Vehicles;
using CarTrack.Domain.Catalog;
using CarTrack.Domain.History;
using CarTrack.Domain.Images;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Sharing;
using CarTrack.Application.History;
using CarTrack.Infrastructure.Persistence.Authentication;
using CarTrack.Infrastructure.Persistence.Catalog;
using CarTrack.Infrastructure.Persistence.Users;
using CarTrack.Infrastructure.Persistence.Vehicles;
using CarTrack.Infrastructure.Persistence.History;
using CarTrack.Infrastructure.Persistence.Images;
using CarTrack.Infrastructure.Persistence.Plates;
using CarTrack.Infrastructure.Persistence.Sharing;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence;

public sealed class CarTrackDbContext(DbContextOptions<CarTrackDbContext> options, HistoryCalendar? calendar = null)
    : DbContext(options), IDataProtectionKeyContext
{
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var changes = await SharedProjectionSynchronizer.CollectAsync(this, cancellationToken);
        foreach (var change in changes.Where(change => change.Resources.HasFlag(SharedProjectionSynchronizer.Resources.Ownership)))
        {
            var activeCalendar = calendar ?? throw new InvalidOperationException("Shared membership requires the application calendar.");
            await SharedMembershipLifecycle.ValidateOwnershipChangeAsync(this, change.Source, activeCalendar.Today, cancellationToken);
        }
        var saved = await base.SaveChangesAsync(cancellationToken);
        foreach (var change in changes)
        {
            await SharedProjectionSynchronizer.SynchronizeAsync(this, change, cancellationToken);
            if (change.Resources.HasFlag(SharedProjectionSynchronizer.Resources.Ownership))
            {
                var activeCalendar = calendar ?? throw new InvalidOperationException("Shared membership requires the application calendar.");
                await SharedMembershipLifecycle.RefreshAsync(this, change.Source.PhysicalVehicleId,
                    activeCalendar.Today, activeCalendar.Now, activeCalendar, cancellationToken);
            }
        }
        return saved;
    }

    internal Task<int> SaveWithoutReplicationAsync(CancellationToken cancellationToken) => base.SaveChangesAsync(cancellationToken);

    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<CarTrackUser> Users => Set<CarTrackUser>();
    public DbSet<SharingInvitation> SharingInvitations => Set<SharingInvitation>();
    public DbSet<DriveInvitationSnapshot> DriveInvitationSnapshots => Set<DriveInvitationSnapshot>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<PhysicalVehicle> PhysicalVehicles => Set<PhysicalVehicle>();
    public DbSet<VehicleTechnicalDetails> VehicleTechnicalDetails => Set<VehicleTechnicalDetails>();
    public DbSet<VehicleImage> VehicleImages => Set<VehicleImage>();
    public DbSet<PublicVehicleImageContent> PublicVehicleImageContents => Set<PublicVehicleImageContent>();
    public DbSet<DrivingEvent> DrivingEvents => Set<DrivingEvent>();
    public DbSet<SharedDriveLink> SharedDriveLinks => Set<SharedDriveLink>();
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
        modelBuilder.ApplyConfiguration(new SharingInvitationConfiguration());
        modelBuilder.Entity<DriveInvitationSnapshot>(builder =>
        {
            builder.ToTable("DriveInvitationSnapshots");
            builder.HasKey(row => row.InvitationId);
            builder.Property(row => row.InvitationId).ValueGeneratedNever();
            builder.HasOne<SharingInvitation>().WithOne().HasForeignKey<DriveInvitationSnapshot>(row => row.InvitationId)
                .OnDelete(DeleteBehavior.Cascade);
        });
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
        modelBuilder.Entity<SharedDriveLink>(builder =>
        {
            builder.ToTable("SharedDriveLinks");
            builder.HasKey(row => new { row.PhysicalVehicleId, row.DrivingEventId });
            builder.HasOne<PhysicalVehicle>().WithMany().HasForeignKey(row => row.PhysicalVehicleId).OnDelete(DeleteBehavior.Cascade);
            builder.HasOne<DrivingEvent>().WithMany().HasForeignKey(row => row.DrivingEventId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.ApplyConfiguration(new OwnershipPeriodConfiguration());
        modelBuilder.ApplyConfiguration(new OdometerReadingConfiguration());
        modelBuilder.ApplyConfiguration(new VehicleOdometerMeasurementConfiguration());
        PlateConfiguration.Configure(modelBuilder);
        CatalogSyncConfiguration.Configure(modelBuilder);
    }
}
