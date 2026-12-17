using CarTrack.Infrastructure.Persistence.Authentication;

namespace CarTrack.Api.Authentication;

internal sealed class SessionCleanupService(IServiceScopeFactory scopeFactory, TimeProvider timeProvider,
    ILogger<SessionCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(15), timeProvider);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var sessions = scope.ServiceProvider.GetRequiredService<UserSessionService>();
                var removed = await sessions.RemoveExpiredAsync(stoppingToken);
                if (removed > 0)
                    logger.LogInformation("Removed {Count} expired sessions.", removed);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError("Session cleanup failed ({ExceptionType}).", exception.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
