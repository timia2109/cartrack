namespace CarTrack.Application.Users;

public interface IUserLanguagePreferences
{
    Task<bool> SetLanguageAsync(Guid userId, string? language, CancellationToken cancellationToken);
}
