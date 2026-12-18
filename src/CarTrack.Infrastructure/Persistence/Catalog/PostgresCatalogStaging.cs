using CarTrack.Application.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;

namespace CarTrack.Infrastructure.Persistence.Catalog;

public sealed class PostgresCatalogStaging(CarTrackDbContext db, CatalogImportLease lease) : ICatalogStaging
{
    public async Task<CatalogStagingResult> StageAsync(CatalogGraphSnapshot snapshot, CancellationToken cancellationToken)
    {
        await StageCoreAsync(snapshot.Core, cancellationToken);
        await StageMarketsAsync(snapshot, cancellationToken);
        await StageIdentitiesAsync(snapshot, cancellationToken);
        return new CatalogStagingResult(await StageEvidenceAsync(snapshot, cancellationToken));
    }

    public async Task StageCoreAsync(CatalogCoreSnapshot snapshot, CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Catalog staging requires an active import transaction.");

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TEMP TABLE cartrack_stage_sources (
                new_id uuid NOT NULL,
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
                new_id uuid NOT NULL,
                vehicle_type_id bigint PRIMARY KEY,
                vehicle_type_name text NOT NULL
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_makes (
                new_id uuid NOT NULL,
                make_id bigint PRIMARY KEY,
                make_name text NOT NULL
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_models (
                new_id uuid NOT NULL,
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
                new_id uuid NOT NULL,
                year bigint NOT NULL,
                model_id bigint NOT NULL,
                vehicle_type_id bigint NOT NULL,
                make_id bigint NOT NULL,
                PRIMARY KEY (year, model_id, vehicle_type_id),
                FOREIGN KEY (model_id, vehicle_type_id, make_id)
                    REFERENCES pg_temp.cartrack_stage_models (model_id, vehicle_type_id, make_id)
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_model_year_sources (
                new_id uuid NOT NULL,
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
            COPY pg_temp.cartrack_stage_sources (new_id, source_id, source_name, source_url, license, license_url,
                region, description, retrieved_at, year_basis, year_from, year_to, markets) FROM STDIN (FORMAT BINARY)
            """, snapshot.Sources, WriteSourceAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_vehicle_types (new_id, vehicle_type_id, vehicle_type_name) FROM STDIN (FORMAT BINARY)
            """, snapshot.VehicleTypes, WriteVehicleTypeAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_makes (new_id, make_id, make_name) FROM STDIN (FORMAT BINARY)
            """, snapshot.Manufacturers, WriteManufacturerAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_models (new_id, model_id, vehicle_type_id, make_id, make_name, model_name,
                first_year, last_year, year_count) FROM STDIN (FORMAT BINARY)
            """, snapshot.Models, WriteModelAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_model_years (new_id, year, model_id, vehicle_type_id, make_id) FROM STDIN (FORMAT BINARY)
            """, snapshot.ModelYears, WriteModelYearAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_model_year_sources (new_id, year, model_id, vehicle_type_id, source_id) FROM STDIN (FORMAT BINARY)
            """, snapshot.ModelYearSources, WriteModelYearSourceAsync, cancellationToken);
    }

    public async Task StageMarketsAsync(CatalogGraphSnapshot snapshot, CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Catalog staging requires an active import transaction.");

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TEMP TABLE cartrack_stage_model_year_markets (
                new_id uuid NOT NULL,
                year bigint NOT NULL,
                model_id bigint NOT NULL,
                vehicle_type_id bigint NOT NULL,
                market text NOT NULL,
                PRIMARY KEY (year, model_id, vehicle_type_id, market),
                FOREIGN KEY (year, model_id, vehicle_type_id)
                    REFERENCES pg_temp.cartrack_stage_model_years (year, model_id, vehicle_type_id)
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_market_reviewed_makes (
                new_id uuid NOT NULL,
                make_id bigint PRIMARY KEY REFERENCES pg_temp.cartrack_stage_makes (make_id),
                year_from bigint NOT NULL,
                year_to bigint NOT NULL,
                reviewed_at text NOT NULL
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_market_line_names (
                new_id uuid NOT NULL,
                make_id bigint NOT NULL REFERENCES pg_temp.cartrack_stage_makes (make_id),
                line bigint NOT NULL,
                model_name text NOT NULL,
                PRIMARY KEY (make_id, line, model_name)
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_market_offers (
                new_id uuid NOT NULL,
                offer_id text PRIMARY KEY,
                make_id bigint NOT NULL REFERENCES pg_temp.cartrack_stage_makes (make_id),
                year_from bigint NOT NULL,
                year_to bigint NOT NULL,
                markets text,
                model_names text
            ) ON COMMIT DROP;
            """, cancellationToken);

        await CopyAsync("""
            COPY pg_temp.cartrack_stage_model_year_markets (new_id, year, model_id, vehicle_type_id, market) FROM STDIN (FORMAT BINARY)
            """, snapshot.ModelYearMarkets, WriteModelYearMarketAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_market_reviewed_makes (new_id, make_id, year_from, year_to, reviewed_at) FROM STDIN (FORMAT BINARY)
            """, snapshot.ReviewedMakes, WriteReviewedMakeAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_market_line_names (new_id, make_id, line, model_name) FROM STDIN (FORMAT BINARY)
            """, snapshot.MarketLines, WriteMarketLineAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_market_offers (new_id, offer_id, make_id, year_from, year_to, markets, model_names) FROM STDIN (FORMAT BINARY)
            """, snapshot.MarketOffers, WriteMarketOfferAsync, cancellationToken);
    }

    public async Task StageIdentitiesAsync(CatalogGraphSnapshot snapshot, CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Catalog staging requires an active import transaction.");

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TEMP TABLE cartrack_stage_identities (
                new_id uuid NOT NULL,
                identity_id text PRIMARY KEY,
                kind text NOT NULL,
                make_id bigint NOT NULL REFERENCES pg_temp.cartrack_stage_makes (make_id),
                vehicle_type_id bigint NOT NULL REFERENCES pg_temp.cartrack_stage_vehicle_types (vehicle_type_id),
                name text NOT NULL,
                parent_id text,
                body_style text,
                appearance_revision text,
                names text,
                codes text,
                specification text,
                exterior_differences text,
                years text,
                markets text,
                year_basis text,
                market_basis text,
                evidence_ids text,
                UNIQUE (identity_id, make_id, vehicle_type_id)
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_identity_links (
                new_id uuid NOT NULL,
                identity_id text NOT NULL,
                year bigint NOT NULL,
                model_id bigint NOT NULL,
                vehicle_type_id bigint NOT NULL,
                make_id bigint NOT NULL,
                relation text NOT NULL,
                evidence_ids text,
                PRIMARY KEY (identity_id, year, model_id, vehicle_type_id, relation),
                FOREIGN KEY (identity_id, make_id, vehicle_type_id)
                    REFERENCES pg_temp.cartrack_stage_identities (identity_id, make_id, vehicle_type_id),
                FOREIGN KEY (year, model_id, vehicle_type_id)
                    REFERENCES pg_temp.cartrack_stage_model_years (year, model_id, vehicle_type_id),
                FOREIGN KEY (model_id, vehicle_type_id, make_id)
                    REFERENCES pg_temp.cartrack_stage_models (model_id, vehicle_type_id, make_id)
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_identity_aliases (
                new_id uuid NOT NULL,
                alias bigint PRIMARY KEY,
                text text NOT NULL,
                identity_id text NOT NULL REFERENCES pg_temp.cartrack_stage_identities (identity_id),
                kind text NOT NULL,
                years text,
                markets text,
                year_basis text,
                market_basis text,
                evidence_ids text
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_make_aliases (
                new_id uuid NOT NULL,
                alias bigint PRIMARY KEY,
                text text NOT NULL,
                make_id bigint NOT NULL REFERENCES pg_temp.cartrack_stage_makes (make_id),
                years text,
                markets text,
                year_basis text,
                market_basis text,
                evidence_ids text
            ) ON COMMIT DROP;

            CREATE TEMP TABLE cartrack_stage_visual_compatibility (
                new_id uuid NOT NULL,
                rule_id text PRIMARY KEY,
                requested_identity_id text NOT NULL REFERENCES pg_temp.cartrack_stage_identities (identity_id),
                asset_identity_id text NOT NULL REFERENCES pg_temp.cartrack_stage_identities (identity_id),
                decision text NOT NULL,
                rationale text NOT NULL,
                reviewed_by text NOT NULL,
                reviewed_at text NOT NULL,
                revision text NOT NULL,
                years text,
                markets text,
                year_basis text,
                market_basis text,
                evidence_ids text
            ) ON COMMIT DROP;
            """, cancellationToken);

        await CopyAsync("""
            COPY pg_temp.cartrack_stage_identities (new_id, identity_id, kind, make_id, vehicle_type_id, name, parent_id,
                body_style, appearance_revision, names, codes, specification, exterior_differences, years, markets,
                year_basis, market_basis, evidence_ids) FROM STDIN (FORMAT BINARY)
            """, snapshot.Identities, WriteIdentityAsync, cancellationToken);
        await ValidateIdentityParentsAsync(cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_identity_links (new_id, identity_id, year, model_id, vehicle_type_id, make_id,
                relation, evidence_ids) FROM STDIN (FORMAT BINARY)
            """, snapshot.IdentityLinks, WriteIdentityLinkAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_identity_aliases (new_id, alias, text, identity_id, kind, years, markets, year_basis,
                market_basis, evidence_ids) FROM STDIN (FORMAT BINARY)
            """, snapshot.IdentityAliases, WriteIdentityAliasAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_make_aliases (new_id, alias, text, make_id, years, markets, year_basis,
                market_basis, evidence_ids) FROM STDIN (FORMAT BINARY)
            """, snapshot.MakeAliases, WriteMakeAliasAsync, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_visual_compatibility (new_id, rule_id, requested_identity_id, asset_identity_id,
                decision, rationale, reviewed_by, reviewed_at, revision, years, markets, year_basis, market_basis,
                evidence_ids) FROM STDIN (FORMAT BINARY)
            """, snapshot.VisualCompatibility, WriteVisualCompatibilityAsync, cancellationToken);
    }

    private async Task ValidateIdentityParentsAsync(CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var transaction = (NpgsqlTransaction)db.Database.CurrentTransaction!.GetDbTransaction();
        await using var missing = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM pg_temp.cartrack_stage_identities child
                LEFT JOIN pg_temp.cartrack_stage_identities parent ON parent.identity_id = child.parent_id
                WHERE NULLIF(child.parent_id, '') IS NOT NULL AND parent.identity_id IS NULL)
            """, connection, transaction);
        if (await missing.ExecuteScalarAsync(cancellationToken) is true)
            throw new InvalidDataException("MeterApp identity graph contains a missing parent.");

        // UNION removes repeated ancestor pairs, so a cycle terminates and is detectable.
        await using var cycle = new NpgsqlCommand("""
            WITH RECURSIVE ancestors(identity_id, ancestor_id) AS (
                SELECT identity_id, parent_id FROM pg_temp.cartrack_stage_identities
                WHERE NULLIF(parent_id, '') IS NOT NULL
                UNION
                SELECT ancestors.identity_id, parent.parent_id
                FROM ancestors JOIN pg_temp.cartrack_stage_identities parent ON parent.identity_id = ancestors.ancestor_id
                WHERE NULLIF(parent.parent_id, '') IS NOT NULL
            )
            SELECT EXISTS (SELECT 1 FROM ancestors WHERE identity_id = ancestor_id)
            """, connection, transaction);
        if (await cycle.ExecuteScalarAsync(cancellationToken) is true)
            throw new InvalidDataException("MeterApp identity graph contains a cyclic parent relationship.");
    }

    public async Task<long> StageEvidenceAsync(CatalogGraphSnapshot snapshot, CancellationToken cancellationToken)
    {
        lease.EnsureDatabasePhase();
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Catalog staging requires an active import transaction.");

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TEMP TABLE cartrack_stage_evidence (
                new_id uuid NOT NULL,
                evidence_id text PRIMARY KEY,
                source_id text NOT NULL,
                resolved_source_id text REFERENCES pg_temp.cartrack_stage_sources (source_id),
                url text NOT NULL,
                retrieved_at text NOT NULL,
                note text NOT NULL,
                CHECK (resolved_source_id IS NULL OR resolved_source_id = source_id)
            ) ON COMMIT DROP;
            """, cancellationToken);
        await CopyAsync("""
            COPY pg_temp.cartrack_stage_evidence (new_id, evidence_id, source_id, url, retrieved_at, note) FROM STDIN (FORMAT BINARY)
            """, snapshot.Evidence, WriteEvidenceAsync, cancellationToken);

        await db.Database.ExecuteSqlRawAsync("""
            UPDATE pg_temp.cartrack_stage_evidence AS evidence
            SET resolved_source_id = source.source_id
            FROM pg_temp.cartrack_stage_sources AS source
            WHERE source.source_id = evidence.source_id;
            """, cancellationToken);

        lease.EnsureDatabasePhase();
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var transaction = (NpgsqlTransaction)db.Database.CurrentTransaction.GetDbTransaction();
        await using var missingEvidence = new NpgsqlCommand("""
            WITH evidence_references AS (
                SELECT evidence_ids FROM pg_temp.cartrack_stage_identities
                UNION ALL SELECT evidence_ids FROM pg_temp.cartrack_stage_identity_links
                UNION ALL SELECT evidence_ids FROM pg_temp.cartrack_stage_identity_aliases
                UNION ALL SELECT evidence_ids FROM pg_temp.cartrack_stage_make_aliases
                UNION ALL SELECT evidence_ids FROM pg_temp.cartrack_stage_visual_compatibility
            )
            SELECT EXISTS (
                SELECT 1 FROM evidence_references AS refs
                CROSS JOIN LATERAL jsonb_array_elements_text(COALESCE(NULLIF(refs.evidence_ids, ''), '[]')::jsonb) AS required(evidence_id)
                LEFT JOIN pg_temp.cartrack_stage_evidence AS evidence ON evidence.evidence_id = required.evidence_id
                WHERE evidence.evidence_id IS NULL)
            """, connection, transaction);
        if (await missingEvidence.ExecuteScalarAsync(cancellationToken) is true)
            throw new InvalidDataException("MeterApp identity graph references missing evidence.");

        await using var missingSources = new NpgsqlCommand("""
            SELECT count(*) FROM pg_temp.cartrack_stage_evidence WHERE resolved_source_id IS NULL
            """, connection, transaction);
        return (long)(await missingSources.ExecuteScalarAsync(cancellationToken))!;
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
            await importer.WriteAsync(Guid.CreateVersion7(), NpgsqlDbType.Uuid, cancellationToken);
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

    private static async Task WriteIdentityAsync(NpgsqlBinaryImporter importer, CatalogIdentityRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.IdentityId, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Kind, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.MakeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.VehicleTypeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.Name, NpgsqlDbType.Text, cancellationToken);
        await WriteOptionalTextAsync(importer, row.ParentId, cancellationToken);
        await WriteOptionalTextAsync(importer, row.BodyStyle, cancellationToken);
        await WriteOptionalTextAsync(importer, row.AppearanceRevision, cancellationToken);
        await WriteOptionalTextAsync(importer, row.Names, cancellationToken);
        await WriteOptionalTextAsync(importer, row.Codes, cancellationToken);
        await WriteOptionalTextAsync(importer, row.Specification, cancellationToken);
        await WriteOptionalTextAsync(importer, row.ExteriorDifferences, cancellationToken);
        await WriteConditionsAsync(importer, row.Conditions, cancellationToken);
    }

    private static async Task WriteIdentityLinkAsync(NpgsqlBinaryImporter importer, CatalogIdentityLinkRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.IdentityId, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Year, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.ModelId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.VehicleTypeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.MakeId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.Relation, NpgsqlDbType.Text, cancellationToken);
        await WriteOptionalTextAsync(importer, row.EvidenceIds, cancellationToken);
    }

    private static async Task WriteIdentityAliasAsync(NpgsqlBinaryImporter importer, CatalogIdentityAliasRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.AliasId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.Text, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.IdentityId, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Kind, NpgsqlDbType.Text, cancellationToken);
        await WriteConditionsAsync(importer, row.Conditions, cancellationToken);
    }

    private static async Task WriteMakeAliasAsync(NpgsqlBinaryImporter importer, CatalogMakeAliasRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.AliasId, NpgsqlDbType.Bigint, cancellationToken);
        await importer.WriteAsync(row.Text, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.MakeId, NpgsqlDbType.Bigint, cancellationToken);
        await WriteConditionsAsync(importer, row.Conditions, cancellationToken);
    }

    private static async Task WriteVisualCompatibilityAsync(NpgsqlBinaryImporter importer, CatalogVisualCompatibilityRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.RuleId, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.RequestedIdentityId, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.AssetIdentityId, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Decision, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Rationale, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.ReviewedBy, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.ReviewedAt, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Revision, NpgsqlDbType.Text, cancellationToken);
        await WriteConditionsAsync(importer, row.Conditions, cancellationToken);
    }

    private static async Task WriteConditionsAsync(NpgsqlBinaryImporter importer, CatalogIdentityConditions conditions, CancellationToken cancellationToken)
    {
        await WriteOptionalTextAsync(importer, conditions.Years, cancellationToken);
        await WriteOptionalTextAsync(importer, conditions.Markets, cancellationToken);
        await WriteOptionalTextAsync(importer, conditions.YearBasis, cancellationToken);
        await WriteOptionalTextAsync(importer, conditions.MarketBasis, cancellationToken);
        await WriteOptionalTextAsync(importer, conditions.EvidenceIds, cancellationToken);
    }

    private static async Task WriteEvidenceAsync(NpgsqlBinaryImporter importer, CatalogEvidenceRow row, CancellationToken cancellationToken)
    {
        await importer.WriteAsync(row.EvidenceId, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.SourceId, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Url, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.RetrievedAt, NpgsqlDbType.Text, cancellationToken);
        await importer.WriteAsync(row.Note, NpgsqlDbType.Text, cancellationToken);
    }

    private static Task WriteOptionalTextAsync(NpgsqlBinaryImporter importer, string? value, CancellationToken cancellationToken) =>
        value is null ? importer.WriteNullAsync(cancellationToken) : importer.WriteAsync(value, NpgsqlDbType.Text, cancellationToken);
}
