using InterviewCoach.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class JobDescriptionVersionConfiguration : IEntityTypeConfiguration<JobDescriptionVersion>
{
    public void Configure(EntityTypeBuilder<JobDescriptionVersion> builder)
    {
        builder.ToTable("job_description_versions", table => table.HasCheckConstraint(
            "ck_job_description_versions_analysis_status",
            "analysis_status IN ('pending','completed','failed','consent_required')"));

        builder.HasKey(version => version.Id);
        builder.Property(version => version.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(version => version.RawText).HasColumnType("text");
        builder.Property(version => version.Analysis).HasColumnType("jsonb");
        builder.Property(version => version.AnalysisStatus).HasMaxLength(20);
        builder.Property(version => version.AnalysisEdited).HasDefaultValue(false);
        builder.Property(version => version.TextHash).HasColumnType("char(64)");
        builder.Property(version => version.ParserVersion).HasMaxLength(40);
        builder.Property(version => version.PromptVersion).HasMaxLength(40);
        builder.Property(version => version.ModelId).HasMaxLength(120);
        builder.Property(version => version.CreatedAt).HasDefaultValueSql("now()");
        builder.HasIndex(version => new { version.JobDescriptionId, version.VersionNumber }).IsUnique();
        builder.HasOne<JobDescription>()
            .WithMany()
            .HasForeignKey(version => version.JobDescriptionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
