using CarTrack.Domain.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.Catalog;

internal static class CatalogConfiguration
{
    public static void Configure(ModelBuilder modelBuilder)
    {
        ConfigureCore(modelBuilder);
        ConfigureMarkets(modelBuilder);
    }

    private static void ConfigureCore(ModelBuilder modelBuilder)
    {
        var sources = modelBuilder.Entity<CatalogSource>();
        ConfigureRow(sources, "CatalogSources");
        sources.HasIndex(row => new { row.Provider, row.ExternalId }).IsUnique();
        sources.HasAlternateKey(row => new { row.Id, row.Provider, row.ExternalId });

        var vehicleTypes = modelBuilder.Entity<CatalogVehicleType>();
        ConfigureRow(vehicleTypes, "CatalogVehicleTypes");
        vehicleTypes.HasIndex(row => new { row.Provider, row.ExternalId }).IsUnique();
        vehicleTypes.HasAlternateKey(row => new { row.Id, row.Provider, row.ExternalId });

        var manufacturers = modelBuilder.Entity<CatalogManufacturer>();
        ConfigureRow(manufacturers, "CatalogManufacturers");
        manufacturers.HasIndex(row => new { row.Provider, row.ExternalId }).IsUnique();
        manufacturers.HasAlternateKey(row => new { row.Id, row.Provider, row.ExternalId });

        var models = modelBuilder.Entity<CatalogModel>();
        ConfigureRow(models, "CatalogModels");
        models.HasIndex(row => new { row.Provider, row.ExternalModelId, row.ExternalVehicleTypeId }).IsUnique();
        models.HasAlternateKey(row => new { row.Id, row.Provider, row.ExternalModelId, row.ExternalVehicleTypeId });
        models.HasOne<CatalogManufacturer>().WithMany()
            .HasForeignKey(row => new { row.ManufacturerId, row.Provider, row.ExternalMakeId })
            .HasPrincipalKey(row => new { row.Id, row.Provider, row.ExternalId })
            .OnDelete(DeleteBehavior.Restrict);
        models.HasOne<CatalogVehicleType>().WithMany()
            .HasForeignKey(row => new { row.VehicleTypeId, row.Provider, row.ExternalVehicleTypeId })
            .HasPrincipalKey(row => new { row.Id, row.Provider, row.ExternalId })
            .OnDelete(DeleteBehavior.Restrict);
        models.HasIndex(row => row.Name);

        var modelYears = modelBuilder.Entity<CatalogModelYear>();
        ConfigureRow(modelYears, "CatalogModelYears");
        modelYears.HasIndex(row => new { row.Provider, row.Year, row.ExternalModelId, row.ExternalVehicleTypeId }).IsUnique();
        modelYears.HasAlternateKey(row => new { row.Id, row.Provider, row.Year, row.ExternalModelId, row.ExternalVehicleTypeId });
        modelYears.HasOne<CatalogModel>().WithMany()
            .HasForeignKey(row => new { row.ModelId, row.Provider, row.ExternalModelId, row.ExternalVehicleTypeId })
            .HasPrincipalKey(row => new { row.Id, row.Provider, row.ExternalModelId, row.ExternalVehicleTypeId })
            .OnDelete(DeleteBehavior.Restrict);

        var modelYearSources = modelBuilder.Entity<CatalogModelYearSource>();
        ConfigureRow(modelYearSources, "CatalogModelYearSources");
        modelYearSources.HasIndex(row => new { row.Provider, row.Year, row.ExternalModelId, row.ExternalVehicleTypeId, row.ExternalSourceId }).IsUnique();
        modelYearSources.HasOne<CatalogModelYear>().WithMany()
            .HasForeignKey(row => new { row.ModelYearId, row.Provider, row.Year, row.ExternalModelId, row.ExternalVehicleTypeId })
            .HasPrincipalKey(row => new { row.Id, row.Provider, row.Year, row.ExternalModelId, row.ExternalVehicleTypeId })
            .OnDelete(DeleteBehavior.Restrict);
        modelYearSources.HasOne<CatalogSource>().WithMany()
            .HasForeignKey(row => new { row.SourceId, row.Provider, row.ExternalSourceId })
            .HasPrincipalKey(row => new { row.Id, row.Provider, row.ExternalId })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureMarkets(ModelBuilder modelBuilder)
    {
        var markets = modelBuilder.Entity<CatalogModelYearMarket>();
        ConfigureRow(markets, "CatalogModelYearMarkets");
        markets.HasIndex(row => new { row.Provider, row.Year, row.ExternalModelId, row.ExternalVehicleTypeId, row.Market }).IsUnique();
        markets.HasOne<CatalogModelYear>().WithMany()
            .HasForeignKey(row => new { row.ModelYearId, row.Provider, row.Year, row.ExternalModelId, row.ExternalVehicleTypeId })
            .HasPrincipalKey(row => new { row.Id, row.Provider, row.Year, row.ExternalModelId, row.ExternalVehicleTypeId })
            .OnDelete(DeleteBehavior.Restrict);

        var reviewedMakes = modelBuilder.Entity<CatalogReviewedMake>();
        ConfigureRow(reviewedMakes, "CatalogReviewedMakes");
        reviewedMakes.HasIndex(row => new { row.Provider, row.ExternalMakeId }).IsUnique();
        reviewedMakes.HasOne<CatalogManufacturer>().WithMany()
            .HasForeignKey(row => new { row.ManufacturerId, row.Provider, row.ExternalMakeId })
            .HasPrincipalKey(row => new { row.Id, row.Provider, row.ExternalId })
            .OnDelete(DeleteBehavior.Restrict);

        var marketLines = modelBuilder.Entity<CatalogMarketLine>();
        ConfigureRow(marketLines, "CatalogMarketLines");
        marketLines.HasIndex(row => new { row.Provider, row.ExternalMakeId, row.Line, row.ModelName }).IsUnique();
        marketLines.HasOne<CatalogManufacturer>().WithMany()
            .HasForeignKey(row => new { row.ManufacturerId, row.Provider, row.ExternalMakeId })
            .HasPrincipalKey(row => new { row.Id, row.Provider, row.ExternalId })
            .OnDelete(DeleteBehavior.Restrict);

        var offers = modelBuilder.Entity<CatalogMarketOffer>();
        ConfigureRow(offers, "CatalogMarketOffers");
        offers.HasIndex(row => new { row.Provider, row.ExternalOfferId }).IsUnique();
        offers.HasOne<CatalogManufacturer>().WithMany()
            .HasForeignKey(row => new { row.ManufacturerId, row.Provider, row.ExternalMakeId })
            .HasPrincipalKey(row => new { row.Id, row.Provider, row.ExternalId })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureRow<TEntity>(EntityTypeBuilder<TEntity> builder, string tableName) where TEntity : class
    {
        builder.ToTable(tableName, table =>
        {
            table.HasCheckConstraint($"CK_{tableName}_Provider", "length(\"Provider\") > 0");
            table.HasCheckConstraint($"CK_{tableName}_ContentHash", "\"ContentHash\" ~ '^[0-9a-f]{64}$'");
        });
        builder.HasKey("Id");
        builder.Property<Guid>("Id").ValueGeneratedNever();
        builder.Property<string>("Provider").IsRequired();
        builder.Property<string>("ContentHash").HasMaxLength(64).IsRequired();
    }
}
