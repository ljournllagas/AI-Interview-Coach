using InterviewCoach.Domain.Study;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class StudyReferenceDocConfiguration : IEntityTypeConfiguration<StudyReferenceDoc>
{
    public void Configure(EntityTypeBuilder<StudyReferenceDoc> builder)
    {
        builder.ToTable("study_reference_docs");
        builder.HasKey(doc => doc.Id);
        builder.Property(doc => doc.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(doc => doc.Title).HasMaxLength(200);
        builder.Property(doc => doc.BodyMarkdown).HasColumnType("text");
        builder.Property(doc => doc.Citations).HasColumnType("jsonb");
        builder.Property(doc => doc.PromptVersion).HasMaxLength(40);
        builder.Property(doc => doc.ModelId).HasMaxLength(120);
        builder.Property(doc => doc.InputHash).HasColumnType("char(64)").HasMaxLength(64).IsFixedLength();
        builder.HasIndex(doc => doc.StudyWorkspaceId)
            .HasDatabaseName("ix_study_reference_docs_workspace_id");
        builder.HasOne<StudyWorkspace>()
            .WithMany()
            .HasForeignKey(doc => doc.StudyWorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
