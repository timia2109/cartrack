namespace CarTrack.Domain.Users;

public sealed class CarTrackUser
{
    private CarTrackUser() { }

    public Guid Id { get; private set; }
    public string Issuer { get; private set; } = null!;
    public string Subject { get; private set; } = null!;
    public string? DisplayName { get; private set; }
    public string? UserName { get; private set; }
    public string? Language { get; private set; }
    public UserTheme Theme { get; private set; } = UserTheme.System;
    public string? DefaultPlateCountryCode { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset LastLoginAt { get; private set; }

    public static bool IsSupportedLanguage(string? language) => language is null or "de" or "en";

    public static CarTrackUser Create(string issuer, string subject, string? displayName, DateTimeOffset loginTime, string? userName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(issuer);
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);

        return new CarTrackUser
        {
            Id = Guid.CreateVersion7(),
            Issuer = issuer,
            Subject = subject,
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName,
            UserName = string.IsNullOrWhiteSpace(userName) ? null : userName,
            CreatedAt = loginTime.ToUniversalTime(),
            LastLoginAt = loginTime.ToUniversalTime(),
        };
    }
}
