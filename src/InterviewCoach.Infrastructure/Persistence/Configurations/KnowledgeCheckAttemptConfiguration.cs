using InterviewCoach.Domain.KnowledgeChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class KnowledgeCheckAttemptConfiguration : IEntityTypeConfiguration<KnowledgeCheckAttempt>
{
    public void Configure(EntityTypeBuilder<KnowledgeCheckAttempt> builder)
    {
        builder.ToTable("knowledge_check_attempts");
        builder.HasKey(attempt => attempt.Id);
        builder.Property(attempt => attempt.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(attempt => attempt.CareerProfileKey).HasMaxLength(80);
        builder.Property(attempt => attempt.Questions).HasColumnType("jsonb");
        builder.Property(attempt => attempt.Answers).HasColumnType("jsonb");
        // At most one open attempt for each Career Profile.
        builder.HasIndex(attempt => new { attempt.UserId, attempt.CareerProfileKey })
            .IsUnique()
            .HasFilter("submitted_at IS NULL")
            .HasDatabaseName("ux_knowledge_check_attempts_open");
    }
}
