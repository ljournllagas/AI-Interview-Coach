using InterviewCoach.Domain.AnswerCoach;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class AnswerCoachEvaluationConfiguration : IEntityTypeConfiguration<AnswerCoachEvaluation>
{
    public void Configure(EntityTypeBuilder<AnswerCoachEvaluation> builder)
    {
        builder.ToTable("answer_coach_evaluations", table =>
        {
            table.HasCheckConstraint(
                "ck_answer_coach_evaluations_source",
                "source IN ('prep_bank','interview_drill')");
            table.HasCheckConstraint(
                "ck_answer_coach_evaluations_target_level",
                "target_level IN ('junior','mid','senior','architect','ai_assessed')");
            table.HasCheckConstraint(
                "ck_answer_coach_evaluations_judged_level",
                "judged_level IN ('junior','mid','senior','architect')");
        });
        builder.HasKey(evaluation => evaluation.Id);
        builder.Property(evaluation => evaluation.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(evaluation => evaluation.Source).HasMaxLength(30);
        builder.Property(evaluation => evaluation.ProfileKey).HasMaxLength(80);
        builder.Property(evaluation => evaluation.SourceItemId).HasMaxLength(200);
        builder.Property(evaluation => evaluation.CompetencyKey).HasMaxLength(120);
        builder.Property(evaluation => evaluation.CompetencyDisplayName).HasMaxLength(200);
        builder.Property(evaluation => evaluation.Question).HasMaxLength(2000);
        builder.Property(evaluation => evaluation.TargetLevel).HasMaxLength(20);
        builder.Property(evaluation => evaluation.JudgedLevel).HasMaxLength(20);
        builder.Property(evaluation => evaluation.Answer).HasMaxLength(2000);
        builder.Property(evaluation => evaluation.Evaluation).HasColumnType("jsonb");
        builder.Property(evaluation => evaluation.ModelId).HasMaxLength(120);
        builder.Property(evaluation => evaluation.PromptVersion).HasMaxLength(40);
        builder.HasIndex(evaluation => new
            {
                evaluation.UserId,
                evaluation.Source,
                evaluation.ProfileKey,
                evaluation.SourceItemId,
            })
            .IsUnique()
            .HasDatabaseName("ux_answer_coach_evaluations_user_source_profile_item");
    }
}
