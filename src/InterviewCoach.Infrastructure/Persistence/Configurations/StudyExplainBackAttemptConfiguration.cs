using InterviewCoach.Domain.Study;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class StudyExplainBackAttemptConfiguration : IEntityTypeConfiguration<StudyExplainBackAttempt>
{
    public void Configure(EntityTypeBuilder<StudyExplainBackAttempt> builder)
    {
        builder.ToTable("study_explain_back_attempts", table =>
        {
            table.HasCheckConstraint(
                "ck_study_explain_back_attempts_counts",
                "key_point_count BETWEEN 2 AND 5 AND checked_count >= 0 AND checked_count <= key_point_count");
            table.HasCheckConstraint(
                "ck_study_explain_back_attempts_explanation",
                "char_length(explanation) BETWEEN 1 AND 2000");
        });
        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(attempt => attempt.PromptId).HasMaxLength(20);
        builder.Property(attempt => attempt.Explanation).HasColumnType("text");
        builder.Property(attempt => attempt.CheckedKeyPoints)
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'[]'::jsonb");
        builder.HasIndex(attempt => new { attempt.StudyLessonId, attempt.PromptId, attempt.CreatedAt, attempt.Id })
            .IsDescending(false, false, true, true)
            .HasDatabaseName("ix_study_explain_back_attempts_lesson_prompt_created_at");
        builder.HasOne<StudyLesson>()
            .WithMany()
            .HasForeignKey(attempt => attempt.StudyLessonId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
