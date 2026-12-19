using InterviewCoach.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class DocumentAnalysisCacheEntryConfiguration : IEntityTypeConfiguration<DocumentAnalysisCacheEntry>
{
    public void Configure(EntityTypeBuilder<DocumentAnalysisCacheEntry> builder)
    {
        builder.ToTable("document_analysis_cache", table => table.HasCheckConstraint(
            "ck_document_analysis_cache_kind",
            "kind IN ('job_description','resume')"));

        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(entry => entry.Kind).HasMaxLength(20);
        builder.Property(entry => entry.TextHash).HasColumnType("char(64)");
        builder.Property(entry => entry.ParserVersion).HasMaxLength(40);
        builder.Property(entry => entry.PromptVersion).HasMaxLength(40);
        builder.Property(entry => entry.ModelId).HasMaxLength(120);
        builder.Property(entry => entry.Analysis).HasColumnType("jsonb");
        builder.Property(entry => entry.Edited).HasDefaultValue(false);
        builder.Property(entry => entry.CreatedAt).HasDefaultValueSql("now()");
        builder.HasIndex(entry => new { entry.UserId, entry.Kind, entry.TextHash, entry.ParserVersion, entry.PromptVersion, entry.ModelId })
            .IsUnique()
            .HasDatabaseName("ux_document_analysis_cache_key");
    }
}
