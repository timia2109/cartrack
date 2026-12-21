using CarTrack.Api.Documentation;
using CarTrack.Api.Authentication;
using CarTrack.Application.RecycleBin;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class RecycleBinEndpoints
{
    public static void MapRecycleBinEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var vehicles = endpoints.MapGroup("/api/v1/vehicles/{vehicleId:guid}").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        vehicles.MapGet("/deletion-preview", PreviewAsync).WithVersionContract().Produces<DeletionPreviewResponse>().Produces(404);
        vehicles.MapDelete("", (Guid vehicleId, HttpContext context, RecycleBinService recycle, CancellationToken cancellationToken) =>
            DeleteAsync(vehicleId, RecycleKind.Vehicle, vehicleId, context, recycle, cancellationToken)).WithVersionContract(requiresMatch: true, returnsTag: false).Produces(204).Produces(404);
        vehicles.MapDelete("/driving-events/{id:guid}", (Guid vehicleId, Guid id, HttpContext context, RecycleBinService recycle, CancellationToken cancellationToken) =>
            DeleteAsync(vehicleId, RecycleKind.DrivingEvent, id, context, recycle, cancellationToken)).WithVersionContract(requiresMatch: true, returnsTag: false).Produces(204).Produces(404);
        vehicles.MapDelete("/ownership-periods/{id:guid}", (Guid vehicleId, Guid id, HttpContext context, RecycleBinService recycle, CancellationToken cancellationToken) =>
            DeleteAsync(vehicleId, RecycleKind.OwnershipPeriod, id, context, recycle, cancellationToken)).WithVersionContract(requiresMatch: true, returnsTag: false).Produces(204).Produces(404);
        vehicles.MapDelete("/ownership-periods/{periodId:guid}/odometer-readings/{id:guid}", (Guid vehicleId, Guid periodId, Guid id, HttpContext context,
            RecycleBinService recycle, CancellationToken cancellationToken) => DeleteAsync(vehicleId, RecycleKind.OdometerReading, id, context, recycle, cancellationToken, periodId)).WithVersionContract(requiresMatch: true, returnsTag: false).Produces(204).Produces(404);
        vehicles.MapDelete("/plate-assignments/{id:guid}", (Guid vehicleId, Guid id, HttpContext context, RecycleBinService recycle, CancellationToken cancellationToken) =>
            DeleteAsync(vehicleId, RecycleKind.PlateAssignment, id, context, recycle, cancellationToken)).WithVersionContract(requiresMatch: true, returnsTag: false).Produces(204).Produces(404);
        vehicles.MapDelete("/driving-events/{eventId:guid}/plate-observations/{id:guid}", (Guid vehicleId, Guid eventId, Guid id, HttpContext context,
            RecycleBinService recycle, CancellationToken cancellationToken) => DeleteAsync(vehicleId, RecycleKind.PlateObservation, id, context, recycle, cancellationToken, eventId)).WithVersionContract(requiresMatch: true, returnsTag: false).Produces(204).Produces(404);
        endpoints.MapGet("/api/v1/recycle-bin", ReadAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy).Produces<RecyclePageResponse>().ProducesProblem(400);
    }

    private static async Task<IResult> PreviewAsync(Guid vehicleId, string? kind, Guid? id, HttpContext context, RecycleBinService recycle,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        if (!TryKind(kind, out var entityKind) || entityKind != RecycleKind.Vehicle && id is null)
            return Problem(400, "invalid_recycle_target");
        var result = await recycle.PreviewAsync(userId, vehicleId, entityKind, id ?? vehicleId, cancellationToken);
        if (result is null)
            return Results.NotFound();
        SetVersionHeaders(context, result.Version);
        return Results.Ok(new DeletionPreviewResponse(result.VehicleId, result.Id, result.Kind.ToString(), result.Version, result.Counts));
    }

    private static async Task<IResult> DeleteAsync(Guid vehicleId, RecycleKind kind, Guid id, HttpContext context, RecycleBinService recycle,
        CancellationToken cancellationToken, Guid? parentId = null)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        if (ReadVersion(context, "deletion_preview_required", "invalid_deletion_preview", out var version) is { } invalid)
            return invalid;
        try
        {
            return await recycle.DeleteAsync(userId, vehicleId, kind, id, version, cancellationToken, parentId) ? Results.NoContent() : Results.NotFound();
        }
        catch (RecycleVersionConflictException)
        {
            return Problem(409, "deletion_preview_changed");
        }
    }

    private static async Task<IResult> ReadAsync(HttpContext context, RecycleBinService recycle, int? page, int? limit,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        var pageNumber = page ?? 1;
        var pageSize = limit ?? 25;
        if (!IsValidPagination(pageNumber, pageSize))
            return Problem(400, "invalid_pagination");
        var result = await recycle.ReadAsync(userId, (pageNumber - 1) * pageSize, pageSize, cancellationToken);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Ok(new RecyclePageResponse(pageNumber, pageSize, result.Total, result.Entries.Select(entry => new RecycleEntryResponse(
            entry.VehicleId, entry.Id, entry.Kind.ToString(), entry.Version, entry.OperationId, entry.DeletedAt, entry.ExpiresAt,
            entry.ManufacturerName, entry.ModelName, entry.Nickname, CarTrack.Api.History.HistoricalDateInput.From(entry.Date),
            entry.BlockedByKind?.ToString(), entry.BlockedById, entry.Counts))));
    }

    internal sealed record DeletionPreviewResponse(Guid VehicleId, Guid Id, string Kind, Guid Version, RecycleCounts Counts);
    private sealed record RecycleEntryResponse(Guid VehicleId, Guid Id, string Kind, Guid Version, Guid OperationId, DateTimeOffset DeletedAt,
        DateTimeOffset ExpiresAt, string ManufacturerName, string ModelName, string? Nickname, CarTrack.Api.History.HistoricalDateInput? Date,
        string? BlockedByKind, Guid? BlockedById, RecycleCounts Counts);
    private sealed record RecyclePageResponse(int Page, int Limit, long Total, IEnumerable<RecycleEntryResponse> Entries);

    private static bool TryKind(string? text, out RecycleKind kind)
    {
        kind = RecycleKind.Vehicle;
        return text is null || Enum.GetNames<RecycleKind>().Contains(text, StringComparer.Ordinal) && Enum.TryParse(text, out kind);
    }
}
