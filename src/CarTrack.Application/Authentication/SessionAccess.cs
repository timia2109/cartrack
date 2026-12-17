using CarTrack.Domain.Users;

namespace CarTrack.Application.Authentication;

public enum SessionAccessStatus
{
    Authenticated,
    Unauthenticated,
    ProviderUnavailable,
}

public sealed record SessionTicket(Guid Id, DateTimeOffset AbsoluteExpiry);

public sealed record SessionAccess(SessionAccessStatus Status, CarTrackUser? User, IReadOnlyList<string> ClientRoles)
{
    public static SessionAccess Unauthenticated { get; } = new(SessionAccessStatus.Unauthenticated, null, []);
    public static SessionAccess ProviderUnavailable { get; } = new(SessionAccessStatus.ProviderUnavailable, null, []);
}
