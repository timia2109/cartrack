using CarTrack.Application.Authentication;
using CarTrack.Domain.Users;

namespace CarTrack.Infrastructure.Persistence.Authentication;

internal sealed class UserSession
{
    private UserSession() { }

    public Guid Id { get; private set; }
    public Guid UserId { get; private set; }
    public CarTrackUser User { get; private set; } = null!;
    public string EncryptedRefreshToken { get; private set; } = null!;
    public string[] ClientRoles { get; private set; } = [];
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastActivityAt { get; private set; }
    public DateTimeOffset LastValidatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? RefreshAttemptStartedAt { get; private set; }

    public static UserSession Create(Guid userId, string encryptedRefreshToken, string[] roles,
        DateTimeOffset now, CarTrackSessionOptions options)
    {
        var session = new UserSession
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            EncryptedRefreshToken = encryptedRefreshToken,
            ClientRoles = roles,
            CreatedAt = now,
            LastActivityAt = now,
            LastValidatedAt = now,
        };
        session.Touch(now, options);
        return session;
    }

    public bool IsExpired(DateTimeOffset now, CarTrackSessionOptions options) =>
        now >= ExpiresAt || now >= CreatedAt + options.AbsoluteTimeout ||
        now >= LastActivityAt + options.IdleTimeout;

    public bool RequiresRevalidation(DateTimeOffset now, CarTrackSessionOptions options) =>
        now >= LastValidatedAt + options.RevalidationInterval ||
        !ClientRoles.Contains(options.UserRole, StringComparer.Ordinal);

    public void Touch(DateTimeOffset now, CarTrackSessionOptions options)
    {
        if (now > LastActivityAt)
            LastActivityAt = now;

        var idleExpiry = LastActivityAt + options.IdleTimeout;
        var absoluteExpiry = CreatedAt + options.AbsoluteTimeout;
        ExpiresAt = idleExpiry < absoluteExpiry ? idleExpiry : absoluteExpiry;
    }

    public void BeginRefresh(DateTimeOffset now) => RefreshAttemptStartedAt = now;

    public void CancelRefresh() => RefreshAttemptStartedAt = null;

    public void CompleteRefresh(string encryptedRefreshToken, string[] roles, DateTimeOffset now)
    {
        EncryptedRefreshToken = encryptedRefreshToken;
        ClientRoles = roles;
        LastValidatedAt = now;
        RefreshAttemptStartedAt = null;
    }
}
