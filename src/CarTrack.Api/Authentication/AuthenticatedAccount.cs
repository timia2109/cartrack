using System.Security.Claims;
using CarTrack.Domain.Users;

namespace CarTrack.Api.Authentication;

internal static class AuthenticatedAccount
{
    public static readonly object UserKey = new();

    public static Guid? GetUserId(ClaimsPrincipal principal) => principal.Identity?.IsAuthenticated == true &&
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    public static CarTrackUser? GetUser(HttpContext context) => context.Items[UserKey] as CarTrackUser;
}
