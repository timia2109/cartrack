using System.Security.Cryptography;
using System.Text;
using CarTrack.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence.Authentication;

public sealed record ApiKeyMetadata(Guid Id, string Name, DateTimeOffset CreatedAt, DateTimeOffset? ExpiresAt, DateTimeOffset? RevokedAt);
public sealed record CreatedApiKey(ApiKeyMetadata Key, string Secret);

public sealed class PersonalApiKeyService(CarTrackDbContext db, TimeProvider clock)
{
    public async Task<CreatedApiKey?> CreateAsync(Guid userId, string? name, DateTimeOffset? expiresAt, CancellationToken cancellationToken)
    {
        name = name?.Trim();
        var now = clock.GetUtcNow();
        if (string.IsNullOrEmpty(name) || name.Length > 100 || name.Any(char.IsControl) || expiresAt is { } expiry && expiry.UtcTicks / 10 <= now.UtcTicks / 10)
            return null;

        var secret = "ct_" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        var key = new PersonalApiKey
        {
            Id = Guid.CreateVersion7(), UserId = userId, Name = name, SecretHash = Hash(secret),
            CreatedAt = now, ExpiresAt = expiresAt?.ToUniversalTime(),
        };
        db.PersonalApiKeys.Add(key);
        await db.SaveChangesAsync(cancellationToken);
        return new CreatedApiKey(new(key.Id, key.Name, key.CreatedAt, key.ExpiresAt, null), secret);
    }

    public Task<List<ApiKeyMetadata>> ListAsync(Guid userId, CancellationToken cancellationToken) => db.PersonalApiKeys.AsNoTracking()
        .Where(key => key.UserId == userId).OrderByDescending(key => key.CreatedAt).ThenBy(key => key.Id)
        .Select(key => new ApiKeyMetadata(key.Id, key.Name, key.CreatedAt, key.ExpiresAt, key.RevokedAt)).ToListAsync(cancellationToken);

    public async Task<bool> RevokeAsync(Guid userId, Guid keyId, CancellationToken cancellationToken)
    {
        var keys = db.PersonalApiKeys.Where(key => key.UserId == userId && key.Id == keyId);
        var now = clock.GetUtcNow();
        var changed = await keys.Where(key => key.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(key => key.RevokedAt, now), cancellationToken);
        return changed == 1 || await keys.AnyAsync(cancellationToken);
    }

    public Task<CarTrackUser?> AuthenticateAsync(string secret, CancellationToken cancellationToken)
    {
        if (secret.Length != 67 || !secret.StartsWith("ct_", StringComparison.Ordinal) || !secret[3..].All(Uri.IsHexDigit))
            return Task.FromResult<CarTrackUser?>(null);

        var hash = Hash(secret);
        var now = clock.GetUtcNow();
        return db.PersonalApiKeys.AsNoTracking().Where(key => key.SecretHash == hash && key.RevokedAt == null &&
            (key.ExpiresAt == null || key.ExpiresAt > now)).Select(key => key.User).SingleOrDefaultAsync(cancellationToken);
    }

    private static string Hash(string secret) => Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(secret)));
}
