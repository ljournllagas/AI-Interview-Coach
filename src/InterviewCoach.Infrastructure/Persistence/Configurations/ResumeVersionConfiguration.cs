using InterviewCoach.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class ResumeVersionConfiguration : IEntityTypeConfiguration<ResumeVersion>
{
    public void Configure(EntityTypeBuilder<ResumeVersion> builder)
    {
        builder.ToTable("resume_versions", table =>
        {
            table.HasCheckConstraint(
                "ck_resume_versions_analysis_status",
                "analysis_status IN ('pending','completed','failed','consent_required')");
            table.HasCheckConstraint(
                "ck_resume_versions_extraction_status",
                "extraction_status IN ('completed','failed')");
            table.HasCheckConstraint("ck_resume_versions_file_size_bytes", "file_size_bytes > 0");
        });

        builder.HasKey(version => version.Id);
        builder.Property(version => version.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(version => version.R2ObjectKey).HasColumnName("r2_object_key").HasColumnType("text");
        builder.Property(version => version.OriginalFileName).HasColumnType("text");
        builder.Property(version => version.ContentType).HasMaxLength(120);
        builder.Property(version => version.FileHash).HasColumnType("char(64)");
        builder.Property(version => version.ExtractedText).HasColumnType("text");
        builder.Property(version => version.ExtractionStatus).HasMaxLength(20);
        builder.Property(version => version.ExtractionError).HasMaxLength(40);
        builder.Property(version => version.Analysis).HasColumnType("jsonb");
        builder.Property(version => version.AnalysisStatus).HasMaxLength(20);
        builder.Property(version => version.AnalysisEdited).HasDefaultValue(false);
        builder.Property(version => version.TextHash).HasColumnType("char(64)");
        builder.Property(version => version.ParserVersion).HasMaxLength(40);
        builder.Property(version => version.PromptVersion).HasMaxLength(40);
        builder.Property(version => version.ModelId).HasMaxLength(120);
        builder.Property(version => version.CreatedAt).HasDefaultValueSql("now()");
        builder.HasIndex(version => new { version.ResumeId, version.VersionNumber }).IsUnique();
        builder.HasIndex(version => version.R2ObjectKey).IsUnique();
        builder.HasIndex(version => version.UploadId).IsUnique().HasDatabaseName("ix_resume_versions_upload_id");
        builder.HasOne<Resume>()
            .WithMany()
            .HasForeignKey(version => version.ResumeId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
