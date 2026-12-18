using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CarTrack.Application.Catalog;
using CarTrack.Infrastructure.Persistence;
using CarTrack.VehicleCatalog.Providers.MeterApp;
using CarTrack.VehicleCatalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace CarTrack.IntegrationTests;

[Collection("MeterApp temporary files")]
public sealed class MeterAppArchiveTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ValidSnapshotCanBeReadAtTheExactExtractedSizeLimitAndIsRemovedOnDisposal()
    {
        var fixture = CreateFixture();
        var manifest = await ReadManifestAsync(fixture);
        Assert.Equal("1.0.0", manifest.Version);
        Assert.Equal(16, manifest.Resources.Count);
        using var tar = CreateArchive(fixture);
        var totalBytes = fixture.Sum(resource => resource.Bytes.Length);
        using var archive = await MeterAppArchive.ExtractAsync(tar, manifest, totalBytes, CancellationToken);

        string filePath;
        await using (var stream = archive.OpenResource("models"))
        {
            filePath = ((FileStream)stream).Name;
            using var output = new MemoryStream();
            await stream.CopyToAsync(output, CancellationToken);
            Assert.Equal(fixture.Single(resource => resource.Name == "models").Bytes, output.ToArray());
        }

        Assert.Throws<ArgumentException>(() => archive.OpenResource("../models"));
        archive.Dispose();
        Assert.False(File.Exists(filePath));
        Assert.False(Directory.Exists(Path.GetDirectoryName(filePath)));
    }

    [Fact]
    public async Task CoreSnapshotReadsAllSixResourcesByColumnNameAndPreservesExternalKeys()
    {
        var fixture = CreateFixture();
        var modelIndex = Array.FindIndex(fixture, resource => resource.Name == "models");
        var model = fixture[modelIndex];
        var modelValues = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["make_name"] = "\"Example, Hersteller\"",
            ["model_name"] = "Fiktiv ÄÖ",
            ["model_id"] = "5290000000",
            ["vehicle_type_id"] = "2",
            ["make_id"] = "5280000000",
            ["first_year"] = "2020",
            ["last_year"] = "2022",
            ["year_count"] = "3",
        };
        fixture[modelIndex] = model with { Bytes = Encoding.UTF8.GetBytes(string.Join(',', model.Fields.Select(field => field.Name)) +
            "\n" + string.Join(',', model.Fields.Select(field => modelValues[field.Name])) + "\n") };

        var sourceIndex = Array.FindIndex(fixture, resource => resource.Name == "sources");
        var source = fixture[sourceIndex];
        fixture[sourceIndex] = source with
        {
            Fields = [.. source.Fields, new MeterAppField("license_url", "string", false)],
            Bytes = Encoding.UTF8.GetBytes(string.Join(',', source.Fields.Select(field => field.Name)) + ",license_url\n" +
                string.Join(',', source.Fields.Select(_ => "1")) + ",\n"),
        };

        var manifest = await ReadManifestAsync(fixture);
        using var tar = CreateArchive(fixture);
        using var archive = await MeterAppArchive.ExtractAsync(tar, manifest, 1024 * 1024, CancellationToken);
        var snapshot = MeterAppSnapshotReader.ReadCore(archive, CancellationToken);

        var imported = Assert.Single(snapshot.Models);
        Assert.Equal(5290000000L, imported.ModelId);
        Assert.Equal(5280000000L, imported.MakeId);
        Assert.Equal(2, imported.VehicleTypeId);
        Assert.Equal("Example, Hersteller", imported.MakeName);
        Assert.Equal("Fiktiv ÄÖ", imported.Name);
        Assert.Equal(2020, imported.FirstYear);
        Assert.Equal(2022, imported.LastYear);
        Assert.Equal(3, imported.YearCount);

        var importedSource = Assert.Single(snapshot.Sources);
        Assert.Equal(string.Empty, importedSource.LicenseUrl);
        Assert.Null(importedSource.YearBasis);
        Assert.Null(importedSource.Markets);
        Assert.Single(snapshot.VehicleTypes);
        Assert.Single(snapshot.Manufacturers);
        Assert.Single(snapshot.ModelYears);
        Assert.Single(snapshot.ModelYearSources);
    }

    [Fact]
    public async Task FullGraphReadsAllResourcesAndPreservesEvidenceAndStructuredIdentityConditions()
    {
        var fixture = CreateFixture().Select(resource => resource.Name switch
        {
            "model_year_markets" => WithFields(resource, ("year", "2020"), ("market", "DE")),
            "market_reviewed_makes" => WithFields(resource, ("make_id", "5280000000"), ("reviewed_at", "2026-12-17")),
            "market_line_names" => WithFields(resource, ("line", "2"), ("model_name", "Fiktiv ÄÖ")),
            "market_offers" => WithFields(resource, ("offer_id", "fixture-offer"), ("model_names", "[\"Fiktiv ÄÖ\"]"), ("markets", "[\"DE\"]")),
            "identities" => WithFields(resource, ("identity_id", "fixture:generation"), ("kind", "generation"), ("parent_id", "fixture:line"),
                ("codes", "[\"F1\"]"), ("specification", "{\"trim\":\"Example\"}"), ("years", "[2020,2021]"), ("markets", "[\"DE\"]"),
                ("year_basis", "catalog-year"), ("market_basis", "catalog-market"), ("evidence_ids", "[\"fixture-evidence\"]")),
            "identity_links" => WithFields(resource, ("identity_id", "fixture:generation"), ("model_id", "5290000000"),
                ("relation", "describes"), ("evidence_ids", "[\"fixture-evidence\"]")),
            "identity_aliases" => WithFields(resource, ("alias", "3"), ("text", "Fiktiv Alternate"), ("identity_id", "fixture:generation"), ("years", "[]")),
            "make_aliases" => WithFields(resource, ("alias", "4"), ("make_id", "5280000000"), ("markets", "[\"DE\"]")),
            "visual_compatibility" => WithFields(resource, ("rule_id", "fixture-rule"), ("requested_identity_id", "fixture:visual-a"),
                ("asset_identity_id", "fixture:visual-b"), ("decision", "allow"), ("evidence_ids", "[\"fixture-evidence\"]")),
            "evidence" => WithFields(resource, ("evidence_id", "fixture-evidence"), ("source_id", "fixture-source"),
                ("url", "https://example.invalid/evidence"), ("note", "Fiktiver Beleg")),
            _ => resource,
        }).ToArray();
        var manifest = await ReadManifestAsync(fixture);
        using var tar = CreateArchive(fixture);
        using var archive = await MeterAppArchive.ExtractAsync(tar, manifest, 1024 * 1024, CancellationToken);
        var graph = MeterAppSnapshotReader.ReadGraph(archive, CancellationToken);

        Assert.Single(graph.Core.Models);
        Assert.Equal("DE", Assert.Single(graph.ModelYearMarkets).Market);
        Assert.Equal(5280000000L, Assert.Single(graph.ReviewedMakes).MakeId);
        Assert.Equal("Fiktiv ÄÖ", Assert.Single(graph.MarketLines).ModelName);
        Assert.Equal("[\"Fiktiv ÄÖ\"]", Assert.Single(graph.MarketOffers).ModelNames);
        var identity = Assert.Single(graph.Identities);
        Assert.Equal("fixture:line", identity.ParentId);
        Assert.Equal("generation", identity.Kind);
        Assert.Equal("[\"F1\"]", identity.Codes);
        Assert.Equal("{\"trim\":\"Example\"}", identity.Specification);
        Assert.Equal("[2020,2021]", identity.Conditions.Years);
        Assert.Equal("[\"DE\"]", identity.Conditions.Markets);
        Assert.Equal("catalog-year", identity.Conditions.YearBasis);
        Assert.Equal("catalog-market", identity.Conditions.MarketBasis);
        Assert.Equal("[\"fixture-evidence\"]", identity.Conditions.EvidenceIds);
        Assert.Equal(5290000000L, Assert.Single(graph.IdentityLinks).ModelId);
        var alias = Assert.Single(graph.IdentityAliases);
        Assert.Equal("Fiktiv Alternate", alias.Text);
        Assert.Equal("[]", alias.Conditions.Years);
        Assert.Equal(string.Empty, alias.Conditions.Markets);
        Assert.Equal(5280000000L, Assert.Single(graph.MakeAliases).MakeId);
        Assert.Equal("fixture:visual-b", Assert.Single(graph.VisualCompatibility).AssetIdentityId);
        Assert.Equal("fixture-source", Assert.Single(graph.Evidence).SourceId);
    }

    [Theory]
    [InlineData("years", "[\"2020\"]")]
    [InlineData("years", "[2020.5]")]
    [InlineData("markets", "[1]")]
    [InlineData("evidence_ids", "malformed")]
    [InlineData("specification", "[]")]
    [InlineData("specification", "{\"trim\":\"A\",\"trim\":\"B\"}")]
    public async Task InvalidStructuredIdentityFieldIsRejected(string field, string value)
    {
        var fixture = CreateFixture().Select(resource => resource.Name == "identities"
            ? WithFields(resource, (field, value)) : resource).ToArray();
        var manifest = await ReadManifestAsync(fixture);
        using var tar = CreateArchive(fixture);
        using var archive = await MeterAppArchive.ExtractAsync(tar, manifest, 1024 * 1024, CancellationToken);
        var graph = MeterAppSnapshotReader.ReadGraph(archive, CancellationToken);
        Assert.Throws<InvalidDataException>(() => graph.Identities.ToArray());
    }

    [Fact]
    public async Task PreparedSnapshotVerifiesBothDownloadsAndCleansUpTemporaryFiles()
    {
        var fixture = CreateFixture();
        var manifestBytes = CreateManifestBytes(fixture);
        using var tar = CreateArchive(fixture);
        var archiveBytes = tar.ToArray();
        var release = CreateRelease(manifestBytes, archiveBytes);
        using var client = CreateReleaseClient(manifestBytes, archiveBytes);
        var loader = new MeterAppSnapshotLoader(client, new CatalogSyncOptions
        {
            MaxArchiveBytes = archiveBytes.Length,
            MaxExtractedBytes = fixture.Sum(resource => resource.Bytes.Length),
        });
        var downloadDirectories = TemporaryDownloadDirectories();
        var catalogDirectories = TemporaryCatalogDirectories();

        using (var snapshot = await loader.PrepareAsync(release, CancellationToken))
        {
            Assert.Equal(release, snapshot.Release);
            Assert.Equal(release.Manifest.Sha256, snapshot.ManifestDigest);
            Assert.Equal(release.Archive.Sha256, snapshot.ArchiveDigest);
            Assert.Single(snapshot.ReadCore(CancellationToken).Models);
            Assert.Equal(downloadDirectories, TemporaryDownloadDirectories());
        }
        Assert.Equal(catalogDirectories, TemporaryCatalogDirectories());
    }

    [Fact]
    public async Task VerifiedSnapshotStagesLinkedCoreRowsAndRejectsAnUnlinkedSource()
    {
        await using var postgres = new PostgresFixture();
        await postgres.InitializeAsync();
        var connectionString = await postgres.CreateDatabaseAsync(CancellationToken);
        await using var host = CarTrackTestHost.Create(connectionString);
        using var hostClient = host.CreateClient();
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CarTrackDbContext>();
        await using var lease = scope.ServiceProvider.GetRequiredService<CatalogImportLease>();
        var staging = scope.ServiceProvider.GetRequiredService<ICatalogStaging>();
        Assert.True(await lease.TryAcquireAsync(CancellationToken));

        using var valid = await PrepareLinkedSnapshotAsync("fixture-source");
        using var invalid = await PrepareLinkedSnapshotAsync("missing-source");
        Assert.True(await lease.TryEnterDatabasePhaseAsync(CancellationToken));

        await using (var transaction = await db.Database.BeginTransactionAsync(CancellationToken))
        {
            var failure = await Assert.ThrowsAsync<PostgresException>(() => staging.StageCoreAsync(invalid.ReadCore(CancellationToken), CancellationToken));
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, failure.SqlState);
            await transaction.RollbackAsync(CancellationToken);
        }

        await using var retry = await db.Database.BeginTransactionAsync(CancellationToken);
        await staging.StageCoreAsync(valid.ReadCore(CancellationToken), CancellationToken);
        await using var command = new NpgsqlCommand("""
            SELECT s.source_name, s.license, m.make_name, model.model_name, model.model_id, vt.vehicle_type_name, my.year
            FROM pg_temp.cartrack_stage_model_year_sources mys
            JOIN pg_temp.cartrack_stage_sources s USING (source_id)
            JOIN pg_temp.cartrack_stage_model_years my USING (year, model_id, vehicle_type_id)
            JOIN pg_temp.cartrack_stage_models model USING (model_id, vehicle_type_id, make_id)
            JOIN pg_temp.cartrack_stage_makes m ON m.make_id = model.make_id
            JOIN pg_temp.cartrack_stage_vehicle_types vt USING (vehicle_type_id)
            """, (NpgsqlConnection)db.Database.GetDbConnection(), (NpgsqlTransaction)retry.GetDbTransaction());
        await using (var rows = await command.ExecuteReaderAsync(CancellationToken))
        {
            Assert.True(await rows.ReadAsync(CancellationToken));
            Assert.Equal("Fiktive Quelle", rows.GetString(0));
            Assert.Equal("Fixture license", rows.GetString(1));
            Assert.Equal("Fiktiv, Hersteller", rows.GetString(2));
            Assert.Equal("Fiktiv ÄÖ", rows.GetString(3));
            Assert.Equal(5290000000L, rows.GetInt64(4));
            Assert.Equal("Fiktiver Typ", rows.GetString(5));
            Assert.Equal(2020L, rows.GetInt64(6));
            Assert.False(await rows.ReadAsync(CancellationToken));
        }
        await retry.CommitAsync(CancellationToken);
    }

    private static async Task<PreparedMeterAppSnapshot> PrepareLinkedSnapshotAsync(string yearSourceId)
    {
        var fixture = CreateFixture().Select(resource => resource.Name switch
        {
            "sources" => WithRow(resource, "fixture-source,Fiktive Quelle,https://example.invalid/source,Fixture license,World,Fixture,2026-12-17,2020,2020"),
            "vehicle_types" => WithRow(resource, "Fiktiver Typ,2"),
            "makes" => WithRow(resource, "\"Fiktiv, Hersteller\",5280000000"),
            "models" => WithRow(resource, "\"Fiktiv, Hersteller\",Fiktiv ÄÖ,5290000000,2,5280000000,2020,2020,1"),
            "model_years" => WithRow(resource, "2020,5290000000,2,5280000000"),
            "model_year_sources" => WithRow(resource, $"{yearSourceId},2020,5290000000,2"),
            _ => resource,
        }).ToArray();
        var manifestBytes = CreateManifestBytes(fixture);
        using var tar = CreateArchive(fixture);
        var archiveBytes = tar.ToArray();
        using var client = CreateReleaseClient(manifestBytes, archiveBytes);
        var loader = new MeterAppSnapshotLoader(client, new CatalogSyncOptions());
        return await loader.PrepareAsync(CreateRelease(manifestBytes, archiveBytes), CancellationToken);
    }

    private static FixtureResource WithRow(FixtureResource resource, string row) => resource with
    {
        Bytes = Encoding.UTF8.GetBytes(string.Join(',', resource.Fields.Select(field => field.Name)) + "\n" + row + "\n"),
    };

    private static FixtureResource WithFields(FixtureResource resource, params (string Name, string Value)[] replacements)
    {
        var values = replacements.ToDictionary(field => field.Name, field => field.Value, StringComparer.Ordinal);
        var row = resource.Fields.Select(field => values.TryGetValue(field.Name, out var value) ? value : field.Required ? "1" : string.Empty)
            .Select(value => $"\"{value.Replace("\"", "\"\"")}\"");
        return WithRow(resource, string.Join(',', row));
    }

    [Theory]
    [InlineData("wrong_version")]
    [InlineData("archive_digest")]
    [InlineData("archive_limit")]
    [InlineData("extraction_limit")]
    public async Task UnusablePreparedSnapshotsAreRejectedAndAllTemporaryFilesAreRemoved(string corruption)
    {
        var fixture = CreateFixture();
        var manifestBytes = CreateManifestBytes(fixture);
        using var tar = CreateArchive(fixture);
        var archiveBytes = tar.ToArray();
        var release = CreateRelease(manifestBytes, archiveBytes);
        var options = new CatalogSyncOptions
        {
            MaxArchiveBytes = archiveBytes.Length,
            MaxExtractedBytes = fixture.Sum(resource => resource.Bytes.Length),
        };
        if (corruption == "wrong_version") release = release with { Tag = "v2.0.0" };
        if (corruption == "archive_digest") release = release with { Archive = release.Archive with { Sha256 = new string('0', 64) } };
        if (corruption == "archive_limit") options.MaxArchiveBytes--;
        if (corruption == "extraction_limit") options.MaxExtractedBytes--;

        var calls = 0;
        using var client = CreateReleaseClient(manifestBytes, archiveBytes, () => calls++);
        var loader = new MeterAppSnapshotLoader(client, options);
        var downloadDirectories = TemporaryDownloadDirectories();
        var catalogDirectories = TemporaryCatalogDirectories();
        await Assert.ThrowsAsync<InvalidDataException>(() => loader.PrepareAsync(release, CancellationToken));

        if (corruption == "wrong_version") Assert.Equal(1, calls);
        if (corruption == "archive_limit") Assert.Equal(0, calls);
        Assert.Equal(downloadDirectories, TemporaryDownloadDirectories());
        Assert.Equal(catalogDirectories, TemporaryCatalogDirectories());
    }

    [Fact]
    public async Task ExtractedSizeAcrossMultipleFilesIsEnforcedAndTemporaryFilesAreRemoved()
    {
        var fixture = CreateFixture();
        using var tar = CreateArchive(fixture);
        var manifest = await ReadManifestAsync(fixture);
        var previousDirectories = TemporaryCatalogDirectories();

        var exception = await Assert.ThrowsAsync<InvalidDataException>(() =>
            MeterAppArchive.ExtractAsync(tar, manifest, fixture.Sum(resource => resource.Bytes.Length) - 1, CancellationToken));

        Assert.Contains("MaxExtractedBytes", exception.Message);
        Assert.Equal(previousDirectories, TemporaryCatalogDirectories());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("unexpected")]
    [InlineData("traversal")]
    [InlineData("symlink")]
    [InlineData("wrong_hash")]
    public async Task InvalidArchivesAreRejectedAndCleanedUp(string corruption)
    {
        var fixture = CreateFixture();
        var manifest = await ReadManifestAsync(fixture);
        var previousDirectories = TemporaryCatalogDirectories();
        using var tar = CreateArchive(fixture, corruption);

        await Assert.ThrowsAsync<InvalidDataException>(() => MeterAppArchive.ExtractAsync(tar, manifest, 1024 * 1024, CancellationToken));
        Assert.Equal(previousDirectories, TemporaryCatalogDirectories());
    }

    [Theory]
    [InlineData("missing_core")]
    [InlineData("missing_identity")]
    [InlineData("missing_market")]
    [InlineData("missing_evidence")]
    [InlineData("wrong_identity_key")]
    [InlineData("wrong_alias_type")]
    [InlineData("wrong_condition_type")]
    [InlineData("unknown_resource")]
    [InlineData("unknown_field")]
    [InlineData("duplicate")]
    [InlineData("wrong_key")]
    [InlineData("missing_required_field")]
    [InlineData("wrong_core_type")]
    [InlineData("optional_required_field")]
    [InlineData("unsafe_path")]
    [InlineData("invalid_hash")]
    public async Task InvalidManifestsAreRejected(string corruption)
    {
        var fixture = CreateFixture();
        await Assert.ThrowsAsync<InvalidDataException>(() => ReadManifestAsync(fixture, corruption));
    }

    [Fact]
    public async Task CancelledExtractionRemovesItsTemporaryDirectory()
    {
        var fixture = CreateFixture();
        var manifest = await ReadManifestAsync(fixture);
        using var tar = CreateArchive(fixture);
        var previousDirectories = TemporaryCatalogDirectories();
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            MeterAppArchive.ExtractAsync(tar, manifest, 1024 * 1024, cancelled.Token));
        Assert.Equal(previousDirectories, TemporaryCatalogDirectories());
    }

    private static string[] TemporaryCatalogDirectories() =>
        Directory.GetDirectories(Path.GetTempPath(), "cartrack-catalog-*").Order(StringComparer.Ordinal).ToArray();

    private static string[] TemporaryDownloadDirectories() =>
        Directory.GetDirectories(Path.GetTempPath(), "cartrack-meterapp-download-*").Order(StringComparer.Ordinal).ToArray();

    internal static (byte[] Manifest, byte[] Archive) CreateImportFixture(string version, string modelName)
    {
        var fixture = CreateFixture().Select(resource => resource.Name switch
        {
            "sources" => WithFields(resource, ("source_id", "fixture-source"), ("source_name", "Fiktive Quelle"),
                ("source_url", "https://example.invalid/source"), ("license", "Fixture license"), ("region", "World"),
                ("description", "Fiktive Daten"), ("retrieved_at", "2026-12-17"), ("year_from", "2020"), ("year_to", "2021")),
            "vehicle_types" => WithFields(resource, ("vehicle_type_name", "Fiktiver Typ")),
            "makes" => WithFields(resource, ("make_id", "5280000000"), ("make_name", "Fiktiver Hersteller")),
            "models" => WithFields(resource, ("model_id", "5290000000"), ("make_id", "5280000000"), ("model_name", modelName),
                ("make_name", "Fiktiver Hersteller"), ("first_year", "2020"), ("last_year", "2020"), ("year_count", "1")),
            "model_years" => WithFields(resource, ("year", "2020"), ("model_id", "5290000000"), ("make_id", "5280000000")),
            "model_year_sources" => WithFields(resource, ("year", "2020"), ("model_id", "5290000000"), ("source_id", "fixture-source")),
            "model_year_markets" => WithFields(resource, ("year", "2020"), ("model_id", "5290000000"), ("market", "DE")),
            "market_reviewed_makes" => WithFields(resource, ("make_id", "5280000000"), ("year_from", "2020"), ("year_to", "2021"), ("reviewed_at", "2026-12-17")),
            "market_line_names" => WithFields(resource, ("make_id", "5280000000"), ("model_name", modelName)),
            "market_offers" => WithFields(resource, ("offer_id", "fixture-offer"), ("make_id", "5280000000"), ("year_from", "2020"), ("year_to", "2021"), ("markets", "[\"DE\"]")),
            "identities" => WithFields(resource, ("identity_id", "fixture-visual"), ("kind", "visual"), ("make_id", "5280000000"),
                ("name", "Fiktive Identität"), ("evidence_ids", "[\"fixture-evidence\"]")),
            "identity_links" => WithFields(resource, ("identity_id", "fixture-visual"), ("year", "2020"), ("model_id", "5290000000"),
                ("make_id", "5280000000"), ("relation", "describes"), ("evidence_ids", "[\"fixture-evidence\"]")),
            "identity_aliases" => WithFields(resource, ("identity_id", "fixture-visual"), ("text", "Fiktiver Alias"), ("kind", "alternate"), ("evidence_ids", "[\"fixture-evidence\"]")),
            "make_aliases" => WithFields(resource, ("make_id", "5280000000"), ("text", "Fiktiver Herstelleralias"), ("evidence_ids", "[\"fixture-evidence\"]")),
            "visual_compatibility" => WithFields(resource, ("rule_id", "fixture-rule"), ("requested_identity_id", "fixture-visual"),
                ("asset_identity_id", "fixture-visual"), ("decision", "allow"), ("rationale", "Fiktiver Beleg"), ("reviewed_by", "fixture-reviewer"),
                ("reviewed_at", "2026-12-17"), ("revision", "fixture-1"), ("evidence_ids", "[\"fixture-evidence\"]")),
            "evidence" => WithFields(resource, ("evidence_id", "fixture-evidence"), ("source_id", "missing-source"),
                ("url", "https://example.invalid/evidence"), ("retrieved_at", "2026-12-17"), ("note", "Fiktiver Beleg")),
            _ => throw new InvalidOperationException("Unknown fixture resource."),
        }).ToArray();
        using var archive = CreateArchive(fixture);
        return (CreateManifestBytes(fixture, version: version), archive.ToArray());
    }

    private static FixtureResource[] CreateFixture() =>
    [
        CreateResource("sources", ["source_id"],
            ["source_id", "source_name", "source_url", "license", "region", "description", "retrieved_at"], ["year_from", "year_to"]),
        CreateResource("vehicle_types", ["vehicle_type_id"], ["vehicle_type_name"], ["vehicle_type_id"]),
        CreateResource("makes", ["make_id"], ["make_name"], ["make_id"]),
        CreateResource("models", ["model_id", "vehicle_type_id"], ["make_name", "model_name"],
            ["model_id", "vehicle_type_id", "make_id", "first_year", "last_year", "year_count"]),
        CreateResource("model_years", ["year", "model_id", "vehicle_type_id"], [], ["year", "model_id", "vehicle_type_id", "make_id"]),
        CreateResource("model_year_sources", ["year", "model_id", "vehicle_type_id", "source_id"], ["source_id"],
            ["year", "model_id", "vehicle_type_id"]),
        CreateResource("model_year_markets", ["year", "model_id", "vehicle_type_id", "market"], ["market"],
            ["year", "model_id", "vehicle_type_id"]),
        CreateResource("market_reviewed_makes", ["make_id"], ["reviewed_at"], ["make_id", "year_from", "year_to"]),
        CreateResource("market_line_names", ["make_id", "line", "model_name"], ["model_name"], ["make_id", "line"]),
        CreateResource("market_offers", ["offer_id"], ["offer_id"], ["make_id", "year_from", "year_to"], ["markets", "model_names"]),
        CreateResource("identities", ["identity_id"], ["identity_id", "kind", "name"], ["make_id", "vehicle_type_id"],
            ["parent_id", "body_style", "appearance_revision", "names", "codes", "specification", "exterior_differences", "years", "markets", "year_basis", "market_basis", "evidence_ids"]),
        CreateResource("identity_links", ["identity_id", "year", "model_id", "vehicle_type_id", "relation"], ["identity_id", "relation"],
            ["year", "model_id", "vehicle_type_id", "make_id"], ["evidence_ids"]),
        CreateResource("identity_aliases", ["alias"], ["text", "identity_id", "kind"], ["alias"], ["years", "markets", "year_basis", "market_basis", "evidence_ids"]),
        CreateResource("make_aliases", ["alias"], ["text"], ["alias", "make_id"], ["years", "markets", "year_basis", "market_basis", "evidence_ids"]),
        CreateResource("visual_compatibility", ["rule_id"], ["rule_id", "requested_identity_id", "asset_identity_id", "decision", "rationale",
            "reviewed_by", "reviewed_at", "revision"], [], ["years", "markets", "year_basis", "market_basis", "evidence_ids"]),
        CreateResource("evidence", ["evidence_id"], ["evidence_id", "source_id", "url", "retrieved_at", "note"], []),
    ];

    private static FixtureResource CreateResource(string name, string[] keys, string[] strings, string[] integers, string[]? optionalStrings = null)
    {
        var fields = strings.Select(field => new MeterAppField(field, "string", true))
            .Concat(integers.Select(field => new MeterAppField(field, "integer", true)))
            .Concat((optionalStrings ?? []).Select(field => new MeterAppField(field, "string", false))).ToArray();
        var csv = string.Join(',', fields.Select(field => field.Name)) + "\n" + string.Join(',', fields.Select(field => field.Required ? "1" : string.Empty)) + "\n";
        return new FixtureResource(name, keys, fields, Encoding.UTF8.GetBytes(csv));
    }

    private static async Task<MeterAppManifest> ReadManifestAsync(FixtureResource[] fixture, string? corruption = null)
    {
        using var json = new MemoryStream(CreateManifestBytes(fixture, corruption));
        return await MeterAppManifest.ReadAsync(json, CancellationToken);
    }

    private static byte[] CreateManifestBytes(FixtureResource[] fixture, string? corruption = null, string version = "1.0.0")
    {
        var resources = fixture.ToList();
        if (corruption == "missing_core") resources.RemoveAt(0);
        if (corruption == "missing_identity") resources.RemoveAll(resource => resource.Name == "identities");
        if (corruption == "missing_market") resources.RemoveAll(resource => resource.Name == "model_year_markets");
        if (corruption == "missing_evidence") resources.RemoveAll(resource => resource.Name == "evidence");
        if (corruption == "unknown_resource") resources.Add(CreateResource("unknown", ["id"], ["id"], []));
        if (corruption == "duplicate") resources.Add(resources[0]);

        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            name = "vehicle-db",
            version,
            resources = resources.Select(resource => new
            {
                name = resource.Name,
                path = corruption == "unsafe_path" ? "../file.csv" : $"csv/{resource.Name}.csv",
                rows = 1,
                sha256 = corruption == "invalid_hash" ? "invalid" : Convert.ToHexString(SHA256.HashData(resource.Bytes)),
                schema = new
                {
                    fields = resource.Fields
                        .Where(field => corruption != "missing_required_field" || field.Name != "model_name")
                        .Concat(corruption == "unknown_field" && resource.Name == "identities" ? [new MeterAppField("unknown", "string", false)] : [])
                        .Select(field => new
                        {
                            name = field.Name,
                            type = (corruption == "wrong_core_type" && field.Name == "model_id") ||
                                (corruption == "wrong_alias_type" && resource.Name == "identity_aliases" && field.Name == "alias") ? "string" :
                                corruption == "wrong_condition_type" && resource.Name == "identities" && field.Name == "years" ? "integer" : field.Type,
                            constraints = new { required = field.Required && (corruption != "optional_required_field" || field.Name != "model_name") },
                        }),
                    primaryKey = corruption == "wrong_key" && resource.Name == "models" ? ["model_id"] :
                        corruption == "wrong_identity_key" && resource.Name == "identity_links" ? ["identity_id", "year"] : resource.Keys,
                },
            }),
        });
    }

    private static MemoryStream CreateArchive(FixtureResource[] fixture, string? corruption = null)
    {
        var compressed = new MemoryStream();
        using (var gzip = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            using (var tar = new TarWriter(gzip, TarEntryFormat.Gnu, leaveOpen: true))
            {
                tar.WriteEntry(CreateTarEntry(TarEntryType.Directory, "csv/"));
                foreach (var resource in fixture)
                {
                    if (corruption == "missing" && resource == fixture[^1]) continue;
                    var contents = corruption == "wrong_hash" ? "invalid"u8.ToArray() : resource.Bytes;
                    WriteFile(tar, $"csv/{resource.Name}.csv", contents);
                }

                if (corruption == "duplicate") WriteFile(tar, $"csv/{fixture[0].Name}.csv", fixture[0].Bytes);
                if (corruption == "unexpected") WriteFile(tar, "csv/unlisted.csv", []);
                if (corruption == "traversal") WriteFile(tar, "../escape.csv", []);
                if (corruption == "symlink")
                {
                    var symlink = CreateTarEntry(TarEntryType.SymbolicLink, "csv/symlink.csv");
                    symlink.LinkName = "../escape.csv";
                    tar.WriteEntry(symlink);
                }
            }
            gzip.Write(new byte[4096]);
        }

        compressed.Position = 0;
        return compressed;
    }

    private static void WriteFile(TarWriter tar, string name, byte[] bytes)
    {
        using var data = new MemoryStream(bytes);
        var entry = CreateTarEntry(TarEntryType.RegularFile, name);
        entry.DataStream = data;
        tar.WriteEntry(entry);
    }

    private static GnuTarEntry CreateTarEntry(TarEntryType type, string name) => new(type, name)
    {
        ModificationTime = DateTimeOffset.UnixEpoch,
        AccessTime = DateTimeOffset.UnixEpoch,
        ChangeTime = DateTimeOffset.UnixEpoch,
    };

    private sealed record FixtureResource(string Name, string[] Keys, MeterAppField[] Fields, byte[] Bytes);

    private static MeterAppRelease CreateRelease(byte[] manifest, byte[] archive) => new(42, "v1.0.0",
        new MeterAppAsset(1, "datapackage.json", manifest.Length, Convert.ToHexStringLower(SHA256.HashData(manifest))),
        new MeterAppAsset(2, "vehicle-db.csv.tar.gz", archive.Length, Convert.ToHexStringLower(SHA256.HashData(archive))));

    private static MeterAppReleaseClient CreateReleaseClient(byte[] manifest, byte[] archive, Action? onCall = null) =>
        new(new HttpClient(new SnapshotHandler(manifest, archive, onCall)), "MeterApp/vehicle-db", null, TimeProvider.System);

    private sealed class SnapshotHandler(byte[] manifest, byte[] archive, Action? onCall) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            onCall?.Invoke();
            var bytes = request.RequestUri?.AbsolutePath switch
            {
                "/repos/MeterApp/vehicle-db/releases/assets/1" => manifest,
                "/repos/MeterApp/vehicle-db/releases/assets/2" => archive,
                _ => throw new InvalidOperationException("Unexpected asset URL."),
            };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) });
        }
    }
}
