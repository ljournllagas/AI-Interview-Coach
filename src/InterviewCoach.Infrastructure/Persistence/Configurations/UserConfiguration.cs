using InterviewCoach.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", table =>
        {
            table.HasCheckConstraint(
                "ck_users_app_managed_key_tier",
                "app_managed_key_tier IN ('free','paid','unknown')");
        });
        builder.HasKey(user => user.Id);
        builder.Property(user => user.Id).ValueGeneratedNever();
        builder.Property(user => user.Email).HasMaxLength(320);
        builder.Property(user => user.GoogleSubject).HasMaxLength(255);
        builder.Property(user => user.GoogleName).HasMaxLength(100);
        builder.Property(user => user.AppManagedKeyTier).HasMaxLength(10).HasDefaultValue(KeyTiers.Unknown);
        builder.Property(user => user.IsLegacyOwner).HasDefaultValue(false);
        builder.Property(user => user.AppManagedKeyEnabled).HasDefaultValue(false);
        builder.HasIndex(user => user.Email).IsUnique();
        builder.HasIndex(user => user.GoogleSubject).IsUnique();
    }
}
