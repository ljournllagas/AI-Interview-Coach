using InterviewCoach.Domain.DeveloperProfiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class DeveloperProfileConfiguration : IEntityTypeConfiguration<DeveloperProfile>
{
    public void Configure(EntityTypeBuilder<DeveloperProfile> builder)
    {
        builder.ToTable("developer_profile", table =>
        {
            table.HasCheckConstraint(
                "ck_developer_profile_target_level",
                "default_target_level IN ('junior','mid','senior','architect','ai_assessed')");
        });

        builder.HasKey(profile => profile.UserId);
        builder.Property(profile => profile.UserId).ValueGeneratedNever();
        builder.Property(profile => profile.DisplayName).HasMaxLength(120);
        builder.Property(profile => profile.CurrentRole).HasMaxLength(160);
        builder.Property(profile => profile.YearsExperience).HasPrecision(4, 1);
        builder.Property(profile => profile.DefaultTargetLevel).HasMaxLength(20);
    }
}
