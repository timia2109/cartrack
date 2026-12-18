using CarTrack.Application.Authentication;

namespace CarTrack.Api.Authentication;

// A mounted SPA binds requests to the account that supplied its in-memory state.
// A different browser tab may replace the shared session cookie between requests.
internal sealed class ExpectedAccountMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/api/v1") && context.Request.Headers.TryGetValue("X-CarTrack-User", out var expected))
        {
            var actual = context.Items[CarTrackCookieEvents.SessionAccessKey] as SessionAccess;
            if (expected.Count != 1 || !Guid.TryParseExact(expected[0], "D", out var id) || actual?.User?.Id != id)
            {
                context.Response.Headers.CacheControl = "no-store";
                await Results.Problem(statusCode: StatusCodes.Status401Unauthorized,
                    extensions: new Dictionary<string, object?> { ["code"] = "session_changed" }).ExecuteAsync(context);
                return;
            }
        }
        await next(context);
    }
}
