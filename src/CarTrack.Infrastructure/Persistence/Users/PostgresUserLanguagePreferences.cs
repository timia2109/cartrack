using CarTrack.Application.Users;
using CarTrack.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Users;

internal sealed class PostgresUserLanguagePreferences(CarTrackDbContext db) : IUserLanguagePreferences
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
}
