using CarTrack.Api.Authentication;
using CarTrack.Application.Sharing;
using CarTrack.Domain.Sharing;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class SharingEndpoints
{
    public static void MapSharingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/sharing").RequireAuthorization(CarTrackAuthenticationNames.UserPolicy);
        group.MapGet("/users", SearchAsync).Produces<UserDirectoryResult>().ProducesProblem(400);
        group.MapGet("/invitations", ListAsync).Produces<SharingInvitationPage>().ProducesProblem(400);
        group.MapPost("/invitations", CreateAsync).Produces<InvitationCreated>(201).ProducesProblem(400).ProducesProblem(409).Produces(404);
        group.MapPost("/invitations/{invitationId:guid}/accept", AcceptAsync).Produces<InvitationAccepted>().ProducesProblem(409).Produces(404);
        group.MapPost("/invitations/{invitationId:guid}/decline", DeclineAsync).Produces(204).ProducesProblem(409).Produces(404);
        group.MapPost("/invitations/{invitationId:guid}/cancel", CancelAsync).Produces(204).ProducesProblem(409).Produces(404);
    }

    private static async Task<IResult> SearchAsync(string? q, HttpContext context, ISharingStore store, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        var query = q?.Trim() ?? "";
        if (query.Length is < 2 or > 100)
            return Problem(400, "invalid_sharing_search");
        return Results.Ok(await store.SearchUsersAsync(userId, query, cancellationToken));
    }

    private static async Task<IResult> ListAsync(HttpContext context, ISharingStore store, CancellationToken cancellationToken,
        int page = 1, int limit = 25)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        if (!IsValidPagination(page, limit))
            return Problem(400, "invalid_pagination");
        return Results.Ok(await store.ListAsync(userId, page, limit, cancellationToken));
    }

    private static async Task<IResult> CreateAsync(SharingInviteInput input, HttpContext context, ISharingStore store, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } senderId)
            return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        if (input.VehicleId == Guid.Empty || input.RecipientId == Guid.Empty || input.RecipientId == senderId || input.DrivingEventId == Guid.Empty)
            return Problem(400, "invalid_sharing_invitation");
        try
        {
            var invitationId = await store.CreateAsync(senderId, input, cancellationToken);
            return invitationId is null ? Results.NotFound() : Results.Json(new InvitationCreated(invitationId.Value), statusCode: 201);
        }
        catch (SharingConflictException conflict) { return Problem(409, conflict.Code); }
    }

    private static Task<IResult> DeclineAsync(Guid invitationId, HttpContext context, ISharingStore store, CancellationToken cancellationToken) =>
        RespondAsync(invitationId, SharingInvitationStatus.Declined, context, store, cancellationToken);

    private static Task<IResult> CancelAsync(Guid invitationId, HttpContext context, ISharingStore store, CancellationToken cancellationToken) =>
        RespondAsync(invitationId, SharingInvitationStatus.Cancelled, context, store, cancellationToken);

    private static async Task<IResult> AcceptAsync(Guid invitationId, HttpContext context, ISharingStore store, ISharingAcceptance acceptance,
        CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        try
        {
            var vehicleId = await store.AcceptAsync(userId, invitationId, acceptance, cancellationToken);
            return vehicleId is null ? Results.NotFound() : Results.Ok(new InvitationAccepted(vehicleId.Value));
        }
        catch (SharingConflictException conflict) { return Problem(409, conflict.Code); }
    }

    private static async Task<IResult> RespondAsync(Guid invitationId, SharingInvitationStatus status,
        HttpContext context, ISharingStore store, CancellationToken cancellationToken)
    {
        if (GetUserId(context) is not { } userId)
            return Results.Unauthorized();
        context.Response.Headers.CacheControl = "no-store";
        try
        {
            return await store.RespondAsync(userId, invitationId, status, cancellationToken) ? Results.NoContent() : Results.NotFound();
        }
        catch (SharingConflictException conflict) { return Problem(409, conflict.Code); }
    }

    private sealed record InvitationCreated(Guid Id);
    private sealed record InvitationAccepted(Guid VehicleId);
}
