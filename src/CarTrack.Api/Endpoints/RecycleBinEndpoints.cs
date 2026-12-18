using CarTrack.Api.Authentication;
using CarTrack.Application.RecycleBin;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class RecycleBinEndpoints
{
    public static void MapRecycleBinEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var vehicles = endpoints.MapGroup("/api/v1/vehicles/{vehicleId:guid}").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        vehicles.MapGet("/deletion-preview", PreviewAsync);
        vehicles.MapDelete("", (Guid vehicleId, HttpContext context, RecycleBinService recycle, CancellationToken cancellationToken) =>
            DeleteAsync(vehicleId, RecycleKind.Vehicle, vehicleId, context, recycle, cancellationToken));
        vehicles.MapDelete("/driving-events/{id:guid}", (Guid vehicleId, Guid id, HttpContext context, RecycleBinService recycle, CancellationToken cancellationToken) =>
            DeleteAsync(vehicleId, RecycleKind.DrivingEvent, id, context, recycle, cancellationToken));
        vehicles.MapDelete("/ownership-periods/{id:guid}", (Guid vehicleId, Guid id, HttpContext context, RecycleBinService recycle, CancellationToken cancellationToken) =>
            DeleteAsync(vehicleId, RecycleKind.OwnershipPeriod, id, context, recycle, cancellationToken));
        vehicles.MapDelete("/ownership-periods/{periodId:guid}/odometer-readings/{id:guid}", (Guid vehicleId, Guid periodId, Guid id, HttpContext context,
            RecycleBinService recycle, CancellationToken cancellationToken) => DeleteAsync(vehicleId, RecycleKind.OdometerReading, id, context, recycle, cancellationToken, periodId));
        vehicles.MapDelete("/plate-assignments/{id:guid}", (Guid vehicleId, Guid id, HttpContext context, RecycleBinService recycle, CancellationToken cancellationToken) =>
            DeleteAsync(vehicleId, RecycleKind.PlateAssignment, id, context, recycle, cancellationToken));
        vehicles.MapDelete("/driving-events/{eventId:guid}/plate-observations/{id:guid}", (Guid vehicleId, Guid eventId, Guid id, HttpContext context,
            RecycleBinService recycle, CancellationToken cancellationToken) => DeleteAsync(vehicleId, RecycleKind.PlateObservation, id, context, recycle, cancellationToken, eventId));
        endpoints.MapGet("/api/v1/recycle-bin", ReadAsync).RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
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
        return Results.Ok(new { result.VehicleId, result.Id, Kind = result.Kind.ToString(), result.Version, result.Counts });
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
        return Results.Ok(new
        {
            Page = pageNumber, Limit = pageSize, result.Total,
            Entries = result.Entries.Select(entry => new
            {
                entry.VehicleId, entry.Id, Kind = entry.Kind.ToString(), entry.Version, entry.OperationId, entry.DeletedAt,
                entry.ExpiresAt, entry.ManufacturerName, entry.ModelName, entry.Nickname, Date = CarTrack.Api.History.HistoricalDateInput.From(entry.Date),
                BlockedByKind = entry.BlockedByKind?.ToString(), entry.BlockedById, entry.Counts,
            }),
        });
    }

    private static bool TryKind(string? text, out RecycleKind kind)
    {
        kind = RecycleKind.Vehicle;
        return text is null || Enum.GetNames<RecycleKind>().Contains(text, StringComparer.Ordinal) && Enum.TryParse(text, out kind);
    }
}
