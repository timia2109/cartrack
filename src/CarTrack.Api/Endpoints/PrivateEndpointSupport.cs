using CarTrack.Api.Authentication;
using CarTrack.Application.Authentication;

namespace CarTrack.Api.Endpoints;

internal static class PrivateEndpointSupport
{
    public static Guid? GetUserId(HttpContext context) => context.Items[CarTrackCookieEvents.SessionAccessKey] is SessionAccess { User: { } user }
        ? user.Id : null;

    public static IResult? ReadVersion(HttpContext context, string requiredCode, string invalidCode, out Guid version)
    {
        version = default;
        var header = context.Request.Headers.IfMatch;
        if (header.Count == 0)
            return Problem(428, requiredCode);
        var value = header.Count == 1 ? header[0] : null;
        if (value is not { Length: 38 } || value[0] != '"' || value[^1] != '"' || !Guid.TryParseExact(value[1..^1], "D", out version))
            return Problem(400, invalidCode);
        return null;
    }

    public static void SetVersionHeaders(HttpContext context, Guid version)
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers.ETag = $"\"{version:D}\"";
    }

    public static bool IsValidPagination(int page, int limit) => page >= 1 && limit is >= 1 and <= 100 &&
        (long)(page - 1) * limit <= int.MaxValue;

    public static IResult Problem(int status, string code) => Results.Problem(statusCode: status,
        extensions: new Dictionary<string, object?> { ["code"] = code });
}
