using CarTrack.Domain.Users;

namespace CarTrack.Application.Users;

public interface IUserPreferences
{
    Task<bool> SetLanguageAsync(Guid userId, string? language, CancellationToken cancellationToken);
    Task<bool> SetThemeAsync(Guid userId, UserTheme theme, CancellationToken cancellationToken);
    Task<bool> SetPlateCountryAsync(Guid userId, string? countryCode, CancellationToken cancellationToken);
}
