using InterviewCoach.Domain.DeveloperProfiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class DeveloperProfileConfiguration : IEntityTypeConfiguration<DeveloperProfile>
{
    private static readonly DateTimeOffset SeededAt = new(2026, 12, 10, 0, 0, 0, TimeSpan.Zero);

    public void Configure(EntityTypeBuilder<DeveloperProfile> builder)
    {
        builder.ToTable("developer_profile", table =>
        {
            table.HasCheckConstraint("ck_developer_profile_singleton", "id = 1");
            table.HasCheckConstraint(
                "ck_developer_profile_target_level",
                "default_target_level IN ('junior','mid','senior','architect','ai_assessed')");
        });

        builder.HasKey(profile => profile.Id);
        builder.Property(profile => profile.Id).ValueGeneratedNever();
        builder.Property(profile => profile.DisplayName).HasMaxLength(120);
        builder.Property(profile => profile.CurrentRole).HasMaxLength(160);
        builder.Property(profile => profile.YearsExperience).HasPrecision(4, 1);
        builder.Property(profile => profile.DefaultCareerProfileKey).HasMaxLength(80);
        builder.Property(profile => profile.DefaultTargetLevel).HasMaxLength(20);

        builder.HasData(new DeveloperProfile
        {
            Id = 1,
            UpdatedAt = SeededAt,
        });
    }
}
