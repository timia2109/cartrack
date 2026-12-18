using CarTrack.Application.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using NpgsqlTypes;

namespace CarTrack.Infrastructure.Persistence.Catalog;

public sealed class PostgresCatalogDelta(CarTrackDbContext db, CatalogImportLease lease) : ICatalogDelta
{
    private static readonly MergeTable[] CoreTables =
    [
        new("sources", "CatalogSources", ["ExternalId"],
            ["Name", "Url", "License", "LicenseUrl", "Region", "Description", "RetrievedAt", "YearBasis", "YearFrom", "YearTo", "Markets"],
            """
            s.source_id AS "ExternalId", s.source_name AS "Name", s.source_url AS "Url", s.license AS "License",
            s.license_url AS "LicenseUrl", s.region AS "Region", s.description AS "Description", s.retrieved_at AS "RetrievedAt",
            s.year_basis AS "YearBasis", s.year_from AS "YearFrom", s.year_to AS "YearTo", s.markets AS "Markets"
            """, """
            s.source_name, s.source_url, s.license, s.license_url, s.region, s.description, s.retrieved_at, s.year_basis,
            s.year_from, s.year_to, CASE WHEN s.markets = '' THEN '' ELSE s.markets::jsonb::text END
            """),
        new("vehicle_types", "CatalogVehicleTypes", ["ExternalId"], ["Name"],
            "s.vehicle_type_id AS \"ExternalId\", s.vehicle_type_name AS \"Name\"", "s.vehicle_type_name"),
        new("makes", "CatalogManufacturers", ["ExternalId"], ["Name"],
            "s.make_id AS \"ExternalId\", s.make_name AS \"Name\"", "s.make_name"),
        new("models", "CatalogModels", ["ExternalModelId", "ExternalVehicleTypeId"],
            ["ExternalMakeId", "ManufacturerId", "VehicleTypeId", "MakeName", "Name", "FirstYear", "LastYear", "YearCount"],
            """
            s.model_id AS "ExternalModelId", s.vehicle_type_id AS "ExternalVehicleTypeId", s.make_id AS "ExternalMakeId",
            make."Id" AS "ManufacturerId", vehicle_type."Id" AS "VehicleTypeId", s.make_name AS "MakeName",
            s.model_name AS "Name", s.first_year AS "FirstYear", s.last_year AS "LastYear", s.year_count AS "YearCount"
            """, "s.make_id, s.make_name, s.model_name, s.first_year, s.last_year, s.year_count", """
            JOIN public."CatalogManufacturers" make ON make."Provider" = @provider AND make."ExternalId" = s.make_id
            JOIN public."CatalogVehicleTypes" vehicle_type ON vehicle_type."Provider" = @provider AND vehicle_type."ExternalId" = s.vehicle_type_id
            """),
        new("model_years", "CatalogModelYears", ["Year", "ExternalModelId", "ExternalVehicleTypeId"], ["ExternalMakeId", "ModelId"],
            """
            s.year AS "Year", s.model_id AS "ExternalModelId", s.vehicle_type_id AS "ExternalVehicleTypeId",
            s.make_id AS "ExternalMakeId", model."Id" AS "ModelId"
            """, "s.make_id", """
            JOIN public."CatalogModels" model ON model."Provider" = @provider AND model."ExternalModelId" = s.model_id
                AND model."ExternalVehicleTypeId" = s.vehicle_type_id
            """),
        new("model_year_sources", "CatalogModelYearSources", ["Year", "ExternalModelId", "ExternalVehicleTypeId", "ExternalSourceId"],
            ["ModelYearId", "SourceId"], """
            s.year AS "Year", s.model_id AS "ExternalModelId", s.vehicle_type_id AS "ExternalVehicleTypeId",
            s.source_id AS "ExternalSourceId", model_year."Id" AS "ModelYearId", source."Id" AS "SourceId"
            """, "s.year, s.model_id, s.vehicle_type_id, s.source_id", """
            JOIN public."CatalogModelYears" model_year ON model_year."Provider" = @provider AND model_year."Year" = s.year
                AND model_year."ExternalModelId" = s.model_id AND model_year."ExternalVehicleTypeId" = s.vehicle_type_id
            JOIN public."CatalogSources" source ON source."Provider" = @provider AND source."ExternalId" = s.source_id
            """),
    ];

    public async Task<CatalogDeltaResult> ApplyCoreAsync(string provider, decimal retirementLimitPercent, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        lease.EnsureDatabasePhase();
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Catalog delta requires an active import transaction.");

        await ValidateCoreAsync(provider, retirementLimitPercent, cancellationToken);
        var counts = new Dictionary<string, CatalogChangeCounts>(StringComparer.Ordinal);
        foreach (var table in CoreTables)
            counts.Add(table.Resource, await MergeAsync(table, provider, cancellationToken));
        return new CatalogDeltaResult(counts.AsReadOnly());
    }

    private async Task ValidateCoreAsync(string provider, decimal retirementLimitPercent, CancellationToken cancellationToken)
    {
        await using var completeness = Command("""
            SELECT EXISTS (SELECT 1 FROM pg_temp.cartrack_stage_sources)
                AND EXISTS (SELECT 1 FROM pg_temp.cartrack_stage_vehicle_types)
                AND EXISTS (SELECT 1 FROM pg_temp.cartrack_stage_makes)
                AND EXISTS (SELECT 1 FROM pg_temp.cartrack_stage_models)
                AND EXISTS (SELECT 1 FROM pg_temp.cartrack_stage_model_years)
                AND NOT EXISTS (
                    SELECT 1 FROM pg_temp.cartrack_stage_model_years AS y
                    WHERE NOT EXISTS (SELECT 1 FROM pg_temp.cartrack_stage_model_year_sources AS source
                        WHERE source.year = y.year AND source.model_id = y.model_id AND source.vehicle_type_id = y.vehicle_type_id))
            """, provider);
        if (await completeness.ExecuteScalarAsync(cancellationToken) is not true)
            throw new InvalidDataException("MeterApp core catalog is empty or contains model years without sources.");

        await using var conflictingModels = Command("""
            SELECT EXISTS (
                SELECT 1 FROM pg_temp.cartrack_stage_models s
                JOIN public."CatalogModels" previous ON previous."Provider" = @provider
                    AND previous."ExternalModelId" = s.model_id AND previous."ExternalVehicleTypeId" = s.vehicle_type_id
                WHERE previous."ExternalMakeId" <> s.make_id)
            """, provider);
        if (await conflictingModels.ExecuteScalarAsync(cancellationToken) is true)
            throw new CatalogIdentityConflictException("models");

        var retirement = new CatalogRetirementCounts(
            await RetirementCountAsync(provider, "CatalogManufacturers", "makes", "s.make_id = t.\"ExternalId\"", cancellationToken),
            await RetirementCountAsync(provider, "CatalogModels", "models",
                "s.model_id = t.\"ExternalModelId\" AND s.vehicle_type_id = t.\"ExternalVehicleTypeId\"", cancellationToken),
            await RetirementCountAsync(provider, "CatalogModelYears", "model_years",
                "s.year = t.\"Year\" AND s.model_id = t.\"ExternalModelId\" AND s.vehicle_type_id = t.\"ExternalVehicleTypeId\"", cancellationToken));
        CatalogRetirementGuard.EnsureAllowed(retirement, retirementLimitPercent);
    }

    private async Task<CatalogRetirementCount> RetirementCountAsync(string provider, string target, string resource, string match,
        CancellationToken cancellationToken)
    {
        await using var command = Command($"""
            SELECT count(*), count(*) FILTER (WHERE NOT EXISTS (SELECT 1 FROM pg_temp.cartrack_stage_{resource} s WHERE {match}))
            FROM public.{Quote(target)} t WHERE t."Provider" = @provider AND t."IsActive"
            """, provider);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        await reader.ReadAsync(cancellationToken);
        return new CatalogRetirementCount(reader.GetInt64(0), reader.GetInt64(1));
    }

    private async Task<CatalogChangeCounts> MergeAsync(MergeTable table, string provider, CancellationToken cancellationToken)
    {
        var stage = $"pg_temp.cartrack_stage_{table.Resource}";
        var incoming = $"pg_temp.cartrack_merge_{table.Resource}";
        var target = $"public.{Quote(table.Target)}";
        var keys = new[] { "Provider" }.Concat(table.Keys).ToArray();
        var match = string.Join(" AND ", keys.Select(key => $"t.{Quote(key)} = n.{Quote(key)}"));
        const string changed = "t.\"ContentHash\" IS DISTINCT FROM n.\"ContentHash\"";

        await ExecuteAsync($"""
            CREATE TEMP TABLE cartrack_merge_{table.Resource} ON COMMIT DROP AS
            SELECT s.new_id AS "Id", @provider::text AS "Provider", {table.Projection},
                encode(sha256(convert_to(jsonb_build_array({table.HashFields})::text, 'UTF8')), 'hex') AS "ContentHash",
                true AS "IsActive"
            FROM {stage} s {table.Joins};
            CREATE UNIQUE INDEX ON {incoming} ({string.Join(", ", keys.Select(Quote))});
            """, provider, cancellationToken);

        await using (var cardinality = Command($"SELECT (SELECT count(*) FROM {stage}) = (SELECT count(*) FROM {incoming})", provider))
        {
            if (await cardinality.ExecuteScalarAsync(cancellationToken) is not true)
                throw new InvalidDataException("Catalog delta could not resolve every staged reference.");
        }

        CatalogChangeCounts counts;
        await using (var command = Command($"""
            SELECT count(*) FILTER (WHERE t."Id" IS NULL),
                count(*) FILTER (WHERE t."Id" IS NOT NULL AND t."IsActive" AND {changed}),
                (SELECT count(*) FROM {target} t WHERE t."Provider" = @provider AND t."IsActive"
                    AND NOT EXISTS (SELECT 1 FROM {incoming} n WHERE {match})),
                count(*) FILTER (WHERE t."Id" IS NOT NULL AND NOT t."IsActive"),
                count(*) FILTER (WHERE t."Id" IS NOT NULL AND t."IsActive" AND NOT ({changed}))
            FROM {incoming} n LEFT JOIN {target} t ON {match};
            """, provider))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            await reader.ReadAsync(cancellationToken);
            counts = new CatalogChangeCounts(reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3), reader.GetInt64(4));
        }

        var columns = new[] { "Id" }.Concat(keys).Concat(table.Fields).Concat(["ContentHash", "IsActive"]).ToArray();
        var inserted = await ExecuteAsync($"""
            INSERT INTO {target} ({string.Join(", ", columns.Select(Quote))})
            SELECT {string.Join(", ", columns.Select(column => $"n.{Quote(column)}"))} FROM {incoming} n
            WHERE NOT EXISTS (SELECT 1 FROM {target} t WHERE {match});
            """, provider, cancellationToken);

        var assignments = table.Fields.Concat(["ContentHash", "IsActive"]).Select(column => $"{Quote(column)} = n.{Quote(column)}");
        var updated = await ExecuteAsync($"""
            UPDATE {target} t SET {string.Join(", ", assignments)} FROM {incoming} n
            WHERE {match} AND ({changed} OR NOT t."IsActive");
            """, provider, cancellationToken);

        var retired = await ExecuteAsync($"""
            UPDATE {target} t SET "IsActive" = false WHERE t."Provider" = @provider AND t."IsActive"
                AND NOT EXISTS (SELECT 1 FROM {incoming} n WHERE {match});
            """, provider, cancellationToken);
        if (inserted != counts.Inserted || updated != counts.Updated + counts.Reactivated || retired != counts.Retired)
            throw new InvalidOperationException("Catalog delta counts changed during the import transaction.");

        return counts;
    }

    private NpgsqlCommand Command(string sql, string provider)
    {
        lease.EnsureDatabasePhase();
        var command = new NpgsqlCommand(sql, (NpgsqlConnection)db.Database.GetDbConnection(),
            (NpgsqlTransaction)db.Database.CurrentTransaction!.GetDbTransaction()) { CommandTimeout = 0 };
        command.Parameters.AddWithValue("provider", NpgsqlDbType.Text, provider);
        return command;
    }

    private async Task<int> ExecuteAsync(string sql, string provider, CancellationToken cancellationToken)
    {
        await using var command = Command(sql, provider);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    // Only application-defined identifiers are used to construct SQL. All provider values are parameters.
    private static string Quote(string identifier) => $"\"{identifier}\"";

    private sealed record MergeTable(string Resource, string Target, string[] Keys, string[] Fields, string Projection,
        string HashFields, string Joins = "");
}
