using System.Text.Json.Serialization;
using CarTrack.Api.Authentication;
using CarTrack.Infrastructure.Persistence.Authentication;
using static CarTrack.Api.Endpoints.PrivateEndpointSupport;

namespace CarTrack.Api.Endpoints;

internal static class ApiKeyEndpoints
{
    public static void MapApiKeyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var keys = endpoints.MapGroup("/api/v1/me/api-keys").RequireAuthorization(CarTrackAuthenticationNames.BrowserPolicy);
        keys.MapGet("", ListAsync).Produces<List<ApiKeyMetadata>>();
        keys.MapPost("", CreateAsync).Produces<CreatedApiKey>(201).ProducesProblem(400);
        keys.MapDelete("/{id:guid}", RevokeAsync).Produces(204).Produces(404);
    }

    private static async Task<IResult> ListAsync(HttpContext context, PersonalApiKeyService keys, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        return Results.Ok(await keys.ListAsync(userId, cancellationToken));
    }

    private static async Task<IResult> CreateAsync(HttpContext context, CreateApiKeyRequest request, PersonalApiKeyService keys, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        var key = await keys.CreateAsync(userId, request.Name, request.ExpiresAt, cancellationToken);
        return key is null ? Problem(400, "invalid_api_key") : Results.Json(key, statusCode: 201);
    }

    private static async Task<IResult> RevokeAsync(HttpContext context, Guid id, PersonalApiKeyService keys, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (GetUserId(context) is not { } userId) return Results.Unauthorized();
        return await keys.RevokeAsync(userId, id, cancellationToken) ? Results.NoContent() : Results.NotFound();
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    private sealed record CreateApiKeyRequest(string? Name, DateTimeOffset? ExpiresAt);
}
