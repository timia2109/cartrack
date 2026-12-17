using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CarTrack.VehicleCatalog.Providers.MeterApp;
using CarTrack.VehicleCatalog;
using Xunit;

namespace CarTrack.IntegrationTests;

public sealed class MeterAppArchiveTests
{
    private static CancellationToken CancellationToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ValidSnapshotCanBeReadAtTheExactExtractedSizeLimitAndIsRemovedOnDisposal()
    {
        var fixture = CreateFixture();
        var manifest = await ReadManifestAsync(fixture);
        Assert.Equal("1.0.0", manifest.Version);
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
        var snapshot = MeterAppCoreSnapshotReader.Read(archive, CancellationToken);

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
    ];

    private static FixtureResource CreateResource(string name, string[] keys, string[] strings, string[] integers)
    {
        var fields = strings.Select(field => new MeterAppField(field, "string", true))
            .Concat(integers.Select(field => new MeterAppField(field, "integer", true))).ToArray();
        var csv = string.Join(',', fields.Select(field => field.Name)) + "\n" + string.Join(',', fields.Select(_ => "1")) + "\n";
        return new FixtureResource(name, keys, fields, Encoding.UTF8.GetBytes(csv));
    }

    private static async Task<MeterAppManifest> ReadManifestAsync(FixtureResource[] fixture, string? corruption = null)
    {
        using var json = new MemoryStream(CreateManifestBytes(fixture, corruption));
        return await MeterAppManifest.ReadAsync(json, CancellationToken);
    }

    private static byte[] CreateManifestBytes(FixtureResource[] fixture, string? corruption = null)
    {
        var resources = fixture.ToList();
        if (corruption == "missing_core") resources.RemoveAt(0);
        if (corruption == "duplicate") resources.Add(resources[0]);

        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            name = "vehicle-db",
            version = "1.0.0",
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
                        .Select(field => new
                        {
                            name = field.Name,
                            type = corruption == "wrong_core_type" && field.Name == "model_id" ? "string" : field.Type,
                            constraints = new { required = field.Required && (corruption != "optional_required_field" || field.Name != "model_name") },
                        }),
                    primaryKey = corruption == "wrong_key" && resource.Name == "models" ? ["model_id"] : resource.Keys,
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
                tar.WriteEntry(new GnuTarEntry(TarEntryType.Directory, "csv/"));
                foreach (var resource in fixture)
                {
                    if (corruption == "missing" && resource == fixture[^1]) continue;
                    var contents = corruption == "wrong_hash" ? "invalid"u8.ToArray() : resource.Bytes;
                    WriteFile(tar, $"csv/{resource.Name}.csv", contents);
                }

                if (corruption == "duplicate") WriteFile(tar, $"csv/{fixture[0].Name}.csv", fixture[0].Bytes);
                if (corruption == "unexpected") WriteFile(tar, "csv/unlisted.csv", []);
                if (corruption == "traversal") WriteFile(tar, "../escape.csv", []);
                if (corruption == "symlink") tar.WriteEntry(new GnuTarEntry(TarEntryType.SymbolicLink, "csv/symlink.csv") { LinkName = "../escape.csv" });
            }
            gzip.Write(new byte[4096]);
        }

        compressed.Position = 0;
        return compressed;
    }

    private static void WriteFile(TarWriter tar, string name, byte[] bytes)
    {
        using var data = new MemoryStream(bytes);
        tar.WriteEntry(new GnuTarEntry(TarEntryType.RegularFile, name) { DataStream = data });
    }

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
