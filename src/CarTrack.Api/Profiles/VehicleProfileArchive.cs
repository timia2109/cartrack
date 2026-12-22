using System.Buffers.Binary;
using System.Data;
using CarTrack.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using CarTrack.Api.History;
using CarTrack.Application.Images;
using CarTrack.Application.Plates;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.Images;
using CarTrack.Domain.Plates;
using CarTrack.VehicleImages;
using Microsoft.Extensions.Options;

namespace CarTrack.Api.Profiles;

internal sealed class VehicleProfileArchive(CarTrackDbContext db, VehicleService vehicles, VehicleTechnicalDetailsService technical, PlateService plates,
    VehicleImageService gallery, ProfileCatalogIdentity catalog, VehicleProfileImport importer, IVehicleImageProcessor processor,
    VehicleImageAdmission admission, VehicleImageOptions limits, IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions> json)
{
    public const int MaxArchiveBytes = 100_000_000;
    private const int MaxManifestBytes = 1_000_000;
    private const string Manifest = "profile.json";
    private static readonly uint[] CrcTable = CreateCrcTable();
    private readonly JsonSerializerOptions serializer = new(json.Value.SerializerOptions) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    public async Task<byte[]?> ExportAsync(Guid userId, Guid vehicleId, bool includeVin, bool includePlates, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        var vehicle = await vehicles.FindActiveAsync(userId, vehicleId, cancellationToken);
        if (vehicle is null) return null;
        var model = await catalog.ExportAsync(vehicle, cancellationToken);
        var technicalProfile = (await technical.FindAsync(userId, vehicleId, cancellationToken))?.GetProfile();
        var assignments = includePlates ? await plates.ReadAssignmentsAsync(userId, vehicleId, cancellationToken) : [];
        if (assignments is null) return null;
        var portablePlates = assignments.Select(plate => new PortablePlate(plate.Plate.CountryCode, plate.Plate.DisplayValue,
            HistoricalDateInput.From(plate.Assignment.ValidFrom)!, HistoricalDateInput.From(plate.Assignment.ValidUntil), plate.Assignment.IsPrimary)).ToArray();
        var images = await gallery.ReadAsync(userId, vehicleId, cancellationToken);
        if (images is null) return null;
        var portableImages = images.Images.Select(image => new PortableImage(image.Id == images.MainImageId, image.Width, image.Height,
            image.Source == VehicleImageSource.Wikimedia ? new WikimediaAttribution(image.SourceTitle!, image.SourceUrl!, image.Author!, image.LicenseName!, image.LicenseUrl!, image.Credit, image.Changes!) : null)).ToArray();
        var profile = new PortableProfile(1, PortableVehicle.From(vehicle, includeVin), model, technicalProfile, portablePlates, portableImages);
        var manifest = JsonSerializer.SerializeToUtf8Bytes(profile, serializer);
        if (manifest.Length > MaxManifestBytes) throw Limit();
        long total = manifest.Length;
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            await WriteAsync(zip, Manifest, manifest, cancellationToken);
            for (var index = 0; index < images.Images.Count; index++)
            {
                foreach (var thumbnail in new[] { false, true })
                {
                    var data = await gallery.ReadContentAsync(userId, vehicleId, images.Images[index].Id, thumbnail, cancellationToken);
                    if (data is null) throw new ProfileArchiveException("profile_changed");
                    total += data.Length;
                    if (total > MaxArchiveBytes || data.Length > limits.MaxUploadBytes) throw Limit();
                    await WriteAsync(zip, ImagePath(index, thumbnail), data, cancellationToken);
                }
            }
        }
        if (buffer.Length > MaxArchiveBytes) throw Limit();
        await transaction.CommitAsync(cancellationToken);
        return buffer.ToArray();
    }

    public async Task<Guid> ImportAsync(Guid userId, Stream input, long? contentLength, CancellationToken cancellationToken)
    {
        if (contentLength == 0) throw Invalid();
        byte[] bytes;
        try { bytes = await LimitedImageRead.ReadAsync(input, MaxArchiveBytes, contentLength, cancellationToken); }
        catch (VehicleImageException) { throw Limit(); }
        using var stream = new MemoryStream(bytes, writable: false);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        if (zip.Entries.Count > 1 + 2 * limits.MaxImagesPerVehicle || zip.Entries.Sum(entry => (decimal)entry.Length) > MaxArchiveBytes) throw Limit();
        if (zip.Entries.Count == 0 || zip.Entries.Select(entry => entry.FullName).Distinct(StringComparer.Ordinal).Count() != zip.Entries.Count) throw Invalid();
        var entry = zip.GetEntry(Manifest) ?? throw Invalid();
        var manifestBytes = await ReadAsync(entry, MaxManifestBytes, cancellationToken);
        var profile = JsonSerializer.Deserialize<PortableProfile>(manifestBytes, serializer) ?? throw Invalid();
        if (profile.FormatVersion != 1) throw new ProfileArchiveException("unsupported_profile_version");
        if (profile.Vehicle is null || profile.Images is null || profile.Plates is null || profile.Images.Any(image => image is null) ||
            profile.Plates.Any(plate => plate is null || plate.ValidFrom is null) || profile.Images.Count > limits.MaxImagesPerVehicle ||
            profile.Images.Count(image => image.IsPrimary) > 1 || zip.Entries.Count != 1 + 2 * profile.Images.Count) throw Invalid();
        if (!limits.Enabled && profile.Images.Count > 0) throw new VehicleImageException("images_disabled");
        var preparedImages = new List<ImportedImage>();
        for (var index = 0; index < profile.Images.Count; index++)
        {
            var image = profile.Images[index];
            var full = await ReadAsync(zip.GetEntry(ImagePath(index, false)) ?? throw Invalid(), limits.MaxUploadBytes, cancellationToken);
            var thumbnail = await ReadAsync(zip.GetEntry(ImagePath(index, true)) ?? throw Invalid(), limits.MaxUploadBytes, cancellationToken);
            using var lease = await admission.AcquireAsync(cancellationToken);
            await ValidateImageAsync(full, image.Width, image.Height, limits.MaxEdgePixels, cancellationToken);
            await ValidateImageAsync(thumbnail, null, null, limits.ThumbnailMaxEdgePixels, cancellationToken);
            if (image.Attribution is { } attribution) ValidateAttribution(attribution);
            preparedImages.Add(new(new ProcessedVehicleImage(full, thumbnail, image.Width, image.Height), image.Attribution, image.IsPrimary));
        }
        var importedPlates = profile.Plates.Select(plate => new ImportedPlate(plate.CountryCode, plate.DisplayValue, new PlateAssignmentProfile
        { ValidFrom = plate.ValidFrom.ToHistoricalDate(), ValidUntil = plate.ValidUntil?.ToHistoricalDate(), IsPrimary = plate.IsPrimary })).ToArray();
        var resolved = await catalog.ResolveAsync(profile.Vehicle.ToProfile(), profile.Catalog, cancellationToken);
        return await importer.ImportAsync(userId, resolved, profile.Technical, importedPlates, preparedImages, cancellationToken);
    }

    private async Task ValidateImageAsync(byte[] data, int? width, int? height, int maximumEdge, CancellationToken cancellationToken)
    {
        if (ImageSignature.Detect(data) != SourceImageFormat.Webp || CleanWebpSize(data) is not { } size ||
            size.Width > maximumEdge || size.Height > maximumEdge || width is { } w0 && w0 != size.Width || height is { } h0 && h0 != size.Height) throw Invalid();
        // Decode every imported rendition using the same sandboxed image processor as uploads. Keep the
        // existing optimized bytes so a portable profile roundtrip does not introduce another lossy encode.
        var checkedImage = await processor.ProcessAsync(data, cancellationToken);
        if (width is { } w && w != checkedImage.Width || height is { } h && h != checkedImage.Height ||
            checkedImage.Width != size.Width || checkedImage.Height != size.Height) throw Invalid();
    }

    private static (int Width, int Height)? CleanWebpSize(ReadOnlySpan<byte> bytes)
    {
        var offset = 12;
        (int Width, int Height)? dimensions = null;
        while (offset + 8 <= bytes.Length)
        {
            var kind = bytes.Slice(offset, 4);
            var length = BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(offset + 4, 4));
            if (length > bytes.Length - offset - 8) return null;
            var data = bytes.Slice(offset + 8, (int)length);
            if (kind.SequenceEqual("VP8 "u8) && length >= 10 && data.Slice(3, 3).SequenceEqual(new byte[] { 0x9d, 0x01, 0x2a }))
            {
                if (dimensions is not null) return null;
                dimensions = (BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(6, 2)) & 0x3fff,
                    BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(8, 2)) & 0x3fff);
            }
            else if (kind.SequenceEqual("VP8L"u8) && length >= 5 && data[0] == 0x2f)
            {
                if (dimensions is not null) return null;
                var packed = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(1, 4));
                dimensions = ((int)(packed & 0x3fff) + 1, (int)((packed >> 14) & 0x3fff) + 1);
            }
            else if (!(kind.SequenceEqual("VP8X"u8) && length == 10 && (data[0] & ~0x10) == 0) && !kind.SequenceEqual("ALPH"u8)) return null;
            offset += 8 + (int)length + ((int)length & 1);
        }
        return offset == bytes.Length ? dimensions : null;
    }

    private static void ValidateAttribution(WikimediaAttribution attribution)
    {
        if (!WikimediaLicense.TryNormalize(attribution.LicenseName, attribution.LicenseUrl, out var name, out var url) ||
            name != attribution.LicenseName || url != attribution.LicenseUrl || !Uri.TryCreate(attribution.SourceUrl, UriKind.Absolute, out var source) ||
            source.Scheme != "https" || source.Host != "commons.wikimedia.org" || !source.AbsolutePath.StartsWith("/wiki/File:", StringComparison.Ordinal) ||
            !source.IsDefaultPort || source.UserInfo.Length != 0 || string.IsNullOrWhiteSpace(attribution.Title) ||
            string.IsNullOrWhiteSpace(attribution.Author) || string.IsNullOrWhiteSpace(attribution.Changes)) throw Invalid();
    }

    private static string ImagePath(int index, bool thumbnail) => $"images/{index:D4}{(thumbnail ? "-thumb" : "")}.webp";
    private static async Task WriteAsync(ZipArchive zip, string path, byte[] bytes, CancellationToken cancellationToken)
    {
        using var stream = zip.CreateEntry(path, CompressionLevel.NoCompression).Open();
        await stream.WriteAsync(bytes, cancellationToken);
    }

    private static async Task<byte[]> ReadAsync(ZipArchiveEntry entry, int limit, CancellationToken cancellationToken)
    {
        using var stream = entry.Open();
        try
        {
            var data = await LimitedImageRead.ReadAsync(stream, limit, entry.Length, cancellationToken);
            if (data.LongLength != entry.Length || ZipChecksum(data) != entry.Crc32) throw Invalid();
            return data;
        }
        catch (VehicleImageException) { throw Limit(); }
    }

    // CRC-32 (ISO-HDLC), as used by ZIP. ZipArchive exposes the stored checksum;
    // verify it against the actual decompressed bytes before interpreting an entry.
    private static uint ZipChecksum(ReadOnlySpan<byte> data)
    {
        var remainder = uint.MaxValue;
        foreach (var value in data)
            remainder = (remainder >> 8) ^ CrcTable[(byte)(remainder ^ value)];
        return ~remainder;
    }

    private static uint[] CreateCrcTable()
    {
        const uint polynomial = 0xedb88320;
        var table = new uint[256];
        for (uint value = 0; value < table.Length; value++)
        {
            var remainder = value;
            for (var bit = 0; bit < 8; bit++)
                remainder = (remainder >> 1) ^ ((remainder & 1) == 1 ? polynomial : 0);
            table[value] = remainder;
        }
        return table;
    }

    private static ProfileArchiveException Invalid() => new("invalid_profile_archive");
    private static ProfileArchiveException Limit() => new("profile_archive_limit");
}
