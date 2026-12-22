using System.Text.Json;
using CarTrack.Api.Authentication;
using CarTrack.Api.Profiles;
using CarTrack.Application.Images;
using CarTrack.Application.History;
using CarTrack.Application.Plates;
using CarTrack.Application.Vehicles;
using Microsoft.AspNetCore.Http.Features;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class VehicleProfileExchangeEndpoints
{
    public static void MapVehicleProfileExchangeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/vehicles").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        group.MapGet("/{id:guid}/profile-export", ExportAsync).Produces<byte[]>(200, "application/zip").Produces(404).ProducesProblem(413);
        group.MapPost("/profile-import", ImportAsync).Accepts<Stream>("application/zip", "application/octet-stream")
            .Produces<ProfileImportResult>(201).ProducesProblem(400).ProducesProblem(409).ProducesProblem(413)
            .ProducesProblem(415).ProducesProblem(422).ProducesProblem(429).ProducesProblem(503);
    }

    private static async Task<IResult> ExportAsync(Guid id, bool? includeVin, bool? includePlates, HttpContext context,
        VehicleProfileArchive archive, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        try
        {
            var bytes = await archive.ExportAsync(userId, id, includeVin == true, includePlates == true, cancellationToken);
            return bytes is null ? Results.NotFound() : Results.File(bytes, "application/zip", "cartrack-vehicle-profile.zip");
        }
        catch (ProfileArchiveException error) { return Problem(error.Code == "profile_archive_limit" ? 413 : 409, error.Code); }
    }

    private static async Task<IResult> ImportAsync(HttpContext context, VehicleProfileArchive archive, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        var type = context.Request.GetTypedHeaders().ContentType?.MediaType.Value;
        if (!string.Equals(type, "application/zip", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(type, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
            return Problem(415, "invalid_profile_archive");
        var feature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = VehicleProfileArchive.MaxArchiveBytes;
        try
        {
            var id = await archive.ImportAsync(userId, context.Request.Body, context.Request.ContentLength, cancellationToken);
            return Results.Created($"/api/v1/vehicles/{id}", new ProfileImportResult(id));
        }
        catch (ProfileArchiveException error) { return Problem(error.Code == "profile_archive_limit" ? 413 : 400, error.Code); }
        catch (DuplicateVehicleVinException) { return Problem(409, "duplicate_vin"); }
        catch (PlateAssignmentConflictException error) { return Problem(409, error.Code); }
        catch (HistoryValidationException error) { return Problem(400, error.Code); }
        catch (VehicleValidationException error) { return Problem(400, error.Code); }
        catch (VehicleImageException error) { return VehicleImageEndpoints.ImageProblem(error); }
        catch (BadHttpRequestException error) when (error.StatusCode == 413) { return Problem(413, "profile_archive_limit"); }
        catch (Exception error) when (error is JsonException or InvalidDataException or ArgumentException or OverflowException or IOException)
        { return Problem(400, "invalid_profile_archive"); }
    }
}
