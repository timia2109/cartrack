using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CarTrack.Infrastructure.Persistence.Authentication;

internal sealed class PersonalApiKeyConfiguration : IEntityTypeConfiguration<PersonalApiKey>
{
    public void Configure(EntityTypeBuilder<PersonalApiKey> builder)
    {
        builder.ToTable("PersonalApiKeys", table =>
        {
            table.HasCheckConstraint("CK_PersonalApiKeys_Name", "length(trim(\"Name\")) > 0");
            table.HasCheckConstraint("CK_PersonalApiKeys_Expiry", "\"ExpiresAt\" IS NULL OR \"ExpiresAt\" > \"CreatedAt\"");
        });
        builder.HasKey(key => key.Id);
        builder.Property(key => key.Id).ValueGeneratedNever();
        builder.HasOne(key => key.User).WithMany().HasForeignKey(key => key.UserId);
        builder.Property(key => key.Name).HasMaxLength(100).IsRequired();
        builder.Property(key => key.SecretHash).HasMaxLength(64).IsRequired();
        builder.HasIndex(key => key.SecretHash).IsUnique();
    }
}
