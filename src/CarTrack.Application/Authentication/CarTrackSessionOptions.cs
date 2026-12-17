namespace CarTrack.Application.Authentication;

public sealed class CarTrackSessionOptions
{
    public string UserRole { get; set; } = "user";
    public string AdminRole { get; set; } = "admin";
    public TimeSpan IdleTimeout { get; set; } = TimeSpan.FromDays(7);
    public TimeSpan AbsoluteTimeout { get; set; } = TimeSpan.FromDays(30);
    public TimeSpan RevalidationInterval { get; set; } = TimeSpan.FromMinutes(15);
}
