using CarTrack.Application.Catalog;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class CatalogDeltaTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private const string Provider = "fictional-provider";
    private const long MakeA = 5280000000L;
    private const long MakeB = 5280000001L;
    private const long MakeC = 5280000002L;
    private const long ModelA = 5290000000L;
    private const long ModelB = 5290000001L;
    private const long ModelC = 5290000002L;

    [Fact]
    public async Task RepeatedSnapshotsPreserveIdsAndOnlyWriteChangesRetirementsAndReactivations()
    {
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
        var first = CreateSnapshot();
        var firstResult = await ApplyAsync(db, staging, delta, first);
        Assert.Equal(new CatalogChangeCounts(2, 0, 0, 0, 0), firstResult.Resources["models"]);
        Assert.Equal(2, await db.CatalogModels.CountAsync(CancellationToken));
        var originalModels = await db.CatalogModels.AsNoTracking().ToDictionaryAsync(row => row.ExternalModelId, CancellationToken);
        var originalYears = await db.CatalogModelYears.AsNoTracking().ToDictionaryAsync(row => row.ExternalModelId, CancellationToken);
        Assert.All(originalModels.Values, model => Assert.Equal(7, model.Id.Version));
        var originalXmin = await ModelXminAsync(db);

        var repeatResult = await ApplyAsync(db, staging, delta, first);
        Assert.Equal(new CatalogChangeCounts(0, 0, 0, 0, 2), repeatResult.Resources["models"]);
        Assert.Equal(originalXmin, await ModelXminAsync(db));

        var second = CreateSnapshot(replaceSecond: true, modelAName: "Fiktiv ÄÖ updated");
        var secondResult = await ApplyAsync(db, staging, delta, second);
        Assert.Equal(new CatalogChangeCounts(1, 1, 1, 0, 0), secondResult.Resources["models"]);
        Assert.Equal(new CatalogChangeCounts(1, 0, 1, 0, 1), secondResult.Resources["makes"]);
        var changed = await db.CatalogModels.AsNoTracking().ToDictionaryAsync(row => row.ExternalModelId, CancellationToken);
        Assert.Equal(originalModels[ModelA].Id, changed[ModelA].Id);
        Assert.Equal("Fiktiv ÄÖ updated", changed[ModelA].Name);
        Assert.False(changed[ModelB].IsActive);
        Assert.True(changed[ModelC].IsActive);
        var retiredYear = await db.CatalogModelYears.AsNoTracking().SingleAsync(row => row.Id == originalYears[ModelB].Id, CancellationToken);
        Assert.False(retiredYear.IsActive);
        Assert.True(await db.CatalogModelYearSources.AnyAsync(row => row.ModelYearId == retiredYear.Id && !row.IsActive, CancellationToken));

        var third = CreateSnapshot(modelAName: "Fiktiv ÄÖ updated");
        var thirdResult = await ApplyAsync(db, staging, delta, third);
        Assert.Equal(new CatalogChangeCounts(0, 0, 1, 1, 1), thirdResult.Resources["models"]);
        var reactivated = await db.CatalogModels.AsNoTracking().SingleAsync(row => row.ExternalModelId == ModelB, CancellationToken);
        Assert.Equal(originalModels[ModelB].Id, reactivated.Id);
        Assert.True(reactivated.IsActive);
        Assert.True(await db.CatalogModelYears.AnyAsync(row => row.Id == originalYears[ModelB].Id && row.IsActive, CancellationToken));
    }

    [Fact]
    public async Task RetirementLimitRejectsEntireDeltaEvenWhenNewRecordsWouldReplaceMissingOnes()
    {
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
        await ApplyAsync(db, staging, delta, CreateSnapshot());

        var failure = await Assert.ThrowsAsync<CatalogRetirementLimitExceededException>(() =>
            ApplyAsync(db, staging, delta, CreateSnapshot(replaceSecond: true, modelAName: "Changed"), 10));
        Assert.Equal(3, failure.Violations.Count);
        Assert.All(failure.Violations, violation => Assert.Equal(new CatalogRetirementCount(2, 1), violation.Count));
        Assert.Equal(2, await db.CatalogModels.CountAsync(CancellationToken));
        Assert.Equal(2, await db.CatalogModels.CountAsync(row => row.IsActive, CancellationToken));
        Assert.Equal("Fiktiv ÄÖ", await db.CatalogModels.Where(row => row.ExternalModelId == ModelA).Select(row => row.Name).SingleAsync(CancellationToken));
        Assert.False(await db.CatalogModels.AnyAsync(row => row.ExternalModelId == ModelC, CancellationToken));
    }

    [Fact]
    public async Task ConflictingManufacturerForAnExistingExternalModelKeyDoesNotReassignIt()
    {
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
        var initial = CreateSnapshot();
        await ApplyAsync(db, staging, delta, initial);
        var conflicting = initial with
        {
            Models = initial.Models.Select(row => row.ModelId == ModelA ? row with { MakeId = MakeB, MakeName = "Fiktiv B" } : row),
            ModelYears = initial.ModelYears.Select(row => row.ModelId == ModelA ? row with { MakeId = MakeB } : row),
        };

        var failure = await Assert.ThrowsAsync<CatalogIdentityConflictException>(() => ApplyAsync(db, staging, delta, conflicting));
        Assert.Equal("models", failure.ResourceName);
        Assert.Equal(MakeA, await db.CatalogModels.Where(row => row.ExternalModelId == ModelA).Select(row => row.ExternalMakeId).SingleAsync(CancellationToken));
    }

    [Fact]
    public async Task ProviderIsolationAndCanonicalJsonKeepEquivalentRowsUnchangedButDistinguishMissingAndEmptyValues()
    {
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
        var initial = CreateSnapshot();
        await ApplyAsync(db, staging, delta, initial);
        var equivalent = initial with { Sources = [initial.Sources.First() with { Markets = "[ \"DE\", \"AT\" ]" }] };
        Assert.Equal(1, (await ApplyAsync(db, staging, delta, equivalent)).Resources["sources"].Unchanged);
        var other = await ApplyAsync(db, staging, delta, initial, provider: "other-provider");
        Assert.Equal(2, other.Resources["models"].Inserted);

        var missing = initial with { Sources = [initial.Sources.First() with { Markets = null }] };
        var empty = initial with { Sources = [initial.Sources.First() with { Markets = string.Empty }] };
        Assert.Equal(1, (await ApplyAsync(db, staging, delta, missing)).Resources["sources"].Updated);
        Assert.Equal(1, (await ApplyAsync(db, staging, delta, empty)).Resources["sources"].Updated);
        Assert.Equal(string.Empty, await db.CatalogSources.Where(row => row.Provider == Provider).Select(row => row.Markets).SingleAsync(CancellationToken));
        Assert.Equal("[\"DE\",\"AT\"]", await db.CatalogSources.Where(row => row.Provider == "other-provider").Select(row => row.Markets).SingleAsync(CancellationToken));
    }

    [Fact]
    public async Task IncompleteFirstCatalogCannotBeApplied()
    {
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
        var initial = CreateSnapshot();
        await Assert.ThrowsAsync<InvalidDataException>(() => ApplyAsync(db, staging, delta, initial with { ModelYearSources = [] }));
        Assert.Equal(0, await db.CatalogModels.CountAsync(CancellationToken));
    }

    [Fact]
    public async Task FullGraphReconcilesAliasesMarketsHierarchyAndPreviouslyUnresolvedEvidence()
    {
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
        var first = CreateGraph();
        var initial = await ApplyGraphAsync(db, staging, delta, first);
        Assert.Equal(16, initial.Resources.Count);
        Assert.Equal(new CatalogChangeCounts(2, 0, 0, 0, 0), initial.Resources["identities"]);
        var parent = await db.CatalogIdentities.AsNoTracking().SingleAsync(row => row.ExternalIdentityId == "line", CancellationToken);
        var generation = await db.CatalogIdentities.AsNoTracking().SingleAsync(row => row.ExternalIdentityId == "generation", CancellationToken);
        Assert.Equal(parent.Id, generation.ParentId);
        var alias = await db.CatalogIdentityAliases.AsNoTracking().SingleAsync(CancellationToken);
        var evidence = await db.CatalogEvidence.AsNoTracking().SingleAsync(row => row.ExternalEvidenceId == "evidence-b", CancellationToken);
        Assert.False(evidence.HasSourceMetadata);

        var source = first.Core.Sources.First() with { SourceId = "missing-source", Name = "Später belegte Testquelle" };
        var second = first with
        {
            Core = first.Core with { Sources = [.. first.Core.Sources, source] },
            Identities = first.Identities.Select(row => row.IdentityId == "generation" ? row with { Name = "Aktualisierte Generation" } : row),
            IdentityAliases = [],
            ModelYearMarkets = [first.ModelYearMarkets.First()],
            MarketOffers = first.MarketOffers.Select(row => row with { YearTo = 2022 }),
        };
        var changed = await ApplyGraphAsync(db, staging, delta, second);
        Assert.Equal(new CatalogChangeCounts(0, 1, 0, 0, 1), changed.Resources["identities"]);
        Assert.Equal(new CatalogChangeCounts(0, 0, 1, 0, 0), changed.Resources["identity_aliases"]);
        Assert.Equal(new CatalogChangeCounts(0, 0, 1, 0, 1), changed.Resources["model_year_markets"]);
        Assert.Equal(new CatalogChangeCounts(0, 1, 0, 0, 0), changed.Resources["market_offers"]);
        Assert.Equal(new CatalogChangeCounts(0, 1, 0, 0, 1), changed.Resources["evidence"]);
        var resolved = await db.CatalogEvidence.AsNoTracking().SingleAsync(row => row.Id == evidence.Id, CancellationToken);
        Assert.True(resolved.HasSourceMetadata);
        Assert.Equal("missing-source", resolved.ExternalSourceId);
        Assert.Equal(generation.Id, (await db.CatalogIdentities.AsNoTracking().SingleAsync(row => row.ExternalIdentityId == "generation", CancellationToken)).Id);

        var third = second with { IdentityAliases = first.IdentityAliases, ModelYearMarkets = first.ModelYearMarkets };
        var reactivated = await ApplyGraphAsync(db, staging, delta, third);
        Assert.Equal(1, reactivated.Resources["identity_aliases"].Reactivated);
        Assert.Equal(1, reactivated.Resources["model_year_markets"].Reactivated);
        Assert.True(await db.CatalogIdentityAliases.AnyAsync(row => row.Id == alias.Id && row.IsActive, CancellationToken));
        var repeat = await ApplyGraphAsync(db, staging, delta, third);
        Assert.All(repeat.Resources.Values, counts => Assert.Equal(0, counts.Inserted + counts.Updated + counts.Retired + counts.Reactivated));

        var missingAgain = third with { Core = first.Core };
        await ApplyGraphAsync(db, staging, delta, missingAgain);
        Assert.Equal(resolved.SourceId, (await db.CatalogEvidence.AsNoTracking().SingleAsync(row => row.Id == evidence.Id, CancellationToken)).SourceId);
        Assert.True(await db.CatalogSources.AnyAsync(row => row.Id == resolved.SourceId && !row.IsActive, CancellationToken));
    }

    [Fact]
    public async Task IdentityKeyConflictDoesNotApplyUnrelatedCoreChanges()
    {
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
        var first = CreateGraph();
        await ApplyGraphAsync(db, staging, delta, first);
        var invalid = first with
        {
            Core = CreateSnapshot(modelAName: "Unrelated change"),
            Identities = first.Identities.Select(row => row.IdentityId == "generation" ? row with { Kind = "visual" } : row),
        };
        var failure = await Assert.ThrowsAsync<CatalogIdentityConflictException>(() => ApplyGraphAsync(db, staging, delta, invalid));
        Assert.Equal("identities", failure.ResourceName);
        Assert.Equal("Fiktiv ÄÖ", await db.CatalogModels.Where(row => row.ExternalModelId == ModelA).Select(row => row.Name).SingleAsync(CancellationToken));
    }

    [Fact]
    public async Task FailureDuringLateGraphMergeRollsBackEarlierCoreAndMarketInserts()
    {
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
        var graph = CreateGraph();
        await using (var transaction = await db.Database.BeginTransactionAsync(CancellationToken))
        {
            await staging.StageAsync(graph, CancellationToken);
            // Deliberately corrupt a late staged field after staging to exercise transaction rollback during merge.
            await db.Database.ExecuteSqlRawAsync("UPDATE pg_temp.cartrack_stage_visual_compatibility SET markets = 'invalid'", CancellationToken);
            var failure = await Assert.ThrowsAsync<PostgresException>(() => delta.ApplyAsync(Provider, 100, CancellationToken));
            Assert.Equal(PostgresErrorCodes.InvalidTextRepresentation, failure.SqlState);
            await transaction.RollbackAsync(CancellationToken);
        }
        Assert.Equal(0, await db.CatalogModels.CountAsync(CancellationToken));
        Assert.Equal(0, await db.CatalogMarketOffers.CountAsync(CancellationToken));
        Assert.Equal(0, await db.CatalogEvidence.CountAsync(CancellationToken));
        Assert.Equal(0, await db.CatalogIdentities.CountAsync(CancellationToken));
        Assert.Equal(2, (await ApplyGraphAsync(db, staging, delta, graph)).Resources["identities"].Inserted);
    }

    private static async Task<CatalogDeltaResult> ApplyAsync(CarTrackDbContext db, ICatalogStaging staging, ICatalogDelta delta,
        CatalogCoreSnapshot snapshot, decimal limit = 100, string provider = Provider)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);
        await staging.StageCoreAsync(snapshot, CancellationToken);
        var result = await delta.ApplyCoreAsync(provider, limit, CancellationToken);
        await transaction.CommitAsync(CancellationToken);
        return result;
    }

    private static async Task<CatalogDeltaResult> ApplyGraphAsync(CarTrackDbContext db, ICatalogStaging staging, ICatalogDelta delta,
        CatalogGraphSnapshot graph)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);
        await staging.StageAsync(graph, CancellationToken);
        var result = await delta.ApplyAsync(Provider, 100, CancellationToken);
        await transaction.CommitAsync(CancellationToken);
        return result;
    }

    private static async Task<string> ModelXminAsync(CarTrackDbContext db)
    {
        await using var command = new NpgsqlCommand("""
            SELECT xmin::text FROM public."CatalogModels" WHERE "Provider" = @provider AND "ExternalModelId" = @model
            """, (NpgsqlConnection)db.Database.GetDbConnection());
        command.Parameters.AddWithValue("provider", Provider);
        command.Parameters.AddWithValue("model", ModelA);
        return Assert.IsType<string>(await command.ExecuteScalarAsync(CancellationToken));
    }

    private static CatalogCoreSnapshot CreateSnapshot(bool replaceSecond = false, string modelAName = "Fiktiv ÄÖ")
    {
        var secondMake = replaceSecond ? MakeC : MakeB;
        var secondModel = replaceSecond ? ModelC : ModelB;
        var secondName = replaceSecond ? "Fiktiv C" : "Fiktiv B";
        return new CatalogCoreSnapshot(
            [new CatalogSourceRow("fixture-source", "Fiktive Quelle", "https://example.invalid/source", "Fixture license", null,
                "World", "Fiktive Daten", "2026-12-17", null, 2020, 2021, "[\"DE\",\"AT\"]")],
            [new CatalogVehicleTypeRow(1, "Fiktiver Typ")],
            [new CatalogManufacturerRow(MakeA, "Fiktiv A"), new CatalogManufacturerRow(secondMake, secondName)],
            [new CatalogModelRow(ModelA, 1, MakeA, "Fiktiv A", modelAName, 2020, 2020, 1),
                new CatalogModelRow(secondModel, 1, secondMake, secondName, secondName, 2021, 2021, 1)],
            [new CatalogModelYearRow(2020, ModelA, 1, MakeA), new CatalogModelYearRow(2021, secondModel, 1, secondMake)],
            [new CatalogModelYearSourceRow(2020, ModelA, 1, "fixture-source"), new CatalogModelYearSourceRow(2021, secondModel, 1, "fixture-source")]);
    }

    private static CatalogGraphSnapshot CreateGraph()
    {
        var conditions = new CatalogIdentityConditions("[2020,2021]", "[\"DE\"]", "catalog-year", null, "[\"evidence-a\",\"evidence-b\"]");
        var line = new CatalogIdentityRow("line", "line", MakeA, 1, "Fiktive Linie", string.Empty, null, null,
            "[\"Fiktive Linie\"]", null, null, null, conditions);
        var generation = line with { IdentityId = "generation", Kind = "generation", Name = "Fiktive Generation", ParentId = "line" };
        return new CatalogGraphSnapshot(CreateSnapshot(),
            [new CatalogModelYearMarketRow(2020, ModelA, 1, "DE"), new CatalogModelYearMarketRow(2021, ModelB, 1, "AT")],
            [new CatalogReviewedMakeRow(MakeA, 2020, 2021, "2026-12-17")],
            [new CatalogMarketLineRow(MakeA, 1, "Fiktiv ÄÖ")],
            [new CatalogMarketOfferRow("fixture-offer", MakeA, 2020, 2021, "[\"DE\"]", "[\"Fiktiv ÄÖ\"]")],
            [generation, line],
            [new CatalogIdentityLinkRow("generation", 2020, ModelA, 1, MakeA, "describes", "[\"evidence-a\",\"evidence-b\"]")],
            [new CatalogIdentityAliasRow(1, "Fiktiver Alias", "generation", "alternate", conditions)],
            [new CatalogMakeAliasRow(1, "Fiktiver Herstelleralias", MakeA, conditions)],
            [new CatalogVisualCompatibilityRow("rule-a", "generation", "line", "allow", "Fiktiver Beleg", "fixture-reviewer", "2026-12-17", "fixture-1", conditions)],
            [new CatalogEvidenceRow("evidence-a", "fixture-source", "https://example.invalid/evidence-a", "2026-12-17", "Fiktiv A"),
                new CatalogEvidenceRow("evidence-b", "missing-source", "https://example.invalid/evidence-b", "2026-12-17", "Fiktiv B")]);
    }
}
