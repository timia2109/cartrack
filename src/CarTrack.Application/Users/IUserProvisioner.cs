using CarTrack.Domain.Users;

namespace CarTrack.Application.Users;

public interface IUserProvisioner
{
    Task<CarTrackUser> ProvisionAsync(
        string issuer,
        string subject,
        string? displayName,
        DateTimeOffset loginTime,
        CancellationToken cancellationToken,
        string? userName = null);
}
