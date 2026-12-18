using CarTrack.Application.Catalog;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class CatalogCoreStagingTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;
    private const long MakeId = 5290000000L;
    private const long ModelId = 5280000000L;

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

    private static async Task<object?> ScalarAsync(CarTrackDbContext db, string sql)
    {
        await using var command = new NpgsqlCommand(sql, (NpgsqlConnection)db.Database.GetDbConnection(),
            (NpgsqlTransaction?)db.Database.CurrentTransaction?.GetDbTransaction());
        return await command.ExecuteScalarAsync(CancellationToken);
    }
}
