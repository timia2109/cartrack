using System.Security.Cryptography;
using System.Text.Json;
using CarTrack.Application.Catalog;
using CarTrack.Application.Images;
using CarTrack.Domain.Vehicles;
using CarTrack.VehicleImages;
using Microsoft.AspNetCore.DataProtection;

namespace CarTrack.Api.Images;

internal sealed class WikimediaSelectionService(
    ICatalogModelReader catalog, VehicleImageService images,
    WikimediaImageProvider provider, IVehicleImageProcessor processor, VehicleImageOptions options,
    VehicleImageAdmission admission, IDataProtectionProvider protection)
{
    private readonly ITimeLimitedDataProtector tokens = protection.CreateProtector("CarTrack.VehicleImages.Wikimedia.Selection.v1").ToTimeLimitedDataProtector();

    public async Task<IReadOnlyList<WikimediaCandidate>?> SearchAsync(Guid userId, Guid vehicleId, CancellationToken cancellationToken)
    {
        var vehicle = await images.FindAddableVehicleAsync(userId, vehicleId, cancellationToken);
        if (vehicle is null) return null;
        if (vehicle.CatalogModelId is not { } modelId ||
            await catalog.ReadAsync(modelId, cancellationToken) is not { } details)
            throw new VehicleImageException("wikimedia_catalog_required");
        EnsureContactConfigured();
        var query = PublicQuery(vehicle, details);
        using var lease = await admission.AcquireAsync(cancellationToken);
        var results = await provider.SearchAsync(query, cancellationToken);
        return results.Select(result =>
        {
            var selection = new WikimediaSelection(userId, vehicleId, vehicle.Version, result.Image.Title, result.Image.Sha1, AttributionHash(result.Image));
            return new WikimediaCandidate(tokens.Protect(JsonSerializer.Serialize(selection), TimeSpan.FromMinutes(15)), result.Image.Attribution, result.PreviewDataUrl);
        }).ToArray();
    }

    public async Task<VehicleImageInfo?> ImportAsync(Guid userId, Guid vehicleId, string token, CancellationToken cancellationToken)
    {
        var vehicle = await images.FindAddableVehicleAsync(userId, vehicleId, cancellationToken);
        if (vehicle is null) return null;
        EnsureContactConfigured();
        var selection = ReadSelection(token);
        if (selection.UserId != userId || selection.VehicleId != vehicleId || selection.VehicleVersion != vehicle.Version)
            throw new VehicleImageException("wikimedia_selection_changed");
        using var lease = await admission.AcquireAsync(cancellationToken);
        var image = await provider.ResolveAsync(selection.Title, selection.Sha1, cancellationToken);
        if (AttributionHash(image) != selection.AttributionHash)
            throw new VehicleImageException("wikimedia_selection_changed");
        var data = await provider.DownloadAsync(image, cancellationToken);
        var processed = await processor.ProcessAsync(data, cancellationToken);
        return await images.AddWikimediaAsync(userId, vehicleId, processed, image.Attribution, cancellationToken, selection.VehicleVersion);
    }

    private void EnsureContactConfigured()
    {
        if (string.IsNullOrWhiteSpace(options.WikimediaContact))
            throw new VehicleImageException("wikimedia_contact_required");
    }

    private WikimediaSelection ReadSelection(string token)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > 8192)
            throw new VehicleImageException("wikimedia_selection_changed");
        try
        {
            return JsonSerializer.Deserialize<WikimediaSelection>(tokens.Unprotect(token))
                ?? throw new VehicleImageException("wikimedia_selection_changed");
        }
        catch (CryptographicException) { throw new VehicleImageException("wikimedia_selection_changed"); }
        catch (JsonException) { throw new VehicleImageException("wikimedia_selection_changed"); }
    }

    internal static string PublicQuery(Vehicle vehicle, CatalogModelDetails details)
    {
        var generation = details.Identities.SingleOrDefault(identity => identity.Id == vehicle.CatalogGenerationId)?.Name;
        var facelift = details.Identities.SingleOrDefault(identity => identity.Id == vehicle.CatalogFaceliftId)?.Name;
        return string.Join(' ', new[] { details.Model.Manufacturer, details.Model.Name, generation, facelift }.Where(value => !string.IsNullOrWhiteSpace(value)));
    }

    private static string AttributionHash(WikimediaImage image) => Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(image.Attribution)));
    private sealed record WikimediaSelection(Guid UserId, Guid VehicleId, Guid VehicleVersion, string Title, string Sha1, string AttributionHash);
}

internal sealed record WikimediaCandidate(string Token, CarTrack.Domain.Images.WikimediaAttribution Attribution, string? PreviewDataUrl);
