using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

namespace CarTrack.VehicleCatalog.Providers.MeterApp;

public sealed class MeterAppArchive : IDisposable
{
    private readonly DirectoryInfo directory;
    private readonly MeterAppManifest manifest;

    private MeterAppArchive(DirectoryInfo directory, MeterAppManifest manifest)
    {
        this.directory = directory;
        this.manifest = manifest;
    }

    public MeterAppManifest Manifest => manifest;

    public static async Task<MeterAppArchive> ExtractAsync(Stream compressedArchive, MeterAppManifest manifest,
        long maxExtractedBytes, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxExtractedBytes);
        var directory = Directory.CreateTempSubdirectory($"cartrack-catalog-{Environment.ProcessId}-");
        try
        {
            await ExtractResourcesAsync(compressedArchive, manifest, directory.FullName, maxExtractedBytes, cancellationToken);
            return new MeterAppArchive(directory, manifest);
        }
        catch
        {
            directory.Delete(recursive: true);
            throw;
        }
    }

    public Stream OpenResource(string name)
    {
        if (!manifest.Resources.ContainsKey(name))
            throw new ArgumentException("Unknown MeterApp resource.", nameof(name));

        return File.OpenRead(Path.Combine(directory.FullName, $"{name}.csv"));
    }

    private static async Task ExtractResourcesAsync(Stream compressedArchive, MeterAppManifest manifest,
        string destination, long limit, CancellationToken cancellationToken)
    {
        await using var gzip = new GZipStream(compressedArchive, CompressionMode.Decompress, leaveOpen: true);
        await using var tar = new TarReader(gzip, leaveOpen: true);
        var resourcesByPath = manifest.Resources.Values.ToDictionary(resource => resource.Path, StringComparer.Ordinal);
        var extracted = new HashSet<string>(StringComparer.Ordinal);
        var remaining = limit;
        var buffer = new byte[64 * 1024];

        while (await tar.GetNextEntryAsync(copyData: false, cancellationToken) is { } entry)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (entry.EntryType == TarEntryType.Directory && entry.Name is "csv" or "csv/")
                continue;

            if (entry.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile) ||
                !resourcesByPath.TryGetValue(entry.Name, out var resource) || !extracted.Add(resource.Name))
                throw new InvalidDataException("Unexpected, unsafe or duplicate MeterApp archive entry.");

            if (entry.Length > remaining)
                throw new InvalidDataException("MeterApp archive exceeds MaxExtractedBytes.");

            await using var file = new FileStream(Path.Combine(destination, $"{resource.Name}.csv"), FileMode.CreateNew,
                FileAccess.Write, FileShare.None, bufferSize: buffer.Length, useAsync: true);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long written = 0;
            if (entry.DataStream is { } data)
            {
                int count;
                while ((count = await data.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    if (count > remaining)
                        throw new InvalidDataException("MeterApp archive exceeds MaxExtractedBytes.");
                    remaining -= count;
                    written += count;
                    hash.AppendData(buffer.AsSpan(0, count));
                    await file.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                }
            }

            if (written != entry.Length || !Convert.ToHexString(hash.GetHashAndReset()).Equals(resource.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("MeterApp CSV SHA-256 or archive length mismatch.");
        }

        if (extracted.Count != resourcesByPath.Count)
            throw new InvalidDataException("MeterApp archive is missing a manifest resource.");

        // GNU tar pads to a block boundary. Consume only bounded zero padding and the gzip trailer.
        var padding = 0;
        int paddingBytes;
        while ((paddingBytes = await gzip.ReadAsync(buffer, cancellationToken)) > 0)
        {
            padding += paddingBytes;
            if (padding > buffer.Length || buffer.AsSpan(0, paddingBytes).ContainsAnyExcept((byte)0))
                throw new InvalidDataException("Unexpected trailing content in the MeterApp archive.");
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(directory.FullName))
            directory.Delete(recursive: true);
    }
}
