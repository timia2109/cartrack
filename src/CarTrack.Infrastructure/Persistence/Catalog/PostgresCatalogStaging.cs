using CarTrack.Application.Catalog;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace CarTrack.Infrastructure.Persistence.Catalog;

public sealed class PostgresCatalogStaging(CarTrackDbContext db, CatalogImportLease lease) : ICatalogStaging
{
    public async Task StageCoreAsync(CatalogCoreSnapshot snapshot, CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Catalog staging requires an active import transaction.");

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TEMP TABLE cartrack_stage_sources (
                source_id text PRIMARY KEY,
                source_name text NOT NULL,
                source_url text NOT NULL,
                license text NOT NULL,
                license_url text,
                region text NOT NULL,
                description text NOT NULL,
                retrieved_at text NOT NULL,
                year_basis text,
                year_from bigint NOT NULL,
                year_to bigint NOT NULL,
                markets text
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_vehicle_types (
                vehicle_type_id bigint PRIMARY KEY,
                vehicle_type_name text NOT NULL
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_makes (
                make_id bigint PRIMARY KEY,
                make_name text NOT NULL
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_models (
                model_id bigint NOT NULL,
                vehicle_type_id bigint NOT NULL REFERENCES pg_temp.cartrack_stage_vehicle_types (vehicle_type_id),
                make_id bigint NOT NULL REFERENCES pg_temp.cartrack_stage_makes (make_id),
                make_name text NOT NULL,
                model_name text NOT NULL,
                first_year bigint NOT NULL,
                last_year bigint NOT NULL,
                year_count bigint NOT NULL,
                PRIMARY KEY (model_id, vehicle_type_id),
                UNIQUE (model_id, vehicle_type_id, make_id)
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_model_years (
                year bigint NOT NULL,
                model_id bigint NOT NULL,
                vehicle_type_id bigint NOT NULL,
                make_id bigint NOT NULL,
                PRIMARY KEY (year, model_id, vehicle_type_id),
                FOREIGN KEY (model_id, vehicle_type_id, make_id)
                    REFERENCES pg_temp.cartrack_stage_models (model_id, vehicle_type_id, make_id)
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_model_year_sources (
                year bigint NOT NULL,
                model_id bigint NOT NULL,
                vehicle_type_id bigint NOT NULL,
                source_id text NOT NULL REFERENCES pg_temp.cartrack_stage_sources (source_id),
                PRIMARY KEY (year, model_id, vehicle_type_id, source_id),
                FOREIGN KEY (year, model_id, vehicle_type_id)
                    REFERENCES pg_temp.cartrack_stage_model_years (year, model_id, vehicle_type_id)
            ) ON COMMIT DROP;
            """, cancellationToken);

        await CopyAsync("""
            COPY pg_temp.cartrack_stage_sources (source_id, source_name, source_url, license, license_url,
                region, description, retrieved_at, year_basis, year_from, year_to, markets) FROM STDIN (FORMAT BINARY)
            """, snapshot.Sources, WriteSourceAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_vehicle_types (vehicle_type_id, vehicle_type_name) FROM STDIN (FORMAT BINARY)
            """, snapshot.VehicleTypes, WriteVehicleTypeAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_makes (make_id, make_name) FROM STDIN (FORMAT BINARY)
            """, snapshot.Manufacturers, WriteManufacturerAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_models (model_id, vehicle_type_id, make_id, make_name, model_name,
                first_year, last_year, year_count) FROM STDIN (FORMAT BINARY)
            """, snapshot.Models, WriteModelAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_model_years (year, model_id, vehicle_type_id, make_id) FROM STDIN (FORMAT BINARY)
            """, snapshot.ModelYears, WriteModelYearAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_model_year_sources (year, model_id, vehicle_type_id, source_id) FROM STDIN (FORMAT BINARY)
            """, snapshot.ModelYearSources, WriteModelYearSourceAsync, cancellationToken);
    }

    public async Task StageMarketsAsync(CatalogGraphSnapshot snapshot, CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Catalog staging requires an active import transaction.");

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TEMP TABLE cartrack_stage_model_year_markets (
                year bigint NOT NULL,
                model_id bigint NOT NULL,
                vehicle_type_id bigint NOT NULL,
                market text NOT NULL,
                PRIMARY KEY (year, model_id, vehicle_type_id, market),
                FOREIGN KEY (year, model_id, vehicle_type_id)
                    REFERENCES pg_temp.cartrack_stage_model_years (year, model_id, vehicle_type_id)
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_market_reviewed_makes (
                make_id bigint PRIMARY KEY REFERENCES pg_temp.cartrack_stage_makes (make_id),
                year_from bigint NOT NULL,
                year_to bigint NOT NULL,
                reviewed_at text NOT NULL
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_market_line_names (
                make_id bigint NOT NULL REFERENCES pg_temp.cartrack_stage_makes (make_id),
                line bigint NOT NULL,
                model_name text NOT NULL,
                PRIMARY KEY (make_id, line, model_name)
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_market_offers (
                offer_id text PRIMARY KEY,
                make_id bigint NOT NULL REFERENCES pg_temp.cartrack_stage_makes (make_id),
                year_from bigint NOT NULL,
                year_to bigint NOT NULL,
                markets text,
                model_names text
            ) ON COMMIT DROP;
            """, cancellationToken);

        await CopyAsync("""
            COPY pg_temp.cartrack_stage_model_year_markets (year, model_id, vehicle_type_id, market) FROM STDIN (FORMAT BINARY)
            """, snapshot.ModelYearMarkets, WriteModelYearMarketAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_market_reviewed_makes (make_id, year_from, year_to, reviewed_at) FROM STDIN (FORMAT BINARY)
            """, snapshot.ReviewedMakes, WriteReviewedMakeAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_market_line_names (make_id, line, model_name) FROM STDIN (FORMAT BINARY)
            """, snapshot.MarketLines, WriteMarketLineAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_market_offers (offer_id, make_id, year_from, year_to, markets, model_names) FROM STDIN (FORMAT BINARY)
            """, snapshot.MarketOffers, WriteMarketOfferAsync, cancellationToken);
    }

    private async Task CopyAsync<T>(string command, IEnumerable<T> rows,
        Func<NpgsqlBinaryImporter, T, CancellationToken, Task> write, CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        await using var importer = await connection.BeginBinaryImportAsync(command, cancellationToken);
        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await importer.StartRowAsync(cancellationToken);
            await write(importer, row, cancellationToken);
        }
        await importer.CompleteAsync(cancellationToken);
    }

    private static async Task WriteSourceAsync(NpgsqlBinaryImporter importer, CatalogSourceRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.SourceId, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Name, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Url, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.License, NpgsqlDbType.Text, cancellationToken);
        await WriteOptionalTextAsync(importer, row.LicenseUrl, cancellationToken);
        await importer.WriteAsync(row.Region, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Description, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.RetrievedAt, NpgsqlDbType.Text, cancellationToken);
        await WriteOptionalTextAsync(importer, row.YearBasis, cancellationToken);
        await importer.WriteAsync(row.YearFrom, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.YearTo, NpgsqlDbType.Bigint, cancellationToken);
        await WriteOptionalTextAsync(importer, row.Markets, cancellationToken);
    }

    private static async Task WriteVehicleTypeAsync(NpgsqlBinaryImporter importer, CatalogVehicleTypeRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.VehicleTypeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.Name, NpgsqlDbType.Text, cancellationToken);
    }

    private static async Task WriteManufacturerAsync(NpgsqlBinaryImporter importer, CatalogManufacturerRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.MakeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.Name, NpgsqlDbType.Text, cancellationToken);
    }

    private static async Task WriteModelAsync(NpgsqlBinaryImporter importer, CatalogModelRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.ModelId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.VehicleTypeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.MakeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.MakeName, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Name, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.FirstYear, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.LastYear, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.YearCount, NpgsqlDbType.Bigint, cancellationToken);
    }

    private static async Task WriteModelYearAsync(NpgsqlBinaryImporter importer, CatalogModelYearRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.Year, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.ModelId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.VehicleTypeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.MakeId, NpgsqlDbType.Bigint, cancellationToken);
    }

    private static async Task WriteModelYearSourceAsync(NpgsqlBinaryImporter importer, CatalogModelYearSourceRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.Year, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.ModelId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.VehicleTypeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.SourceId, NpgsqlDbType.Text, cancellationToken);
    }

    private static async Task WriteModelYearMarketAsync(NpgsqlBinaryImporter importer, CatalogModelYearMarketRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.Year, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.ModelId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.VehicleTypeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.Market, NpgsqlDbType.Text, cancellationToken);
    }

    private static async Task WriteReviewedMakeAsync(NpgsqlBinaryImporter importer, CatalogReviewedMakeRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.MakeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.YearFrom, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.YearTo, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.ReviewedAt, NpgsqlDbType.Text, cancellationToken);
    }

    private static async Task WriteMarketLineAsync(NpgsqlBinaryImporter importer, CatalogMarketLineRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.MakeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.Line, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.ModelName, NpgsqlDbType.Text, cancellationToken);
    }

    private static async Task WriteMarketOfferAsync(NpgsqlBinaryImporter importer, CatalogMarketOfferRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.OfferId, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.MakeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.YearFrom, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.YearTo, NpgsqlDbType.Bigint, cancellationToken);
        await WriteOptionalTextAsync(importer, row.Markets, cancellationToken);
        await WriteOptionalTextAsync(importer, row.ModelNames, cancellationToken);
    }

    private static Task WriteOptionalTextAsync(NpgsqlBinaryImporter importer, string? value, CancellationToken cancellationToken) =>
        value is null ? importer.WriteNullAsync(cancellationToken) : importer.WriteAsync(value, NpgsqlDbType.Text, cancellationToken);
}
