using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CarTrack.Infrastructure.Persistence;

public sealed class CarTrackDesignTimeDbContextFactory : IDesignTimeDbContextFactory<CarTrackDbContext>
{
    public CarTrackDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CarTrackDbContext>();
        options.UseNpgsql(DatabaseConfiguration.ConfigurePostgres);
        return new CarTrackDbContext(options.Options);
    }
}
