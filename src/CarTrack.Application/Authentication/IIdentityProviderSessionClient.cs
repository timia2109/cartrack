namespace CarTrack.Application.Authentication;

public interface IIdentityProviderSessionClient
{
    Task<SessionRenewalResult> RenewAsync(
        string issuer,
        string subject,
        string refreshToken,
        CancellationToken cancellationToken);
}

public enum SessionRenewalOutcome
{
    Succeeded,
    TemporarilyUnavailable,
    Rejected,
    Uncertain,
}

public sealed class SessionRenewalResult
{
    public required SessionRenewalOutcome Outcome { get; init; }
    public string? RefreshToken { get; init; }
    public IReadOnlyCollection<string> ClientRoles { get; init; } = [];
}
