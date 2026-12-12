using InterviewCoach.Domain.CareerProfiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class CareerProfileConfiguration : IEntityTypeConfiguration<CareerProfile>
{
    public void Configure(EntityTypeBuilder<CareerProfile> builder)
    {
        builder.ToTable("career_profiles", table => table.HasCheckConstraint(
            "ck_career_profiles_lifecycle_status",
            "lifecycle_status IN ('planned','active','retired')"));

        builder.HasKey(profile => profile.Id);
        builder.Property(profile => profile.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(profile => profile.ProfileKey).HasMaxLength(80);
        builder.HasIndex(profile => profile.ProfileKey).IsUnique();
        builder.Property(profile => profile.DisplayName).HasMaxLength(160);
        builder.Property(profile => profile.LifecycleStatus).HasMaxLength(20);
        builder.HasMany(profile => profile.Versions)
            .WithOne(version => version.CareerProfile)
            .HasForeignKey(version => version.CareerProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
