using CarTrack.Application.Users;
using CarTrack.Domain.Users;
using CarTrack.Domain.Plates;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Users;

internal sealed class PostgresUserPreferences(CarTrackDbContext db) : IUserPreferences
{
    public async Task<bool> SetLanguageAsync(Guid userId, string? language, CancellationToken cancellationToken)
    {
        if (!CarTrackUser.IsSupportedLanguage(language))
            throw new ArgumentOutOfRangeException(nameof(language), "Unsupported application language.");

        // Change just the requested preference and never overwrite a concurrent profile update.
        var changed = await db.Users.Where(user => user.Id == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.Language, language), cancellationToken);
        return changed == 1;
    }

    public async Task<bool> SetThemeAsync(Guid userId, UserTheme theme, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(theme))
            throw new ArgumentOutOfRangeException(nameof(theme), "Unsupported application theme.");

        var changed = await db.Users.Where(user => user.Id == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.Theme, theme), cancellationToken);
        return changed == 1;
    }

    public async Task<bool> SetPlateCountryAsync(Guid userId, string? countryCode, CancellationToken cancellationToken)
    {
        if (countryCode is not null && !CountryCodes.IsValid(countryCode))
            throw new ArgumentOutOfRangeException(nameof(countryCode), "Invalid country code.");

        var changed = await db.Users.Where(user => user.Id == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.DefaultPlateCountryCode, countryCode), cancellationToken);
        return changed == 1;
    }
}
