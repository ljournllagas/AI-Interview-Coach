using InterviewCoach.Domain.Study;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class StudyQuizAttemptConfiguration : IEntityTypeConfiguration<StudyQuizAttempt>
{
    public void Configure(EntityTypeBuilder<StudyQuizAttempt> builder)
    {
        builder.ToTable("study_quiz_attempts", table =>
            table.HasCheckConstraint(
                "ck_study_quiz_attempts_counts",
                "total_count > 0 AND correct_count >= 0 AND correct_count <= total_count"));
        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(attempt => attempt.Answers).HasColumnType("jsonb");
        builder.HasIndex(attempt => new { attempt.StudyLessonId, attempt.CreatedAt, attempt.Id })
            .IsDescending(false, true, true)
            .HasDatabaseName("ix_study_quiz_attempts_lesson_created_at");
        builder.HasOne<StudyLesson>()
            .WithMany()
            .HasForeignKey(attempt => attempt.StudyLessonId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
