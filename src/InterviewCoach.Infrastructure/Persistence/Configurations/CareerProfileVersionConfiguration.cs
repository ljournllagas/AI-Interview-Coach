using InterviewCoach.Domain.CareerProfiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class CareerProfileVersionConfiguration : IEntityTypeConfiguration<CareerProfileVersion>
{
    public void Configure(EntityTypeBuilder<CareerProfileVersion> builder)
    {
        builder.ToTable("career_profile_versions", table => table.HasCheckConstraint(
            "ck_career_profile_versions_status",
            "status IN ('published','retired')"));

        builder.HasKey(version => version.Id);
        builder.Property(version => version.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(version => version.Status).HasMaxLength(20);
        builder.Property(version => version.DisplayName).HasMaxLength(160);
        builder.Property(version => version.QuestionBlueprint).HasColumnType("jsonb");
        builder.Property(version => version.RubricDefinition).HasColumnType("jsonb");
        builder.Property(version => version.RubricVersion).HasMaxLength(40);
        builder.Property(version => version.CodingCapabilities).HasColumnType("jsonb");
        builder.Property(version => version.ContentHash).HasMaxLength(64);
        builder.HasIndex(version => new { version.CareerProfileId, version.VersionNumber }).IsUnique();
        builder.HasIndex(version => new { version.Id, version.CareerProfileId }).IsUnique();
    }
}
