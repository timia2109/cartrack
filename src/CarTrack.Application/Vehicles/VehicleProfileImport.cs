using CarTrack.Application.History;
using CarTrack.Application.Images;
using CarTrack.Application.Plates;
using CarTrack.Domain.Images;
using CarTrack.Domain.Plates;
using CarTrack.Domain.Vehicles;

namespace CarTrack.Application.Vehicles;

public sealed record ImportedPlate(string CountryCode, string DisplayValue, PlateAssignmentProfile Assignment);
public sealed record ImportedImage(ProcessedVehicleImage Image, WikimediaAttribution? Attribution, bool IsPrimary);

public sealed class VehicleProfileImport(VehicleService vehicles, IVehicleHistoryLock locking, IVehicleTechnicalDetailsStore technical,
    PlateService plates, IVehicleImageStore images, TimeProvider clock)
{
    public async Task<Guid> ImportAsync(Guid userId, VehicleProfile profile, TechnicalProfile? technicalProfile,
        IReadOnlyList<ImportedPlate> importedPlates, IReadOnlyList<ImportedImage> importedImages, CancellationToken cancellationToken)
    {
        var prepared = await vehicles.PrepareNewAsync(userId, profile, confirmHistoricalVin: true, cancellationToken);
        var id = prepared.Vehicle.Id;
        await using var transaction = await locking.BeginNewAsync(prepared.Vehicle, cancellationToken);
        if (technicalProfile is not null)
        {
            technical.Add(VehicleTechnicalDetails.Create(userId, id, technicalProfile));
            await technical.SaveAsync(cancellationToken);
        }
        foreach (var plate in importedPlates)
        {
            var written = await plates.WriteAssignmentWithinTransactionAsync(userId, id, null, null,
                new PlateSelection(null, plate.CountryCode, plate.DisplayValue), plate.Assignment, null, null, cancellationToken);
            if (written is null) throw new VehicleValidationException("invalid_profile_archive");
        }
        foreach (var item in importedImages)
        {
            var value = item.Image;
            VehicleImage image;
            if (item.Attribution is null)
                image = VehicleImage.CreateUpload(userId, id, value.Webp, value.ThumbnailWebp, value.Width, value.Height, clock.GetUtcNow());
            else
            {
                var shared = await images.ResolvePublicAsync(PublicVehicleImageContent.Create(value.Webp, value.ThumbnailWebp, value.Width, value.Height), cancellationToken);
                image = VehicleImage.CreateWikimedia(userId, id, shared, item.Attribution, clock.GetUtcNow());
            }
            image.SetPrimary(item.IsPrimary);
            images.Add(image);
        }
        await images.SaveAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return id;
    }
}
