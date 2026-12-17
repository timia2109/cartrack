using System.Buffers.Binary;
using System.Security.Cryptography;
using CarTrack.Application.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CarTrack.Infrastructure.Persistence.Authentication;

public sealed class UserSessionService(
    CarTrackDbContext db,
    IDataProtectionProvider protectionProvider,
    IOptions<CarTrackSessionOptions> options,
    TimeProvider timeProvider,
    IIdentityProviderSessionClient identityProvider)
{
    private readonly IDataProtector protector = protectionProvider.CreateProtector("CarTrack.RefreshToken.v1");

    public async Task<SessionTicket> CreateAsync(Guid userId, string refreshToken,
        IReadOnlyCollection<string> validatedRoles, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshToken);
        var roles = RelevantRoles(validatedRoles);
        if (!roles.Contains(options.Value.UserRole, StringComparer.Ordinal))
            throw new UnauthorizedAccessException("The required CarTrack role is missing.");

        var now = timeProvider.GetUtcNow();
        var session = UserSession.Create(userId, protector.Protect(refreshToken), roles, now, options.Value);
        db.UserSessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);
        return new SessionTicket(session.Id, now + options.Value.AbsoluteTimeout);
    }

    public async Task<SessionAccess> ValidateAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        await db.Database.OpenConnectionAsync(cancellationToken);
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var key = SessionLockKey(sessionId);

        try
        {
            await PostgresAdvisoryLock.AcquireAsync(connection, key, TimeSpan.FromSeconds(10),
                cancellationToken, "session");
            return await ValidateLockedAsync(sessionId, cancellationToken);
        }
        catch (TimeoutException)
        {
            return SessionAccess.ProviderUnavailable;
        }
        catch (DbUpdateConcurrencyException)
        {
            // A concurrent logout or cleanup deleted the session while it was being renewed.
            return SessionAccess.Unauthenticated;
        }
        finally
        {
            try
            {
                await PostgresAdvisoryLock.ReleaseAsync(connection, key);
            }
            finally
            {
                await db.Database.CloseConnectionAsync();
            }
        }
    }

    public Task EndAsync(Guid sessionId, CancellationToken cancellationToken) =>
        db.UserSessions.Where(session => session.Id == sessionId).ExecuteDeleteAsync(cancellationToken);

    public Task<int> RemoveExpiredAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var absoluteCutoff = now - options.Value.AbsoluteTimeout;
        var idleCutoff = now - options.Value.IdleTimeout;
        return db.UserSessions.Where(session => session.ExpiresAt <= now ||
                session.CreatedAt <= absoluteCutoff || session.LastActivityAt <= idleCutoff)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private async Task<SessionAccess> ValidateLockedAsync(Guid id, CancellationToken cancellationToken)
    {
        var session = await db.UserSessions.Include(value => value.User)
            .SingleOrDefaultAsync(value => value.Id == id, cancellationToken);
        if (session is null)
            return SessionAccess.Unauthenticated;

        var now = timeProvider.GetUtcNow();
        if (session.IsExpired(now, options.Value) || session.RefreshAttemptStartedAt is not null)
        {
            await EndAsync(id, cancellationToken);
            return SessionAccess.Unauthenticated;
        }

        if (session.RequiresRevalidation(now, options.Value))
        {
            var result = await RenewLockedAsync(session, now, cancellationToken);
            if (result != SessionAccessStatus.Authenticated)
                return result == SessionAccessStatus.ProviderUnavailable
                    ? SessionAccess.ProviderUnavailable : SessionAccess.Unauthenticated;
        }

        now = timeProvider.GetUtcNow();
        if (session.IsExpired(now, options.Value))
        {
            await EndAsync(id, cancellationToken);
            return SessionAccess.Unauthenticated;
        }

        session.Touch(now, options.Value);
        await db.SaveChangesAsync(cancellationToken);
        return new SessionAccess(SessionAccessStatus.Authenticated, session.User, session.ClientRoles);
    }

    private async Task<SessionAccessStatus> RenewLockedAsync(UserSession session, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        string refreshToken;
        try
        {
            refreshToken = protector.Unprotect(session.EncryptedRefreshToken);
        }
        catch (CryptographicException)
        {
            await EndAsync(session.Id, cancellationToken);
            return SessionAccessStatus.Unauthenticated;
        }

        // Persist the attempt before sending the token. If the process crashes after a rotation,
        // the next holder of the advisory lock will require a new login instead of replaying it.
        session.BeginRefresh(now);
        await db.SaveChangesAsync(cancellationToken);
        var renewal = await identityProvider.RenewAsync(session.User.Issuer, session.User.Subject,
            refreshToken, cancellationToken);

        if (renewal.Outcome == SessionRenewalOutcome.TemporarilyUnavailable)
        {
            session.CancelRefresh();
            await db.SaveChangesAsync(cancellationToken);
            return SessionAccessStatus.ProviderUnavailable;
        }

        var roles = RelevantRoles(renewal.ClientRoles);
        if (renewal.Outcome != SessionRenewalOutcome.Succeeded ||
            !roles.Contains(options.Value.UserRole, StringComparer.Ordinal))
        {
            await EndAsync(session.Id, cancellationToken);
            return SessionAccessStatus.Unauthenticated;
        }

        var encryptedToken = renewal.RefreshToken is null
            ? session.EncryptedRefreshToken : protector.Protect(renewal.RefreshToken);
        session.CompleteRefresh(encryptedToken, roles, timeProvider.GetUtcNow());
        return SessionAccessStatus.Authenticated;
    }

    private string[] RelevantRoles(IReadOnlyCollection<string> roles) => roles
        .Where(role => role == options.Value.UserRole || role == options.Value.AdminRole)
        .Distinct(StringComparer.Ordinal)
        .ToArray();

    // Schema/catalog locks are positive; session locks occupy the negative range.
    private static long SessionLockKey(Guid id) =>
        BinaryPrimitives.ReadInt64BigEndian(SHA256.HashData(id.ToByteArray())) | long.MinValue;
}
