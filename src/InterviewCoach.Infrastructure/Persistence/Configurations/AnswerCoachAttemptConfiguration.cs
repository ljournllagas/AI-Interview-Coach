using InterviewCoach.Domain.AnswerCoach;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class AnswerCoachAttemptConfiguration : IEntityTypeConfiguration<AnswerCoachAttempt>
{
    public void Configure(EntityTypeBuilder<AnswerCoachAttempt> builder)
    {
        builder.ToTable("answer_coach_attempts", table =>
        {
            table.HasCheckConstraint(
                "ck_answer_coach_attempts_source",
                "source IN ('prep_bank','interview_drill')");
            table.HasCheckConstraint(
                "ck_answer_coach_attempts_target_level",
                "target_level IN ('junior','mid','senior','architect','ai_assessed')");
            table.HasCheckConstraint(
                "ck_answer_coach_attempts_judged_level",
                "judged_level IN ('junior','mid','senior','architect')");
        });
        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(attempt => attempt.Source).HasMaxLength(30);
        builder.Property(attempt => attempt.ProfileKey).HasMaxLength(80);
        builder.Property(attempt => attempt.SourceItemId).HasMaxLength(200);
        builder.Property(attempt => attempt.TargetLevel).HasMaxLength(20);
        builder.Property(attempt => attempt.JudgedLevel).HasMaxLength(20);
        builder.Property(attempt => attempt.Answer).HasMaxLength(2000);
        builder.Property(attempt => attempt.Evaluation).HasColumnType("jsonb");
        builder.Property(attempt => attempt.WeightedScore).HasPrecision(4, 2);
        builder.Property(attempt => attempt.ModelId).HasMaxLength(120);
        builder.Property(attempt => attempt.PromptVersion).HasMaxLength(40);
        builder.HasIndex(attempt => new
            {
                attempt.UserId,
                attempt.Source,
                attempt.ProfileKey,
                attempt.SourceItemId,
                attempt.EvaluatedAt,
            })
            .IsDescending(false, false, false, false, true)
            .HasDatabaseName("ix_answer_coach_attempts_user_item_evaluated_at");
    }
}
