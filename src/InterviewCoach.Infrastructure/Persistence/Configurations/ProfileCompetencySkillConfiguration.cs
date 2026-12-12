using InterviewCoach.Domain.CareerProfiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class ProfileCompetencySkillConfiguration : IEntityTypeConfiguration<ProfileCompetencySkill>
{
    public void Configure(EntityTypeBuilder<ProfileCompetencySkill> builder)
    {
        builder.ToTable("profile_competency_skills", table => table.HasCheckConstraint(
            "ck_profile_competency_skills_relevance_weight",
            "relevance_weight >= 0 AND relevance_weight <= 1"));

        builder.HasKey(skill => new { skill.ProfileCompetencyId, skill.SkillId });
        builder.HasOne<ProfileCompetency>()
            .WithMany(profileCompetency => profileCompetency.Skills)
            .HasForeignKey(skill => skill.ProfileCompetencyId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(skill => skill.Skill)
            .WithMany()
            .HasForeignKey(skill => skill.SkillId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Property(skill => skill.RelevanceWeight).HasPrecision(6, 5);
    }
}
