using InterviewCoach.Domain.CareerProfiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class ProfileCompetencyConfiguration : IEntityTypeConfiguration<ProfileCompetency>
{
    public void Configure(EntityTypeBuilder<ProfileCompetency> builder)
    {
        builder.ToTable("profile_competencies", table => table.HasCheckConstraint(
            "ck_profile_competencies_coverage_weight",
            "coverage_weight >= 0 AND coverage_weight <= 1"));

        builder.HasKey(profileCompetency => profileCompetency.Id);
        builder.Property(profileCompetency => profileCompetency.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.HasOne<CareerProfileVersion>()
            .WithMany(version => version.Competencies)
            .HasForeignKey(profileCompetency => profileCompetency.CareerProfileVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(profileCompetency => profileCompetency.Competency)
            .WithMany()
            .HasForeignKey(profileCompetency => profileCompetency.CompetencyId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(profileCompetency => profileCompetency.CoverageWeight).HasPrecision(6, 5);
        builder.Property(profileCompetency => profileCompetency.LevelExpectations).HasColumnType("jsonb");
        builder.Property(profileCompetency => profileCompetency.ScenarioSeeds).HasColumnType("jsonb");
        builder.HasIndex(profileCompetency => new { profileCompetency.CareerProfileVersionId, profileCompetency.CompetencyId }).IsUnique();
        builder.HasIndex(profileCompetency => new { profileCompetency.CareerProfileVersionId, profileCompetency.SortOrder });
        builder.HasMany(profileCompetency => profileCompetency.Skills)
            .WithOne()
            .HasForeignKey(skill => skill.ProfileCompetencyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
