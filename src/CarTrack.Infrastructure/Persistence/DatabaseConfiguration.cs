using CarTrack.Application.Catalog;
using CarTrack.Application.History;
using CarTrack.Application.Images;
using CarTrack.Application.Plates;
using CarTrack.Application.RecycleBin;
using CarTrack.Application.Statistics;
using CarTrack.Application.Sharing;
using CarTrack.Application.Users;
using CarTrack.Application.Vehicles;
using CarTrack.Infrastructure.Persistence.Catalog;
using CarTrack.Infrastructure.Persistence.History;
using CarTrack.Infrastructure.Persistence.Images;
using CarTrack.Infrastructure.Persistence.Plates;
using CarTrack.Infrastructure.Persistence.RecycleBin;
using CarTrack.Infrastructure.Persistence.Statistics;
using CarTrack.Infrastructure.Persistence.Sharing;
using CarTrack.Infrastructure.Persistence.Users;
using CarTrack.Infrastructure.Persistence.Vehicles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace CarTrack.Infrastructure.Persistence;

public static class DatabaseConfiguration
{
    public static IServiceCollection AddCarTrackPersistence(this IServiceCollection services)
    {
        services.AddDbContext<CarTrackDbContext>((provider, options) =>
            options.UseNpgsql(GetConnectionString(provider.GetRequiredService<IConfiguration>()), ConfigurePostgres));

        services.AddScoped<DatabaseMigrator>();
        services.AddScoped<CatalogImportLease>();
        services.AddScoped<ICatalogImportSession>(provider => provider.GetRequiredService<CatalogImportLease>());
        services.AddScoped<ICatalogStaging, PostgresCatalogStaging>();
        services.AddScoped<ICatalogDelta, PostgresCatalogDelta>();
        services.AddScoped<ICatalogSyncStateStore, PostgresCatalogSyncStateStore>();
        services.AddScoped<ICatalogModelReader, PostgresCatalogModelReader>();
        services.AddScoped<ICatalogSearch, PostgresCatalogSearch>();
        services.AddScoped<IUserProvisioner, PostgresUserProvisioner>();
        services.AddScoped<ISharingStore, PostgresSharingStore>();
        services.AddScoped<ISharingAcceptance, PostgresSharingAcceptance>();
        services.AddScoped<ISharedVehicleOwners, PostgresSharedVehicleOwners>();
        services.AddScoped<IUserPreferences, PostgresUserPreferences>();
        services.AddScoped<IUserCatalogTypePreferences, PostgresUserCatalogTypePreferences>();
        services.AddScoped<IVehicleStore, PostgresVehicleStore>();
        services.AddScoped<IVehicleImageStore, PostgresVehicleImageStore>();
        services.AddScoped<IMainVehicleImages, PostgresMainVehicleImages>();
        services.AddScoped<IVehicleLookupStore, PostgresVehicleLookupStore>();
        services.AddScoped<IPrivateVehicleSearch, PostgresPrivateVehicleSearch>();
        services.AddScoped<IRecycleBinStore, PostgresRecycleBinStore>();
        services.AddScoped<IRecyclePurgeStore, PostgresRecyclePurgeStore>();
        services.AddScoped<IPersonalStatisticsStore, PostgresPersonalStatisticsStore>();
        services.AddScoped<IVehicleTechnicalDetailsStore, PostgresVehicleTechnicalDetailsStore>();
        services.AddScoped<IVehicleHistoryLock, PostgresVehicleHistoryLock>();
        services.AddScoped<IHistoryOverviewStore, PostgresHistoryOverviewStore>();
        services.AddScoped<IDrivingEventStore, PostgresDrivingEventStore>();
        services.AddScoped<IOwnershipStore, PostgresOwnershipStore>();
        services.AddScoped<IVehicleOdometerStore, PostgresVehicleOdometerStore>();
        services.AddScoped<IPlateStore, PostgresPlateStore>();
        return services;
    }

    private static string GetConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("CarTrack");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("ConnectionStrings__CarTrack is required.");

        NpgsqlConnectionStringBuilder connection;
        try
        {
            connection = new NpgsqlConnectionStringBuilder(connectionString)
            {
                IncludeErrorDetail = false,
                LogParameters = false,
                Multiplexing = false,
                NoResetOnClose = false,
            };
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("ConnectionStrings__CarTrack is invalid.");
        }

        return connection.ConnectionString;
    }

    internal static void ConfigurePostgres(NpgsqlDbContextOptionsBuilder options)
    {
        options.SetPostgresVersion(16, 0);
        options.MigrationsHistoryTable("__EFMigrationsHistory", "public");
    }
}
