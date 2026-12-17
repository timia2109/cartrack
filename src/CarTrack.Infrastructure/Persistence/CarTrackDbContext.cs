using CarTrack.Domain.Users;
using CarTrack.Infrastructure.Persistence.Authentication;
using CarTrack.Infrastructure.Persistence.Users;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CarTrack.Infrastructure.Persistence;

public sealed class CarTrackDbContext(DbContextOptions<CarTrackDbContext> options)
    : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<CarTrackUser> Users => Set<CarTrackUser>();
    internal DbSet<UserSession> UserSessions => Set<UserSession>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("public");
        modelBuilder.Entity<DataProtectionKey>().ToTable("DataProtectionKeys");
        modelBuilder.ApplyConfiguration(new CarTrackUserConfiguration());
        modelBuilder.ApplyConfiguration(new UserSessionConfiguration());
    }
}
