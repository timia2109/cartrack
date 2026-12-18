using CarTrack.Domain.Catalog;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class CatalogPersistenceTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private const long ExternalMakeId = 5280000000L;
    private const long ExternalModelId = 5290000000L;
    private static readonly string Hash = new('a', 64);

    [Fact]
    public async Task InternalVersionSevenIdsAndProviderKeysKeepReferencedRetiredRowsAvailable()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var first = AddCatalog(db, "fictional-provider-a");
        var second = AddCatalog(db, "fictional-provider-b");
        var otherType = new CatalogVehicleType { Provider = first.Model.Provider, ExternalId = 2, Name = "Fiktiver Typ B", ContentHash = Hash };
        var otherModel = CreateModel(first.Make, otherType);
        db.AddRange(otherType, otherModel);
        await db.SaveChangesAsync(CancellationToken);

        Assert.All(new[] { first.Source.Id, first.Make.Id, first.Type.Id, first.Model.Id, first.Year.Id, first.Link.Id, otherModel.Id },
            id => Assert.Equal(7, id.Version));
        Assert.NotEqual(first.Model.Id, second.Model.Id);
        Assert.NotEqual(first.Model.Id, otherModel.Id);
        Assert.Equal(3, await db.CatalogModels.CountAsync(CancellationToken));

        first.Model.IsActive = false;
        first.Year.IsActive = false;
        first.Source.IsActive = false;
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();

        var retained = await (from link in db.CatalogModelYearSources
            join year in db.CatalogModelYears on link.ModelYearId equals year.Id
            join model in db.CatalogModels on year.ModelId equals model.Id
            join source in db.CatalogSources on link.SourceId equals source.Id
            where link.Id == first.Link.Id
            select new { model.Id, ModelActive = model.IsActive, YearActive = year.IsActive, SourceActive = source.IsActive, source.License })
            .SingleAsync(CancellationToken);
        Assert.Equal(first.Model.Id, retained.Id);
        Assert.False(retained.ModelActive);
        Assert.False(retained.YearActive);
        Assert.False(retained.SourceActive);
        Assert.Equal("Fixture license", retained.License);

        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(CancellationToken);
        await using var tables = new NpgsqlCommand("""
            SELECT count(*) FROM information_schema.tables WHERE table_schema = 'public'
            AND table_name IN ('CatalogSources', 'CatalogVehicleTypes', 'CatalogManufacturers', 'CatalogModels',
                'CatalogModelYears', 'CatalogModelYearSources')
            """, connection);
        Assert.Equal(6L, await tables.ExecuteScalarAsync(CancellationToken));
    }

    [Theory]
    [InlineData("duplicate_model", PostgresErrorCodes.UniqueViolation)]
    [InlineData("wrong_make_key", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("wrong_vehicle_type_key", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("wrong_provider", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("wrong_source_key", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("invalid_hash", PostgresErrorCodes.CheckViolation)]
    public async Task PostgreSqlRejectsInvalidPersistentProviderKeysAndReferences(string corruption, string sqlState)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var catalog = AddCatalog(db, "fictional-provider");
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();

        object invalid = corruption switch
        {
            "duplicate_model" => CreateModel(catalog.Make, catalog.Type),
            "wrong_make_key" => CreateModel(catalog.Make, catalog.Type, externalMakeId: 99, externalModelId: 99),
            "wrong_vehicle_type_key" => CreateModel(catalog.Make, catalog.Type, externalVehicleTypeId: 99),
            "wrong_provider" => CreateModel(catalog.Make, catalog.Type, provider: "other-provider"),
            "wrong_source_key" => new CatalogModelYearSource
            {
                Provider = catalog.Model.Provider, Year = catalog.Year.Year, ExternalModelId = catalog.Model.ExternalModelId,
                ExternalVehicleTypeId = catalog.Model.ExternalVehicleTypeId, ExternalSourceId = "missing-source",
                ModelYearId = catalog.Year.Id, SourceId = catalog.Source.Id, ContentHash = Hash,
            },
            "invalid_hash" => new CatalogManufacturer { Provider = catalog.Model.Provider, ExternalId = 99, Name = "Fiktiv", ContentHash = "invalid" },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption)),
        };
        db.Add(invalid);
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(sqlState, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
    }

    [Fact]
    public async Task MarketRecordsRetainTheirOwnProviderKeysAndExactConditions()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var first = AddCatalog(db, "fictional-provider-a");
        var second = AddCatalog(db, "fictional-provider-b");
        var firstMarkets = AddMarkets(db, first.Make, first.Year);
        var secondMarkets = AddMarkets(db, second.Make, second.Year);
        await db.SaveChangesAsync(CancellationToken);

        Assert.All(new[] { firstMarkets.Market.Id, firstMarkets.Review.Id, firstMarkets.Line.Id, firstMarkets.Offer.Id },
            id => Assert.Equal(7, id.Version));
        Assert.NotEqual(firstMarkets.Offer.Id, secondMarkets.Offer.Id);
        Assert.Equal(2, await db.CatalogModelYearMarkets.CountAsync(CancellationToken));
        Assert.Equal(2, await db.CatalogReviewedMakes.CountAsync(CancellationToken));
        Assert.Equal(2, await db.CatalogMarketLines.CountAsync(CancellationToken));
        Assert.Equal(2, await db.CatalogMarketOffers.CountAsync(CancellationToken));

        firstMarkets.Offer.IsActive = false;
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();
        var retired = await db.CatalogMarketOffers.SingleAsync(row => row.Id == firstMarkets.Offer.Id, CancellationToken);
        Assert.Equal(first.Make.Id, retired.ManufacturerId);
        Assert.Equal("[\"DE\",\"AT\"]", retired.Markets);
        Assert.Equal("[\"Fiktiv ÄÖ\"]", retired.ModelNames);
        Assert.False(retired.IsActive);
    }

    [Theory]
    [InlineData("duplicate_market", PostgresErrorCodes.UniqueViolation)]
    [InlineData("wrong_market_year", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("wrong_review_make", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("wrong_line_provider", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("wrong_offer_make", PostgresErrorCodes.ForeignKeyViolation)]
    public async Task PersistentMarketConstraintsRejectMismatchedReferences(string corruption, string sqlState)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var catalog = AddCatalog(db, "fictional-provider");
        AddMarkets(db, catalog.Make, catalog.Year);
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();

        var provider = catalog.Model.Provider;
        object invalid = corruption switch
        {
            "duplicate_market" or "wrong_market_year" => new CatalogModelYearMarket
            {
                Provider = provider, Year = corruption == "duplicate_market" ? catalog.Year.Year : 1900,
                ExternalModelId = catalog.Model.ExternalModelId, ExternalVehicleTypeId = catalog.Model.ExternalVehicleTypeId,
                ModelYearId = catalog.Year.Id, Market = "DE", ContentHash = Hash,
            },
            "wrong_review_make" => new CatalogReviewedMake
            {
                Provider = provider, ExternalMakeId = 99, ManufacturerId = catalog.Make.Id, YearFrom = 2020, YearTo = 2021,
                ReviewedAt = "2026-12-17", ContentHash = Hash,
            },
            "wrong_line_provider" => new CatalogMarketLine
            {
                Provider = "other-provider", ExternalMakeId = catalog.Make.ExternalId, ManufacturerId = catalog.Make.Id,
                Line = 1, ModelName = "Fiktiv", ContentHash = Hash,
            },
            "wrong_offer_make" => new CatalogMarketOffer
            {
                Provider = provider, ExternalOfferId = "other-offer", ExternalMakeId = 99, ManufacturerId = catalog.Make.Id,
                YearFrom = 2020, YearTo = 2021, ContentHash = Hash,
            },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption)),
        };
        db.Add(invalid);
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(sqlState, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
    }

    private static (CatalogSource Source, CatalogManufacturer Make, CatalogVehicleType Type, CatalogModel Model,
        CatalogModelYear Year, CatalogModelYearSource Link) AddCatalog(CarTrackDbContext db, string provider)
    {
        var source = new CatalogSource
        {
            Provider = provider, ExternalId = "fixture-source", Name = "Fiktive Quelle", Url = "https://example.invalid/source",
            License = "Fixture license", LicenseUrl = string.Empty, Region = "World", Description = "Fiktiver Beleg",
            RetrievedAt = "2026-12-17", YearFrom = 2020, YearTo = 2021, ContentHash = Hash,
        };
        var type = new CatalogVehicleType { Provider = provider, ExternalId = 1, Name = "Fiktiver Typ", ContentHash = Hash };
        var make = new CatalogManufacturer { Provider = provider, ExternalId = ExternalMakeId, Name = "Fiktiver Hersteller", ContentHash = Hash };
        var model = CreateModel(make, type);
        var year = new CatalogModelYear
        {
            Provider = provider, Year = 2020, ExternalModelId = model.ExternalModelId, ExternalVehicleTypeId = model.ExternalVehicleTypeId,
            ExternalMakeId = make.ExternalId, ModelId = model.Id, ContentHash = Hash,
        };
        var link = new CatalogModelYearSource
        {
            Provider = provider, Year = year.Year, ExternalModelId = year.ExternalModelId, ExternalVehicleTypeId = year.ExternalVehicleTypeId,
            ExternalSourceId = source.ExternalId, ModelYearId = year.Id, SourceId = source.Id, ContentHash = Hash,
        };
        db.AddRange(source, type, make, model, year, link);
        return (source, make, type, model, year, link);
    }

    private static CatalogModel CreateModel(CatalogManufacturer make, CatalogVehicleType type, string? provider = null,
        long? externalModelId = null, long? externalMakeId = null, long? externalVehicleTypeId = null) => new()
    {
        Provider = provider ?? make.Provider, ExternalModelId = externalModelId ?? ExternalModelId,
        ExternalMakeId = externalMakeId ?? make.ExternalId, ExternalVehicleTypeId = externalVehicleTypeId ?? type.ExternalId,
        ManufacturerId = make.Id, VehicleTypeId = type.Id, MakeName = make.Name, Name = "Fiktiv ÄÖ", FirstYear = 2020,
        LastYear = 2020, YearCount = 1, ContentHash = Hash,
    };

    private static (CatalogModelYearMarket Market, CatalogReviewedMake Review, CatalogMarketLine Line, CatalogMarketOffer Offer)
        AddMarkets(CarTrackDbContext db, CatalogManufacturer make, CatalogModelYear year)
    {
        var market = new CatalogModelYearMarket
        {
            Provider = make.Provider, Year = year.Year, ExternalModelId = year.ExternalModelId, ExternalVehicleTypeId = year.ExternalVehicleTypeId,
            ModelYearId = year.Id, Market = "DE", ContentHash = Hash,
        };
        var review = new CatalogReviewedMake
        {
            Provider = make.Provider, ExternalMakeId = make.ExternalId, ManufacturerId = make.Id, YearFrom = 2020, YearTo = 2021,
            ReviewedAt = "2026-12-17", ContentHash = Hash,
        };
        var line = new CatalogMarketLine
        {
            Provider = make.Provider, ExternalMakeId = make.ExternalId, ManufacturerId = make.Id, Line = 1, ModelName = "Fiktiv ÄÖ", ContentHash = Hash,
        };
        var offer = new CatalogMarketOffer
        {
            Provider = make.Provider, ExternalOfferId = "fixture-offer", ExternalMakeId = make.ExternalId, ManufacturerId = make.Id,
            YearFrom = 2020, YearTo = 2021, Markets = "[\"DE\",\"AT\"]", ModelNames = "[\"Fiktiv ÄÖ\"]", ContentHash = Hash,
        };
        db.AddRange(market, review, line, offer);
        return (market, review, line, offer);
    }
}
