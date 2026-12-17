using CarTrack.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.Users;

internal sealed class CarTrackUserConfiguration : IEntityTypeConfiguration<CarTrackUser>
{
    public void Configure(EntityTypeBuilder<CarTrackUser> builder)
    {
        builder.ToTable("Users", table =>
        {
            table.HasCheckConstraint("CK_Users_Identity", "length(\"Issuer\") > 0 AND length(\"Subject\") > 0");
            table.HasCheckConstraint("CK_Users_Language", "\"Language\" IN ('de', 'en')");
            table.HasCheckConstraint("CK_Users_Theme", "\"Theme\" IN ('System', 'Light', 'Dark')");
        });
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id).ValueGeneratedNever();
        builder.HasIndex(user => new { user.Issuer, user.Subject }).IsUnique();
        builder.Property(user => user.Issuer).IsRequired();
        builder.Property(user => user.Subject).IsRequired();
        builder.Property(user => user.Language).HasMaxLength(2);
        builder.Property(user => user.DefaultPlateCountryCode).HasMaxLength(2);
        builder.Property(user => user.Theme).HasConversion<string>().HasMaxLength(16).HasDefaultValue(UserTheme.System);
    }
}
