using CarTrack.Api.Documentation;
using CarTrack.Api.Authentication;
using CarTrack.Application.Images;
using Microsoft.AspNetCore.Http.Features;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class VehicleImageEndpoints
{
    public static void MapVehicleImageEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/vehicles/{id:guid}/images").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        group.MapGet("", GetAsync).Produces<VehicleImageGallery>().Produces(404);
        group.MapGet("/{imageId:guid}/content", ContentAsync).Produces<byte[]>(200, "image/webp").Produces(404);
        group.MapPost("/upload", UploadAsync).WithVersionContract().Accepts<Stream>("application/octet-stream", "image/jpeg", "image/png", "image/webp", "image/heic").Produces<VehicleImageInfo>(201).ProducesProblem(413).ProducesProblem(415).Produces(404);
        group.MapPut("/{imageId:guid}/primary", PrimaryAsync).WithVersionContract(requiresMatch: true).Produces<VehicleImageInfo>().ProducesProblem(409).Produces(404);
        group.MapDelete("/{imageId:guid}", RemoveAsync).WithVersionContract(requiresMatch: true, returnsTag: false).Produces(204).ProducesProblem(409).Produces(404);
    }

    private static async Task<IResult> GetAsync(Guid id, HttpContext context, VehicleImageService service, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        var gallery = await service.ReadAsync(userId, id, cancellationToken);
        return gallery is null ? Results.NotFound() : Results.Ok(gallery);
    }

    private static async Task<IResult> ContentAsync(Guid id, Guid imageId, bool? thumbnail, HttpContext context, VehicleImageService service,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Cross-Origin-Resource-Policy"] = "same-origin";
        context.Response.Headers.XContentTypeOptions = "nosniff";
        var bytes = await service.ReadContentAsync(userId, id, imageId, thumbnail == true, cancellationToken);
        return bytes is null ? Results.NotFound() : Results.File(bytes, "image/webp");
    }

    private static async Task<IResult> UploadAsync(Guid id, HttpContext context, VehicleImageService service, VehicleImageOptions options,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        var bodySize = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (bodySize is { IsReadOnly: false }) bodySize.MaxRequestBodySize = options.MaxUploadBytes;
        try
        {
            var image = await service.UploadAsync(userId, id, context.Request.Body, context.Request.ContentLength, cancellationToken);
            if (image is null) return Results.NotFound();
            SetVersionHeaders(context, image.Version);
            return Results.Created($"/api/v1/vehicles/{id}/images/{image.Id}/content", image);
        }
        catch (VehicleImageException exception) { return ImageProblem(exception); }
        catch (BadHttpRequestException exception) when (exception.StatusCode == 413) { return Problem(413, "image_size_limit"); }
    }

    private static async Task<IResult> PrimaryAsync(Guid id, Guid imageId, PrimaryInput input, HttpContext context, VehicleImageService service,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        if (ReadVersion(context, "image_version_required", "invalid_image_version", out var version) is { } invalid) return invalid;
        try
        {
            var image = await service.SetPrimaryAsync(userId, id, imageId, version, input.IsPrimary, cancellationToken);
            if (image is null) return Results.NotFound();
            SetVersionHeaders(context, image.Version);
            return Results.Ok(image);
        }
        catch (VehicleImageException exception) { return ImageProblem(exception); }
    }

    private static async Task<IResult> RemoveAsync(Guid id, Guid imageId, HttpContext context, VehicleImageService service,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        if (ReadVersion(context, "image_version_required", "invalid_image_version", out var version) is { } invalid) return invalid;
        try
        {
            return await service.RemoveAsync(userId, id, imageId, version, cancellationToken) ? Results.NoContent() : Results.NotFound();
        }
        catch (VehicleImageException exception) { return ImageProblem(exception); }
    }

    internal static IResult ImageProblem(VehicleImageException exception) => Problem(exception.Code switch
    {
        "images_disabled" or "image_processing_unavailable" or "wikimedia_unavailable" or "wikimedia_contact_required" => 503,
        "image_size_limit" or "image_pixel_limit" => 413,
        "image_unsupported_format" => 415,
        "image_processing_busy" => 429,
        "image_count_limit" or "image_version_conflict" or "wikimedia_selection_changed" => 409,
        "image_upload_timeout" => 408,
        "image_processing_timeout" or "image_processing_failed" => 422,
        _ => 400,
    }, exception.Code);

    private sealed record PrimaryInput(bool IsPrimary);
}
