using CarTrack.Application.Catalog;
using CarTrack.Domain.Catalog;

namespace CarTrack.VehicleCatalog.Providers.MeterApp;

public sealed class PreparedMeterAppSnapshot(
    MeterAppRelease release, string manifestDigest, string archiveDigest, MeterAppArchive archive) : IPreparedCatalogSnapshot
{
    public MeterAppRelease Release { get; } = release;
    public CatalogReleaseMetadata Metadata => Release.ToMetadata();
    public string ManifestDigest { get; } = manifestDigest;
    public string ArchiveDigest { get; } = archiveDigest;
    public CatalogCoreSnapshot ReadCore(CancellationToken cancellationToken) => MeterAppSnapshotReader.ReadCore(archive, cancellationToken);
    public CatalogGraphSnapshot ReadGraph(CancellationToken cancellationToken) => MeterAppSnapshotReader.ReadGraph(archive, cancellationToken);

    public void Dispose() => archive.Dispose();
}

public sealed class MeterAppSnapshotLoader(MeterAppReleaseClient client, CatalogSyncOptions options)
{
    public async Task<PreparedMeterAppSnapshot> PrepareAsync(MeterAppRelease release, CancellationToken cancellationToken)
    {
        if (release.Archive.Size > options.MaxArchiveBytes)
            throw new InvalidDataException("MeterApp archive exceeds MaxArchiveBytes.");

        var directory = Directory.CreateTempSubdirectory($"cartrack-meterapp-download-{Environment.ProcessId}-");
        MeterAppArchive? extracted = null;
        try
        {
            await using var manifestFile = OpenFile(directory, "manifest.json");
            var manifestDigest = await client.DownloadAsync(release.Manifest, manifestFile, release.Manifest.Size,
                options.MetadataTimeout, cancellationToken);
            manifestFile.Position = 0;
            var manifest = await MeterAppManifest.ReadAsync(manifestFile, cancellationToken);
            if ($"v{manifest.Version}" != release.Tag)
                throw new InvalidDataException("MeterApp manifest version does not match the selected release.");

            await using var archiveFile = OpenFile(directory, "archive.tar.gz");
            var archiveDigest = await client.DownloadAsync(release.Archive, archiveFile, options.MaxArchiveBytes,
                options.DownloadTimeout, cancellationToken);
            archiveFile.Position = 0;
            extracted = await MeterAppArchive.ExtractAsync(archiveFile, manifest, options.MaxExtractedBytes, cancellationToken);
            return new PreparedMeterAppSnapshot(release, manifestDigest, archiveDigest, extracted);
        }
        catch
        {
            extracted?.Dispose();
            throw;
        }
        finally
        {
            try
            {
                directory.Delete(recursive: true);
            }
            catch
            {
                // A failed download cleanup must also release any extracted files.
                extracted?.Dispose();
                throw;
            }
        }
    }

    private static FileStream OpenFile(DirectoryInfo directory, string name) => new(Path.Combine(directory.FullName, name),
        FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, bufferSize: 64 * 1024, FileOptions.Asynchronous);
}
