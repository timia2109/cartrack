using CarTrack.Api.Documentation;
using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Application.RecycleBin;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class RecyclePurgeEndpoints
{
    public static void MapRecyclePurgeEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/recycle-bin/{vehicleId:guid}/{kind}/{id:guid}").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        group.MapGet("/purge-preview", PreviewAsync).WithVersionContract().Produces<RecycleBinEndpoints.DeletionPreviewResponse>().Produces(404);
        group.MapPost("/purge", PurgeAsync).WithVersionContract(requiresMatch: true, returnsTag: false).Produces(204).Produces(404);
    }

    private static async Task<IResult> PreviewAsync(Guid vehicleId, string kind, Guid id, HttpContext context, RecyclePurgeService purge,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        if (!TryKind(kind, out var entityKind))
            return Problem(400, "invalid_recycle_target");
        var result = await purge.PreviewAsync(userId, vehicleId, entityKind, id, cancellationToken);
        if (result is null)
            return Results.NotFound();
        SetVersionHeaders(context, result.Version);
        return Results.Ok(new RecycleBinEndpoints.DeletionPreviewResponse(result.VehicleId, result.Id, result.Kind.ToString(), result.Version, result.Counts));
    }

    private static async Task<IResult> PurgeAsync(Guid vehicleId, string kind, Guid id, Confirmation input, HttpContext context,
        RecyclePurgeService purge, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        if (!TryKind(kind, out var entityKind))
            return Problem(400, "invalid_recycle_target");
        if (!input.ConfirmPermanentDeletion)
            return Problem(400, "permanent_deletion_confirmation_required");
        if (ReadVersion(context, "purge_preview_required", "invalid_purge_preview", out var version) is { } invalid)
            return invalid;
        try
        {
            return await purge.PurgeAsync(userId, vehicleId, entityKind, id, version, cancellationToken) ? Results.NoContent() : Results.NotFound();
        }
        catch (RecycleVersionConflictException)
        {
            return Problem(409, "purge_preview_changed");
        }
    }

    private static bool TryKind(string text, out RecycleKind kind)
    {
        kind = default;
        return Enum.GetNames<RecycleKind>().Contains(text, StringComparer.Ordinal) && Enum.TryParse(text, out kind);
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record Confirmation(bool ConfirmPermanentDeletion);
}
