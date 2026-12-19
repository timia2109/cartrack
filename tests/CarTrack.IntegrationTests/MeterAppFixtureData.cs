using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CarTrack.VehicleCatalog.Providers.MeterApp;
using Xunit;

namespace CarTrack.IntegrationTests;

internal static class MeterAppFixtureData
{
    internal static FixtureResource WithRow(FixtureResource resource, string row) => resource with
    {
        Bytes = Encoding.UTF8.GetBytes(string.Join(',', resource.Fields.Select(field => field.Name)) + "\n" + row + "\n"),
    };

    internal static FixtureResource WithFields(FixtureResource resource, params (string Name, string Value)[] replacements)
    {
        var values = replacements.ToDictionary(field => field.Name, field => field.Value, StringComparer.Ordinal);
        var row = resource.Fields.Select(field => values.TryGetValue(field.Name, out var value) ? value : field.Required ? "1" : string.Empty)
            .Select(value => $"\"{value.Replace("\"", "\"\"")}\"");
        return WithRow(resource, string.Join(',', row));
    }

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

    internal static FixtureResource[] CreateFixture() =>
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

    internal static FixtureResource CreateResource(string name, string[] keys, string[] strings, string[] integers, string[]? optionalStrings = null)
    {
        var fields = strings.Select(field => new MeterAppField(field, "string", true))
            .Concat(integers.Select(field => new MeterAppField(field, "integer", true)))
            .Concat((optionalStrings ?? []).Select(field => new MeterAppField(field, "string", false))).ToArray();
        var csv = string.Join(',', fields.Select(field => field.Name)) + "\n" + string.Join(',', fields.Select(field => field.Required ? "1" : string.Empty)) + "\n";
        return new FixtureResource(name, keys, fields, Encoding.UTF8.GetBytes(csv));
    }

    internal static async Task<MeterAppManifest> ReadManifestAsync(FixtureResource[] fixture, string? corruption = null)
    {
        using var json = new MemoryStream(CreateManifestBytes(fixture, corruption));
        return await MeterAppManifest.ReadAsync(json, TestContext.Current.CancellationToken);
    }

    internal static byte[] CreateManifestBytes(FixtureResource[] fixture, string? corruption = null, string version = "1.0.0")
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

    internal static MemoryStream CreateArchive(FixtureResource[] fixture, string? corruption = null)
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

    internal static void WriteFile(TarWriter tar, string name, byte[] bytes)
    {
        using var data = new MemoryStream(bytes);
        var entry = CreateTarEntry(TarEntryType.RegularFile, name);
        entry.DataStream = data;
        tar.WriteEntry(entry);
    }

    internal static GnuTarEntry CreateTarEntry(TarEntryType type, string name) => new(type, name)
    {
        ModificationTime = DateTimeOffset.UnixEpoch,
        AccessTime = DateTimeOffset.UnixEpoch,
        ChangeTime = DateTimeOffset.UnixEpoch,
    };

    internal sealed record FixtureResource(string Name, string[] Keys, MeterAppField[] Fields, byte[] Bytes);

}
