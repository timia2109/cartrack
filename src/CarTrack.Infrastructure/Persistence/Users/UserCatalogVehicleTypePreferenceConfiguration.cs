using CarTrack.Domain.Catalog;
using CarTrack.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.Users;

internal sealed class UserCatalogVehicleTypePreferenceConfiguration : IEntityTypeConfiguration<UserCatalogVehicleTypePreference>
{
    public void Configure(EntityTypeBuilder<UserCatalogVehicleTypePreference> builder)
    {
        builder.ToTable("UserCatalogVehicleTypePreferences");
        builder.HasKey(preference => new { preference.UserId, preference.CatalogVehicleTypeId });
        builder.HasOne<CarTrackUser>().WithMany().HasForeignKey(preference => preference.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CatalogVehicleType>().WithMany().HasForeignKey(preference => preference.CatalogVehicleTypeId).OnDelete(DeleteBehavior.Restrict);
    }
}
