using CarTrack.Application.Catalog;
using CarTrack.Infrastructure.Persistence;
using CarTrack.VehicleCatalog.Providers.MeterApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

[Collection("MeterApp temporary files")]
public sealed class CatalogCoreStagingTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private const long MakeId = 5290000000L;
    private const long ModelId = 5280000000L;
    public static bool HasReferenceSnapshot => !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CARTRACK_TEST_METERAPP_SNAPSHOT"));
    public static bool HasReferencePair => HasReferenceSnapshot &&
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("CARTRACK_TEST_METERAPP_PREVIOUS_SNAPSHOT"));

    [Fact(Skip = "Set CARTRACK_TEST_METERAPP_SNAPSHOT to a directory with a verified MeterApp manifest and CSV archive.",
        SkipUnless = nameof(HasReferenceSnapshot))]
    public async Task VerifiedReferenceReleaseStagesEveryResource()
    {
        var directory = Environment.GetEnvironmentVariable("CARTRACK_TEST_METERAPP_SNAPSHOT")!;
        await using var manifestFile = File.OpenRead(Path.Combine(directory, "datapackage.json"));
        var manifest = await MeterAppManifest.ReadAsync(manifestFile, CancellationToken);
        await using var archiveFile = File.OpenRead(Path.Combine(directory, "vehicle-db.csv.tar.gz"));
        using var archive = await MeterAppArchive.ExtractAsync(archiveFile, manifest, 2_000_000_000, CancellationToken);
        var snapshot = MeterAppSnapshotReader.ReadGraph(archive, CancellationToken);

        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        var delta = scope.ServiceProvider.GetRequiredService<ICatalogDelta>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);

        var result = await staging.StageAsync(snapshot, CancellationToken);
        var sourceIds = snapshot.Core.Sources.Select(row => row.SourceId).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(snapshot.Evidence.LongCount(row => !sourceIds.Contains(row.SourceId)), result.MissingEvidenceSources);

        // The manifest reader admits only the fixed, verified resource names. No untrusted identifiers are interpolated.
        foreach (var resource in manifest.Resources.Values)
            Assert.Equal(resource.RowCount, await ScalarAsync(db, $"SELECT count(*) FROM pg_temp.cartrack_stage_{resource.Name}"));

        var applied = await delta.ApplyAsync("reference-fixture", 10, CancellationToken);
        Assert.Equal(16, applied.Resources.Count);
        foreach (var (resource, counts) in applied.Resources)
            Assert.Equal(new CatalogChangeCounts(manifest.Resources[resource].RowCount, 0, 0, 0, 0), counts);
        Assert.Equal(manifest.Resources["models"].RowCount, await db.CatalogModels.LongCountAsync(CancellationToken));
        Assert.Equal(manifest.Resources["model_year_sources"].RowCount, await db.CatalogModelYearSources.LongCountAsync(CancellationToken));
        Assert.Equal(manifest.Resources["evidence"].RowCount, await db.CatalogEvidence.LongCountAsync(CancellationToken));
        Assert.Equal(result.MissingEvidenceSources, await db.CatalogEvidence.LongCountAsync(row => row.SourceId == null, CancellationToken));

        await transaction.CommitAsync(CancellationToken);

        if (manifest.Version == "2.155.0")
        {
            var types = await db.CatalogVehicleTypes.Where(type => type.ExternalId == 2).Select(type => type.Id).ToArrayAsync(CancellationToken);
            var search = scope.ServiceProvider.GetRequiredService<ICatalogSearch>();
            var first = await search.SearchAsync("reference-fixture", types,
                new CatalogSearchQuery("audi a4", null, null, null, 1, 1), CancellationToken);
            Assert.Equal("A4", Assert.Single(first.Models).Name);
            var second = await search.SearchAsync("reference-fixture", types,
                new CatalogSearchQuery("audi a4", null, null, null, 2, 1), CancellationToken);
            Assert.Equal(first.Total, second.Total);
            Assert.NotEqual(first.Models[0].Id, Assert.Single(second.Models).Id);
        }
    }

    [Fact(Skip = "Set both CARTRACK_TEST_METERAPP_PREVIOUS_SNAPSHOT and CARTRACK_TEST_METERAPP_SNAPSHOT to verified consecutive releases.",
        SkipUnless = nameof(HasReferencePair))]
    public async Task VerifiedConsecutiveReferenceReleasesApplyLocalDeltasAndPreserveModelIds()
    {
        var previousDirectory = Environment.GetEnvironmentVariable("CARTRACK_TEST_METERAPP_PREVIOUS_SNAPSHOT")!;
        var currentDirectory = Environment.GetEnvironmentVariable("CARTRACK_TEST_METERAPP_SNAPSHOT")!;
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        var delta = scope.ServiceProvider.GetRequiredService<ICatalogDelta>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));

        async Task<(MeterAppManifest Manifest, CatalogDeltaResult Delta)> ApplyReferenceAsync(string directory)
        {
            await using var manifestFile = File.OpenRead(Path.Combine(directory, "datapackage.json"));
            var manifest = await MeterAppManifest.ReadAsync(manifestFile, CancellationToken);
            await using var archiveFile = File.OpenRead(Path.Combine(directory, "vehicle-db.csv.tar.gz"));
            using var archive = await MeterAppArchive.ExtractAsync(archiveFile, manifest, 2_000_000_000, CancellationToken);
            await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);
            await staging.StageAsync(MeterAppSnapshotReader.ReadGraph(archive, CancellationToken), CancellationToken);
            var result = await delta.ApplyAsync("reference-fixture", 10, CancellationToken);
            await transaction.CommitAsync(CancellationToken);
            return (manifest, result);
        }

        var previous = await ApplyReferenceAsync(previousDirectory);
        var previousModels = await db.CatalogModels.AsNoTracking().ToDictionaryAsync(row => (row.ExternalModelId, row.ExternalVehicleTypeId), CancellationToken);
        var current = await ApplyReferenceAsync(currentDirectory);
        var currentModels = await db.CatalogModels.AsNoTracking().ToDictionaryAsync(row => (row.ExternalModelId, row.ExternalVehicleTypeId), CancellationToken);
        foreach (var (resource, counts) in current.Delta.Resources)
            Assert.Equal(current.Manifest.Resources[resource].RowCount, counts.Inserted + counts.Updated + counts.Reactivated + counts.Unchanged);
        foreach (var (key, previousModel) in previousModels)
            Assert.Equal(previousModel.Id, currentModels[key].Id);

        if (previous.Manifest.Version == "2.154.0" && current.Manifest.Version == "2.155.0")
        {
            Assert.Equal(new CatalogChangeCounts(4, 2, 0, 0, 51806), current.Delta.Resources["models"]);
            Assert.Equal(21L, current.Delta.Resources["model_years"].Inserted);
            Assert.Equal(21L, current.Delta.Resources["model_year_markets"].Inserted);
            Assert.Equal(21L, current.Delta.Resources["model_year_sources"].Inserted);
        }

        var repeated = await ApplyReferenceAsync(currentDirectory);
        foreach (var (resource, counts) in repeated.Delta.Resources)
            Assert.Equal(new CatalogChangeCounts(0, 0, 0, 0, repeated.Manifest.Resources[resource].RowCount), counts);
    }

    [Fact]
    public async Task CopiesAllCoreTablesWithinTheImportTransactionAndDropsThemOnCommit()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);

        await staging.StageCoreAsync(CreateSnapshot(), CancellationToken);

        Assert.Equal(1L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_sources"));
        Assert.Equal(2L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_vehicle_types"));
        Assert.Equal(1L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_makes"));
        Assert.Equal(2L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_models"));
        Assert.Equal(2L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_model_years"));
        Assert.Equal(2L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_model_year_sources"));
        Assert.Equal(ModelId, await ScalarAsync(db, "SELECT min(model_id) FROM pg_temp.cartrack_stage_models"));
        Assert.Equal(MakeId, await ScalarAsync(db, "SELECT make_id FROM pg_temp.cartrack_stage_makes"));
        Assert.Equal("Fiktiv ÄÖ", await ScalarAsync(db, "SELECT model_name FROM pg_temp.cartrack_stage_models WHERE vehicle_type_id = 1"));
        Assert.Equal(true, await ScalarAsync(db, "SELECT license_url = '' AND year_basis IS NULL FROM pg_temp.cartrack_stage_sources"));

        await using var otherConnection = new NpgsqlConnection(connectionString);
        await otherConnection.OpenAsync(CancellationToken);
        await using var visibility = new NpgsqlCommand("SELECT to_regclass('cartrack_stage_models') IS NULL", otherConnection);
        Assert.Equal(true, await visibility.ExecuteScalarAsync(CancellationToken));

        await transaction.CommitAsync(CancellationToken);
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_models') IS NULL"));
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('public.cartrack_stage_models') IS NULL"));
    }

    [Fact]
    public async Task StagesAllMarketTablesAlongsideTheCoreAndRetainsMarketConditions()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);
        var snapshot = CreateMarketSnapshot();

        await staging.StageCoreAsync(snapshot.Core, CancellationToken);
        await staging.StageMarketsAsync(snapshot, CancellationToken);

        Assert.Equal(2L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_model_year_markets"));
        Assert.Equal(1L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_market_reviewed_makes"));
        Assert.Equal(2L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_market_line_names"));
        Assert.Equal(2L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_market_offers"));
        Assert.Equal("DE", await ScalarAsync(db, "SELECT market FROM pg_temp.cartrack_stage_model_year_markets WHERE vehicle_type_id = 1"));
        Assert.Equal(MakeId, await ScalarAsync(db, "SELECT make_id FROM pg_temp.cartrack_stage_market_reviewed_makes"));
        Assert.Equal("Fiktiv ÄÖ", await ScalarAsync(db, "SELECT model_name FROM pg_temp.cartrack_stage_market_line_names WHERE line = 1"));
        Assert.Equal("[\"DE\",\"AT\"]", await ScalarAsync(db, "SELECT markets FROM pg_temp.cartrack_stage_market_offers WHERE offer_id = 'offer-a'"));
        Assert.Equal(true, await ScalarAsync(db, "SELECT markets IS NULL AND model_names = '' FROM pg_temp.cartrack_stage_market_offers WHERE offer_id = 'offer-b'"));

        await transaction.CommitAsync(CancellationToken);
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_market_offers') IS NULL"));
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_models') IS NULL"));
    }

    [Theory]
    [InlineData("duplicate_market", PostgresErrorCodes.UniqueViolation)]
    [InlineData("missing_year", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("missing_reviewed_make", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("missing_line_make", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("missing_offer_make", PostgresErrorCodes.ForeignKeyViolation)]
    public async Task InvalidMarketRowsRollBackTheEntireStagingTransaction(string corruption, string sqlState)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        var valid = CreateMarketSnapshot();
        var invalid = corruption switch
        {
            "duplicate_market" => valid with { ModelYearMarkets = [.. valid.ModelYearMarkets, valid.ModelYearMarkets.First()] },
            "missing_year" => valid with { ModelYearMarkets = [valid.ModelYearMarkets.First() with { Year = 1900 }] },
            "missing_reviewed_make" => valid with { ReviewedMakes = [valid.ReviewedMakes.First() with { MakeId = 99 }] },
            "missing_line_make" => valid with { MarketLines = [valid.MarketLines.First() with { MakeId = 99 }] },
            "missing_offer_make" => valid with { MarketOffers = [valid.MarketOffers.First() with { MakeId = 99 }] },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption)),
        };

        await using (var transaction = await db.Database.BeginTransactionAsync(CancellationToken))
        {
            await staging.StageCoreAsync(invalid.Core, CancellationToken);
            var failure = await Assert.ThrowsAsync<PostgresException>(() => staging.StageMarketsAsync(invalid, CancellationToken));
            Assert.Equal(sqlState, failure.SqlState);
            await transaction.RollbackAsync(CancellationToken);
        }
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_market_offers') IS NULL"));
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_models') IS NULL"));

        await using var retry = await db.Database.BeginTransactionAsync(CancellationToken);
        await staging.StageCoreAsync(valid.Core, CancellationToken);
        await staging.StageMarketsAsync(valid, CancellationToken);
        Assert.Equal(2L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_market_offers"));
        await retry.CommitAsync(CancellationToken);
    }

    [Fact]
    public async Task StagesIdentityHierarchyLinksAliasesAndCompatibilityWithOriginalConditions()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);
        var snapshot = CreateIdentitySnapshot();

        await staging.StageCoreAsync(snapshot.Core, CancellationToken);
        await staging.StageMarketsAsync(snapshot, CancellationToken);
        await staging.StageIdentitiesAsync(snapshot, CancellationToken);

        Assert.Equal(4L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_identities"));
        Assert.Equal("line", await ScalarAsync(db, "SELECT parent_id FROM pg_temp.cartrack_stage_identities WHERE identity_id = 'generation'"));
        Assert.Equal("[2020,2021]", await ScalarAsync(db, "SELECT years FROM pg_temp.cartrack_stage_identities WHERE identity_id = 'generation'"));
        Assert.Equal("[\"evidence-a\"]", await ScalarAsync(db, "SELECT evidence_ids FROM pg_temp.cartrack_stage_identity_links"));
        Assert.Equal("Fiktiver Alias", await ScalarAsync(db, "SELECT text FROM pg_temp.cartrack_stage_identity_aliases"));
        Assert.Equal(MakeId, await ScalarAsync(db, "SELECT make_id FROM pg_temp.cartrack_stage_make_aliases"));
        Assert.Equal("visual-b", await ScalarAsync(db, "SELECT asset_identity_id FROM pg_temp.cartrack_stage_visual_compatibility"));

        await transaction.CommitAsync(CancellationToken);
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_identities') IS NULL"));
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_models') IS NULL"));
    }

    [Theory]
    [InlineData("missing_parent")]
    [InlineData("self_parent")]
    [InlineData("parent_cycle")]
    public async Task RejectsMissingOrCyclicIdentityParents(string corruption)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        var valid = CreateIdentitySnapshot();
        var identities = valid.Identities.ToArray();
        identities[0] = identities[0] with { ParentId = corruption == "missing_parent" ? "missing" : "generation" };
        if (corruption == "parent_cycle")
        {
            identities[0] = identities[0] with { ParentId = "line" };
            identities[1] = identities[1] with { ParentId = "generation" };
        }

        await using (var transaction = await db.Database.BeginTransactionAsync(CancellationToken))
        {
            await staging.StageCoreAsync(valid.Core, CancellationToken);
            await Assert.ThrowsAsync<InvalidDataException>(() => staging.StageIdentitiesAsync(valid with { Identities = identities }, CancellationToken));
            await transaction.RollbackAsync(CancellationToken);
        }
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_identities') IS NULL"));
    }

    [Theory]
    [InlineData("duplicate_identity", PostgresErrorCodes.UniqueViolation)]
    [InlineData("missing_identity_link", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("wrong_identity_type", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("missing_model_year", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("missing_alias_identity", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("missing_alias_make", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("missing_visual_asset", PostgresErrorCodes.ForeignKeyViolation)]
    public async Task InvalidIdentityReferencesRollBackTheImportStagingTransaction(string corruption, string sqlState)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        var valid = CreateIdentitySnapshot();
        var invalid = corruption switch
        {
            "duplicate_identity" => valid with { Identities = [.. valid.Identities, valid.Identities.First()] },
            "missing_identity_link" => valid with { IdentityLinks = [valid.IdentityLinks.First() with { IdentityId = "missing" }] },
            "wrong_identity_type" => valid with { IdentityLinks = [valid.IdentityLinks.First() with { Year = 2021, VehicleTypeId = 2 }] },
            "missing_model_year" => valid with { IdentityLinks = [valid.IdentityLinks.First() with { Year = 1900 }] },
            "missing_alias_identity" => valid with { IdentityAliases = [valid.IdentityAliases.First() with { IdentityId = "missing" }] },
            "missing_alias_make" => valid with { MakeAliases = [valid.MakeAliases.First() with { MakeId = 99 }] },
            "missing_visual_asset" => valid with { VisualCompatibility = [valid.VisualCompatibility.First() with { AssetIdentityId = "missing" }] },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption)),
        };

        await using (var transaction = await db.Database.BeginTransactionAsync(CancellationToken))
        {
            await staging.StageCoreAsync(invalid.Core, CancellationToken);
            await staging.StageMarketsAsync(invalid, CancellationToken);
            var failure = await Assert.ThrowsAsync<PostgresException>(() => staging.StageIdentitiesAsync(invalid, CancellationToken));
            Assert.Equal(sqlState, failure.SqlState);
            await transaction.RollbackAsync(CancellationToken);
        }
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_identities') IS NULL"));
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_market_offers') IS NULL"));
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_models') IS NULL"));

        await using var retry = await db.Database.BeginTransactionAsync(CancellationToken);
        await staging.StageCoreAsync(valid.Core, CancellationToken);
        await staging.StageMarketsAsync(valid, CancellationToken);
        await staging.StageIdentitiesAsync(valid, CancellationToken);
        Assert.Equal(4L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_identities"));
        await retry.CommitAsync(CancellationToken);
    }

    [Fact]
    public async Task FullStagingPreservesEvidenceWithMissingSourceMetadataAndResolvesKnownSources()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);

        var result = await staging.StageAsync(CreateEvidenceSnapshot(), CancellationToken);
        Assert.Equal(1L, result.MissingEvidenceSources);
        Assert.Equal(2L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_evidence"));
        Assert.Equal("fictional-source", await ScalarAsync(db, "SELECT resolved_source_id FROM pg_temp.cartrack_stage_evidence WHERE evidence_id = 'evidence-a'"));
        Assert.Equal(true, await ScalarAsync(db, "SELECT source_id = 'missing-source' AND resolved_source_id IS NULL FROM pg_temp.cartrack_stage_evidence WHERE evidence_id = 'evidence-b'"));
        Assert.Equal("https://example.invalid/evidence-b", await ScalarAsync(db, "SELECT url FROM pg_temp.cartrack_stage_evidence WHERE evidence_id = 'evidence-b'"));
        Assert.Equal(1L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_sources"));

        await transaction.CommitAsync(CancellationToken);
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_evidence') IS NULL"));
    }

    [Theory]
    [InlineData("identity")]
    [InlineData("identity_link")]
    [InlineData("identity_alias")]
    [InlineData("make_alias")]
    [InlineData("visual_compatibility")]
    public async Task MissingEvidenceReferencesRejectTheEntireGraph(string resource)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        var valid = CreateEvidenceSnapshot();
        const string missing = "[\"unknown-evidence\"]";
        var invalid = resource switch
        {
            "identity" => valid with { Identities = valid.Identities.Select(row => row with { Conditions = row.Conditions with { EvidenceIds = missing } }) },
            "identity_link" => valid with { IdentityLinks = valid.IdentityLinks.Select(row => row with { EvidenceIds = missing }) },
            "identity_alias" => valid with { IdentityAliases = valid.IdentityAliases.Select(row => row with { Conditions = row.Conditions with { EvidenceIds = missing } }) },
            "make_alias" => valid with { MakeAliases = valid.MakeAliases.Select(row => row with { Conditions = row.Conditions with { EvidenceIds = missing } }) },
            "visual_compatibility" => valid with { VisualCompatibility = valid.VisualCompatibility.Select(row => row with { Conditions = row.Conditions with { EvidenceIds = missing } }) },
            _ => throw new ArgumentOutOfRangeException(nameof(resource)),
        };

        await using (var transaction = await db.Database.BeginTransactionAsync(CancellationToken))
        {
            await Assert.ThrowsAsync<InvalidDataException>(() => staging.StageAsync(invalid, CancellationToken));
            await transaction.RollbackAsync(CancellationToken);
        }
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_evidence') IS NULL"));
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_models') IS NULL"));

        await using var retry = await db.Database.BeginTransactionAsync(CancellationToken);
        Assert.Equal(1L, (await staging.StageAsync(valid, CancellationToken)).MissingEvidenceSources);
        await retry.CommitAsync(CancellationToken);
    }

    [Fact]
    public async Task DuplicateEvidenceIdIsRejected()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        var snapshot = CreateEvidenceSnapshot();
        await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);
        var duplicate = snapshot with { Evidence = [.. snapshot.Evidence, snapshot.Evidence.First()] };
        var failure = await Assert.ThrowsAsync<PostgresException>(() => staging.StageAsync(duplicate, CancellationToken));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, failure.SqlState);
        await transaction.RollbackAsync(CancellationToken);
    }

    [Theory]
    [InlineData("duplicate_model", PostgresErrorCodes.UniqueViolation)]
    [InlineData("missing_make", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("missing_type", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("year_wrong_make", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("year_wrong_type", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("missing_source", PostgresErrorCodes.ForeignKeyViolation)]
    [InlineData("source_wrong_year", PostgresErrorCodes.ForeignKeyViolation)]
    public async Task RejectsInvalidSourceKeysAndRollsBackStaging(string corruption, string sqlState)
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        var valid = CreateSnapshot();
        var invalid = corruption switch
        {
            "duplicate_model" => valid with { Models = [.. valid.Models, valid.Models.First()] },
            "missing_make" => valid with { Models = [valid.Models.First() with { MakeId = 99 }] },
            "missing_type" => valid with { Models = [valid.Models.First() with { VehicleTypeId = 99 }] },
            "year_wrong_make" => valid with { ModelYears = [valid.ModelYears.First() with { MakeId = 99 }] },
            "year_wrong_type" => valid with { ModelYears = [valid.ModelYears.First() with { VehicleTypeId = 99 }] },
            "missing_source" => valid with { ModelYearSources = [valid.ModelYearSources.First() with { SourceId = "missing" }] },
            "source_wrong_year" => valid with { ModelYearSources = [valid.ModelYearSources.First() with { Year = 1900 }] },
            _ => throw new ArgumentOutOfRangeException(nameof(corruption)),
        };

        await using (var transaction = await db.Database.BeginTransactionAsync(CancellationToken))
        {
            var failure = await Assert.ThrowsAsync<PostgresException>(() => staging.StageCoreAsync(invalid, CancellationToken));
            Assert.Equal(sqlState, failure.SqlState);
            await transaction.RollbackAsync(CancellationToken);
        }
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_models') IS NULL"));

        await using var retry = await db.Database.BeginTransactionAsync(CancellationToken);
        await staging.StageCoreAsync(valid, CancellationToken);
        Assert.Equal(2L, await ScalarAsync(db, "SELECT count(*) FROM pg_temp.cartrack_stage_models"));
        await retry.CommitAsync(CancellationToken);
    }

    [Fact]
    public async Task RequiresTheDatabasePhaseAndAnActiveTransaction()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => staging.StageCoreAsync(CreateSnapshot(), CancellationToken));
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(() => staging.StageCoreAsync(CreateSnapshot(), CancellationToken));
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_models') IS NULL"));
    }

    [Fact]
    public async Task CancellationDuringCopyRollsBackAllStagingTables()
    {
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var client = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));
        using var cancelled = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken);
        var valid = CreateSnapshot();

        IEnumerable<CatalogModelRow> CancelDuringModels()
        {
            yield return valid.Models.First();
            cancelled.Cancel();
            yield return valid.Models.Last();
        }

        await using (var transaction = await db.Database.BeginTransactionAsync(CancellationToken))
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                staging.StageCoreAsync(valid with { Models = CancelDuringModels() }, cancelled.Token));
            await transaction.RollbackAsync(CancellationToken);
        }
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_sources') IS NULL"));
        Assert.Equal(true, await ScalarAsync(db, "SELECT to_regclass('pg_temp.cartrack_stage_models') IS NULL"));
    }

    private static CatalogCoreSnapshot CreateSnapshot() => new(
        [new CatalogSourceRow("fictional-source", "Testquelle", "https://example.invalid/source", "Test License",
            string.Empty, "World", "Testdaten", "2026-12-17", null, 2020, 2022, null)],
        [new CatalogVehicleTypeRow(1, "Fiktiver Typ A"), new CatalogVehicleTypeRow(2, "Fiktiver Typ B")],
        [new CatalogManufacturerRow(MakeId, "Fiktiver Hersteller")],
        [new CatalogModelRow(ModelId, 1, MakeId, "Fiktiver Hersteller", "Fiktiv ÄÖ", 2020, 2020, 1),
            new CatalogModelRow(ModelId, 2, MakeId, "Fiktiver Hersteller", "Fiktiv B", 2021, 2021, 1)],
        [new CatalogModelYearRow(2020, ModelId, 1, MakeId), new CatalogModelYearRow(2021, ModelId, 2, MakeId)],
        [new CatalogModelYearSourceRow(2020, ModelId, 1, "fictional-source"), new CatalogModelYearSourceRow(2021, ModelId, 2, "fictional-source")]);

    private static CatalogGraphSnapshot CreateMarketSnapshot() => new(CreateSnapshot(),
        [new CatalogModelYearMarketRow(2020, ModelId, 1, "DE"), new CatalogModelYearMarketRow(2021, ModelId, 2, "AT")],
        [new CatalogReviewedMakeRow(MakeId, 2020, 2022, "2026-12-17")],
        [new CatalogMarketLineRow(MakeId, 1, "Fiktiv ÄÖ"), new CatalogMarketLineRow(MakeId, 2, "Fiktiv B")],
        [new CatalogMarketOfferRow("offer-a", MakeId, 2020, 2022, "[\"DE\",\"AT\"]", "[\"Fiktiv ÄÖ\"]"),
            new CatalogMarketOfferRow("offer-b", MakeId, 2021, 2022, null, string.Empty)],
        [], [], [], [], [], []);

    private static CatalogGraphSnapshot CreateIdentitySnapshot()
    {
        var conditions = new CatalogIdentityConditions("[2020,2021]", "[\"DE\"]", "catalog-year", null, "[\"evidence-a\"]");
        var line = new CatalogIdentityRow("line", "line", MakeId, 1, "Fiktive Linie", string.Empty, null, null,
            "[\"Fiktive Linie\"]", null, null, null, conditions);
        var generation = line with { IdentityId = "generation", Kind = "generation", ParentId = "line", Name = "Fiktive Generation" };
        var visual = generation with { IdentityId = "visual-a", Kind = "visual", ParentId = "generation", Name = "Fiktive Form A" };
        return CreateMarketSnapshot() with
        {
            Identities = [generation, line, visual, visual with { IdentityId = "visual-b", Name = "Fiktive Form B" }],
            IdentityLinks = [new CatalogIdentityLinkRow("generation", 2020, ModelId, 1, MakeId, "describes", "[\"evidence-a\"]")],
            IdentityAliases = [new CatalogIdentityAliasRow(1, "Fiktiver Alias", "generation", "alternate", conditions)],
            MakeAliases = [new CatalogMakeAliasRow(2, "Fiktiver Herstelleralias", MakeId, conditions)],
            VisualCompatibility = [new CatalogVisualCompatibilityRow("rule-a", "visual-a", "visual-b", "allow", "Fiktiver Beleg", "fixture-reviewer",
                "2026-12-17", "fixture-1", conditions)],
        };
    }

    private static CatalogGraphSnapshot CreateEvidenceSnapshot()
    {
        var graph = CreateIdentitySnapshot();
        return graph with
        {
            Evidence =
            [
                new CatalogEvidenceRow("evidence-a", "fictional-source", "https://example.invalid/evidence-a", "2026-12-17", "Fiktiver Beleg A"),
                new CatalogEvidenceRow("evidence-b", "missing-source", "https://example.invalid/evidence-b", "2026-12-17", "Fiktiver Beleg B"),
            ],
            IdentityLinks = graph.IdentityLinks.Select(row => row with { EvidenceIds = "[\"evidence-a\",\"evidence-b\"]" }),
        };
    }

    private static async Task<object?> ScalarAsync(CarTrackDbContext db, string sql)
    {
        await using var command = new NpgsqlCommand(sql, (NpgsqlConnection)db.Database.GetDbConnection(),
            (NpgsqlTransaction?)db.Database.CurrentTransaction?.GetDbTransaction());
        return await command.ExecuteScalarAsync(CancellationToken);
    }
}
