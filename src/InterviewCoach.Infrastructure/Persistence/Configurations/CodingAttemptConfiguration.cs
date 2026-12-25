using InterviewCoach.Domain.Coding;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class CodingAttemptConfiguration : IEntityTypeConfiguration<CodingAttempt>
{
    public void Configure(EntityTypeBuilder<CodingAttempt> builder)
    {
        builder.ToTable("coding_attempts", table =>
        {
            table.HasCheckConstraint(
                "ck_coding_attempts_language",
                "language IN ('csharp','python')");
            table.HasCheckConstraint(
                "ck_coding_attempts_status",
                "status IN ('passed','failed','compile_error','runtime_error','timeout')");
            table.HasCheckConstraint(
                "ck_coding_attempts_counts",
                "passed_tests >= 0 AND total_tests >= 0 AND passed_tests <= total_tests");
            table.HasCheckConstraint(
                "ck_coding_attempts_rating",
                "rating IS NULL OR rating IN ('needs-practice','got-it')");
            table.HasCheckConstraint(
                "ck_coding_attempts_rating_timestamp",
                "(rating IS NULL) = (rated_at IS NULL)");
        });
        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(attempt => attempt.ChallengeKey).HasMaxLength(80);
        builder.Property(attempt => attempt.Language).HasMaxLength(20);
        builder.Property(attempt => attempt.CareerProfileKey).HasMaxLength(80);
        builder.Property(attempt => attempt.Code).HasColumnType("text");
        builder.Property(attempt => attempt.Status).HasMaxLength(20);
        builder.Property(attempt => attempt.Result).HasColumnType("jsonb");
        builder.Property(attempt => attempt.Feedback).HasColumnType("jsonb");
        builder.Property(attempt => attempt.FeedbackPromptVersion).HasMaxLength(40);
        builder.Property(attempt => attempt.FeedbackModelId).HasMaxLength(120);
        builder.Property(attempt => attempt.Rating).HasMaxLength(30);
        builder.HasIndex(attempt => new { attempt.CareerProfileKey, attempt.CreatedAt, attempt.Id })
            .HasDatabaseName("ix_coding_attempts_profile_created_at")
            .IsDescending(false, true, true);
        builder.HasIndex(attempt => new
            {
                attempt.CareerProfileKey,
                attempt.ChallengeKey,
                attempt.CreatedAt,
                attempt.Id,
            })
            .HasDatabaseName("ix_coding_attempts_challenge_profile_created_at")
            .IsDescending(false, false, true, true);
    }
}
