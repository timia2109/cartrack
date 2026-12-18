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

    [Fact]
    public async Task PermanentIdentityGraphRetainsHierarchyAndAliasesAfterRetirement()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var catalog = AddCatalog(db, "fictional-provider");
        var graph = AddIdentityGraph(db, catalog.Make, catalog.Type, catalog.Year);
        await db.SaveChangesAsync(CancellationToken);

        Assert.All(new[] { graph.Line.Id, graph.Generation.Id, graph.Visual.Id, graph.Link.Id, graph.Alias.Id, graph.MakeAlias.Id, graph.Rule.Id },
            id => Assert.Equal(7, id.Version));
        Assert.Equal(3, await db.CatalogIdentities.CountAsync(CancellationToken));
        Assert.Equal(1, await db.CatalogIdentityLinks.CountAsync(CancellationToken));
        Assert.Equal(1, await db.CatalogIdentityAliases.CountAsync(CancellationToken));
        Assert.Equal(1, await db.CatalogMakeAliases.CountAsync(CancellationToken));
        Assert.Equal(1, await db.CatalogVisualCompatibility.CountAsync(CancellationToken));

        graph.Generation.IsActive = false;
        graph.Alias.IsActive = false;
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();

        var retained = await db.CatalogIdentities.SingleAsync(row => row.Id == graph.Generation.Id, CancellationToken);
        Assert.Equal(graph.Line.Id, retained.ParentId);
        Assert.Equal("line", retained.ExternalParentId);
        Assert.Equal("[2020,2021]", retained.Years);
        Assert.Equal("[\"fixture-evidence\"]", retained.EvidenceIds);
        Assert.False(retained.IsActive);
        var alias = await db.CatalogIdentityAliases.SingleAsync(row => row.Id == graph.Alias.Id, CancellationToken);
        Assert.Equal(retained.Id, alias.IdentityId);
        Assert.False(alias.IsActive);
        var link = await db.CatalogIdentityLinks.SingleAsync(row => row.Id == graph.Link.Id, CancellationToken);
        Assert.Equal(catalog.Year.Id, link.ModelYearId);
        Assert.Equal(retained.Id, link.IdentityId);
    }

    [Theory]
    [InlineData("duplicate_identity", PostgresErrorCodes.UniqueViolation)]
    [InlineData("wrong_parent_key", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("unresolved_parent", PostgresErrorCodes.CheckViolation)]
    [InlineData("wrong_link_year", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("wrong_alias_identity", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("wrong_make_alias", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("wrong_visual_asset", PostgresErrorCodes.ForeignKeyViolation)]
    public async Task PersistentIdentityConstraintsRejectMissingAndMismatchedReferences(string corruption, string sqlState)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var catalog = AddCatalog(db, "fictional-provider");
        var graph = AddIdentityGraph(db, catalog.Make, catalog.Type, catalog.Year);
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();

        var provider = catalog.Model.Provider;
        object invalid = corruption switch
        {
            "duplicate_identity" => CreateIdentity(catalog.Make, catalog.Type, "line", "line"),
            "wrong_parent_key" => CreateIdentity(catalog.Make, catalog.Type, "new", "generation", graph.Line.Id, "missing"),
            "unresolved_parent" => CreateIdentity(catalog.Make, catalog.Type, "new", "generation", null, "line"),
            "wrong_link_year" => new CatalogIdentityLink
            {
                Provider = provider, IdentityId = graph.Generation.Id, ExternalIdentityId = graph.Generation.ExternalIdentityId,
                Year = 1900, ModelYearId = catalog.Year.Id, ExternalModelId = catalog.Model.ExternalModelId,
                ExternalVehicleTypeId = catalog.Model.ExternalVehicleTypeId, ExternalMakeId = catalog.Make.ExternalId, Relation = "describes", ContentHash = Hash,
            },
            "wrong_alias_identity" => new CatalogIdentityAlias
            {
                Provider = provider, ExternalAliasId = 99, IdentityId = graph.Generation.Id, ExternalIdentityId = "missing",
                Text = "Fiktiver Alias", Kind = "alternate", ContentHash = Hash,
            },
            "wrong_make_alias" => new CatalogMakeAlias
            {
                Provider = provider, ExternalAliasId = 99, ManufacturerId = catalog.Make.Id, ExternalMakeId = 99,
                Text = "Fiktiver Alias", ContentHash = Hash,
            },
            "wrong_visual_asset" => CreateRule(graph.Generation, graph.Visual, "new-rule", "missing"),
            _ => throw new ArgumentOutOfRangeException(nameof(corruption)),
        };
        db.Add(invalid);
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(sqlState, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
    }

    [Fact]
    public async Task UnresolvedEvidenceKeepsItsOriginalSourceIdAndCanBeResolvedLaterWithoutChangingIdentity()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var catalog = AddCatalog(db, "fictional-provider");
        var known = new CatalogEvidence
        {
            Provider = catalog.Source.Provider, ExternalEvidenceId = "evidence-a", ExternalSourceId = catalog.Source.ExternalId,
            SourceId = catalog.Source.Id, Url = "https://example.invalid/evidence-a", RetrievedAt = "2026-12-17", Note = "Fiktiver Beleg A", ContentHash = Hash,
        };
        var unresolved = new CatalogEvidence
        {
            Provider = catalog.Source.Provider, ExternalEvidenceId = "evidence-b", ExternalSourceId = "missing-source",
            Url = "https://example.invalid/evidence-b", RetrievedAt = "2026-12-17", Note = "Fiktiver Beleg B", ContentHash = Hash,
        };
        db.AddRange(known, unresolved);
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();

        var persisted = await db.CatalogEvidence.SingleAsync(row => row.Id == unresolved.Id, CancellationToken);
        Assert.Equal(7, persisted.Id.Version);
        Assert.False(persisted.HasSourceMetadata);
        Assert.Equal("missing-source", persisted.ExternalSourceId);
        Assert.Equal("https://example.invalid/evidence-b", persisted.Url);
        Assert.Equal(1, await db.CatalogSources.CountAsync(CancellationToken));
        Assert.True((await db.CatalogEvidence.SingleAsync(row => row.Id == known.Id, CancellationToken)).HasSourceMetadata);

        var laterSource = new CatalogSource
        {
            Provider = persisted.Provider, ExternalId = persisted.ExternalSourceId, Name = "Später belegte Testquelle",
            Url = "https://example.invalid/later-source", License = "Fixture license", Region = "World", Description = "Fiktive Quelle",
            RetrievedAt = "2026-12-18", YearFrom = 2020, YearTo = 2021, ContentHash = Hash,
        };
        db.Add(laterSource);
        persisted.SourceId = laterSource.Id;
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();
        var resolved = await db.CatalogEvidence.SingleAsync(row => row.Id == unresolved.Id, CancellationToken);
        Assert.Equal(unresolved.Id, resolved.Id);
        Assert.Equal(laterSource.Id, resolved.SourceId);
        Assert.True(resolved.HasSourceMetadata);
    }

    [Fact]
    public async Task EvidenceCannotBeResolvedToAnUnrelatedSource()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        var catalog = AddCatalog(db, "fictional-provider");
        await db.SaveChangesAsync(CancellationToken);
        db.ChangeTracker.Clear();
        db.Add(new CatalogEvidence
        {
            Provider = catalog.Source.Provider, ExternalEvidenceId = "evidence-a", ExternalSourceId = "different-source",
            SourceId = catalog.Source.Id, Url = "https://example.invalid/evidence-a", RetrievedAt = "2026-12-17", Note = "Fiktiver Beleg", ContentHash = Hash,
        });
        var failure = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(CancellationToken));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(failure.InnerException).SqlState);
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

    private static (CatalogIdentity Line, CatalogIdentity Generation, CatalogIdentity Visual, CatalogIdentityLink Link,
        CatalogIdentityAlias Alias, CatalogMakeAlias MakeAlias, CatalogVisualCompatibility Rule) AddIdentityGraph(CarTrackDbContext db,
        CatalogManufacturer make, CatalogVehicleType type, CatalogModelYear year)
    {
        var line = CreateIdentity(make, type, "line", "line");
        var generation = CreateIdentity(make, type, "generation", "generation", line.Id, line.ExternalIdentityId);
        var visual = CreateIdentity(make, type, "visual", "visual", generation.Id, generation.ExternalIdentityId);
        var link = new CatalogIdentityLink
        {
            Provider = make.Provider, ExternalIdentityId = generation.ExternalIdentityId, IdentityId = generation.Id, Year = year.Year,
            ExternalModelId = year.ExternalModelId, ExternalVehicleTypeId = type.ExternalId, ExternalMakeId = make.ExternalId,
            ModelYearId = year.Id, Relation = "describes", EvidenceIds = "[\"fixture-evidence\"]", ContentHash = Hash,
        };
        var alias = new CatalogIdentityAlias
        {
            Provider = make.Provider, ExternalAliasId = 1, Text = "Fiktives Modell", ExternalIdentityId = generation.ExternalIdentityId,
            IdentityId = generation.Id, Kind = "alternate", Years = "[2020,2021]", EvidenceIds = "[\"fixture-evidence\"]", ContentHash = Hash,
        };
        var makeAlias = new CatalogMakeAlias
        {
            Provider = make.Provider, ExternalAliasId = 1, Text = "Fiktiver Herstelleralias", ExternalMakeId = make.ExternalId,
            ManufacturerId = make.Id, Markets = "[\"DE\"]", EvidenceIds = "[\"fixture-evidence\"]", ContentHash = Hash,
        };
        var rule = CreateRule(generation, visual, "fixture-rule");
        db.AddRange(generation, visual, line, link, alias, makeAlias, rule);
        return (line, generation, visual, link, alias, makeAlias, rule);
    }

    private static CatalogIdentity CreateIdentity(CatalogManufacturer make, CatalogVehicleType type, string externalId,
        string kind, Guid? parentId = null, string? externalParentId = null) => new()
    {
        Provider = make.Provider, ExternalIdentityId = externalId, Kind = kind, ExternalMakeId = make.ExternalId,
        ManufacturerId = make.Id, ExternalVehicleTypeId = type.ExternalId, VehicleTypeId = type.Id, Name = "Fiktive Identität",
        ParentId = parentId, ExternalParentId = externalParentId, Years = "[2020,2021]", Markets = "[\"DE\"]",
        EvidenceIds = "[\"fixture-evidence\"]", ContentHash = Hash,
    };

    private static CatalogVisualCompatibility CreateRule(CatalogIdentity requested, CatalogIdentity asset, string externalRuleId,
        string? externalAssetIdentityId = null) => new()
    {
        Provider = requested.Provider, ExternalRuleId = externalRuleId, RequestedIdentityId = requested.Id,
        ExternalRequestedIdentityId = requested.ExternalIdentityId, AssetIdentityId = asset.Id,
        ExternalAssetIdentityId = externalAssetIdentityId ?? asset.ExternalIdentityId, Decision = "allow", Rationale = "Fiktiver Beleg",
        ReviewedBy = "fixture-reviewer", ReviewedAt = "2026-12-17", Revision = "fixture-1", ContentHash = Hash,
    };
}
