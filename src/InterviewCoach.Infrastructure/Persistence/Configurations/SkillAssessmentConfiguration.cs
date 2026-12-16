using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class SkillAssessmentConfiguration : IEntityTypeConfiguration<SkillAssessment>
{
    public void Configure(EntityTypeBuilder<SkillAssessment> builder)
    {
        builder.ToTable("skill_assessments", table =>
        {
            table.HasCheckConstraint("ck_skill_assessments_source", "source IN ('ai','manual')");
            table.HasCheckConstraint(
                "ck_skill_assessments_proficiency",
                "proficiency IN ('beginner','basic','intermediate','advanced','expert')");
            table.HasCheckConstraint(
                "ck_skill_assessments_confidence",
                "confidence IS NULL OR confidence IN ('low','medium','high')");
            table.HasCheckConstraint(
                "ck_skill_assessments_shape",
                "(source = 'ai' AND interview_id IS NOT NULL AND turn_id IS NOT NULL AND competency_key IS NOT NULL "
                + "AND confidence IS NOT NULL AND evidence IS NOT NULL AND explanation IS NULL) "
                + "OR (source = 'manual' AND explanation IS NOT NULL AND interview_id IS NULL AND turn_id IS NULL "
                + "AND competency_key IS NULL AND confidence IS NULL AND evidence IS NULL)");
        });

        builder.HasKey(assessment => assessment.Id);
        builder.Property(assessment => assessment.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(assessment => assessment.CompetencyKey).HasMaxLength(120);
        builder.Property(assessment => assessment.Source).HasMaxLength(10);
        builder.Property(assessment => assessment.Proficiency).HasMaxLength(20);
        builder.Property(assessment => assessment.Confidence).HasMaxLength(20);
        builder.Property(assessment => assessment.Evidence).HasColumnType("text");
        builder.Property(assessment => assessment.Explanation).HasColumnType("text");
        builder.HasIndex(assessment => new { assessment.TurnId, assessment.SkillId })
            .IsUnique()
            .HasFilter("turn_id IS NOT NULL")
            .HasDatabaseName("ux_skill_assessments_turn_skill");
        builder.HasIndex(assessment => new { assessment.CareerProfileId, assessment.SkillId, assessment.AssessedAt })
            .IsDescending(false, false, true)
            .HasDatabaseName("ix_skill_assessments_profile_skill_assessed");
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(assessment => assessment.InterviewId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<InterviewTurn>()
            .WithMany()
            .HasForeignKey(assessment => assessment.TurnId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CareerProfile>()
            .WithMany()
            .HasForeignKey(assessment => assessment.CareerProfileId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SkillCatalogEntry>()
            .WithMany()
            .HasForeignKey(assessment => assessment.SkillId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
