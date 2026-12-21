using CarTrack.Domain.Users;

namespace CarTrack.Infrastructure.Persistence.Authentication;

internal sealed class PersonalApiKey
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public CarTrackUser User { get; init; } = null!;
    public string Name { get; init; } = null!;
    public string SecretHash { get; init; } = null!;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ExpiresAt { get; init; }
    public DateTimeOffset? RevokedAt { get; init; }
}
