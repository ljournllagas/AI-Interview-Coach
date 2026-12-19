using InterviewCoach.Domain.Study;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class StudyLearningRecordConfiguration : IEntityTypeConfiguration<StudyLearningRecord>
{
    public void Configure(EntityTypeBuilder<StudyLearningRecord> builder)
    {
        builder.ToTable("study_learning_records");
        builder.HasKey(record => record.Id);
        builder.Property(record => record.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(record => record.Title).HasMaxLength(200);
        builder.Property(record => record.BodyMarkdown).HasColumnType("text");
        builder.HasIndex(record => record.StudyWorkspaceId)
            .HasDatabaseName("ix_study_learning_records_workspace_id");
        builder.HasOne<StudyWorkspace>()
            .WithMany()
            .HasForeignKey(record => record.StudyWorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
