using CarTrack.Application.History;
using CarTrack.Application.Vehicles;
using CarTrack.Domain.Images;

namespace CarTrack.Application.Images;

public sealed class VehicleImageService(IVehicleImageStore store, IVehicleStore vehicles, IVehicleHistoryLock historyLock,
    IVehicleImageProcessor processor, VehicleImageAdmission admission, VehicleImageOptions options, TimeProvider timeProvider)
{
    public async Task<VehicleImageGallery?> ReadAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        var images = await store.ReadAsync(userId, vehicleId, cancellationToken);
        if (images is null) return null;
        var ordered = images.OrderByDescending(row => row.IsPrimary).ThenBy(row => row.Source).ThenBy(row => row.CreatedAt).ThenBy(row => row.Id).ToArray();
        return new VehicleImageGallery(options.Enabled, options.MaxUploadBytes, options.MaxImagesPerVehicle, ordered.FirstOrDefault()?.Id, ordered);
    }

    public Task<byte[]?> ReadContentAsync(Guid userId, Guid vehicleId, Guid imageId, bool thumbnail, CancellationToken cancellationToken) =>
        store.ReadContentAsync(userId, vehicleId, imageId, thumbnail, cancellationToken);

    public async Task<VehicleImageInfo?> UploadAsync(Guid userId, Guid vehicleId, Stream input, long? contentLength, CancellationToken cancellationToken)
    {
        if (!await CanAddAsync(userId, vehicleId, cancellationToken)) return null;
        using var lease = await admission.AcquireAsync(cancellationToken);
        byte[] data;
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            timeout.CancelAfter(options.UploadTimeout);
            try { data = await LimitedImageRead.ReadAsync(input, options.MaxUploadBytes, contentLength, timeout.Token); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new VehicleImageException("image_upload_timeout");
            }
        }
        var processed = await processor.ProcessAsync(data, cancellationToken);
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null) return null;
        await CheckCapacityAsync(userId, vehicleId, cancellationToken);
        var image = VehicleImage.CreateUpload(userId, vehicleId, processed.Webp, processed.ThumbnailWebp, processed.Width, processed.Height, timeProvider.GetUtcNow());
        store.Add(image);
        await store.SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Info(image);
    }

    public async Task<bool> CanAddAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        if (!options.Enabled) throw new VehicleImageException("images_disabled");
        if (await vehicles.FindActiveAsync(userId, vehicleId, cancellationToken) is null) return false;
        await CheckCapacityAsync(userId, vehicleId, cancellationToken);
        return true;
    }

    public async Task<VehicleImageInfo?> AddWikimediaAsync(Guid userId, Guid vehicleId, ProcessedVehicleImage processed, WikimediaAttribution attribution,
        CancellationToken cancellationToken)
    {
        if (!options.Enabled) throw new VehicleImageException("images_disabled");
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null) return null;
        await CheckCapacityAsync(userId, vehicleId, cancellationToken);
        var content = await store.ResolvePublicAsync(PublicVehicleImageContent.Create(processed.Webp, processed.ThumbnailWebp, processed.Width, processed.Height), cancellationToken);
        var image = VehicleImage.CreateWikimedia(userId, vehicleId, content, attribution, timeProvider.GetUtcNow());
        store.Add(image);
        await store.SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Info(image);
    }

    public async Task<VehicleImageInfo?> SetPrimaryAsync(Guid userId, Guid vehicleId, Guid imageId, Guid version, bool primary, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null) return null;
        var image = await store.FindAsync(userId, vehicleId, imageId, cancellationToken);
        if (image is null) return null;
        if (image.Version != version) throw new VehicleImageException("image_version_conflict");
        if (primary) await store.ClearPrimaryAsync(userId, vehicleId, image.Id, cancellationToken);
        image.SetPrimary(primary);
        await store.SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Info(image);
    }

    public async Task<bool> RemoveAsync(Guid userId, Guid vehicleId, Guid imageId, Guid version, CancellationToken cancellationToken)
    {
        await using var transaction = await historyLock.TryLockAsync(userId, vehicleId, cancellationToken);
        if (transaction is null) return false;
        var image = await store.FindAsync(userId, vehicleId, imageId, cancellationToken);
        if (image is null) return false;
        if (image.Version != version) throw new VehicleImageException("image_version_conflict");
        await store.RemoveAsync(image, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private async Task CheckCapacityAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        if (await store.CountAsync(userId, vehicleId, cancellationToken) >= options.MaxImagesPerVehicle)
            throw new VehicleImageException("image_count_limit");
    }
    private static VehicleImageInfo Info(VehicleImage image) => new(image.Id, image.VehicleId, image.Version, image.Source, image.IsPrimary, image.CreatedAt,
        image.Width, image.Height, image.SourceTitle, image.SourceUrl, image.Author, image.LicenseName, image.LicenseUrl, image.Credit, image.Changes);
}
