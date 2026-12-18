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

    private static async Task<CatalogDeltaResult> ApplyAsync(CarTrackDbContext db, ICatalogStaging staging, ICatalogDelta delta,
        CatalogCoreSnapshot snapshot, decimal limit = 100, string provider = Provider)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(CancellationToken);
        await staging.StageCoreAsync(snapshot, CancellationToken);
        var result = await delta.ApplyCoreAsync(provider, limit, CancellationToken);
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
}
