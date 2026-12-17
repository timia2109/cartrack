namespace CarTrack.Infrastructure.Persistence;

public sealed class DatabaseOptions
{
    public TimeSpan MigrationLockTimeout { get; set; } = TimeSpan.FromSeconds(60);
}
