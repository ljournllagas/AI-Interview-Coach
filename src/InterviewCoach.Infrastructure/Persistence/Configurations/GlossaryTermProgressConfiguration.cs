using InterviewCoach.Domain.Glossary;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class GlossaryTermProgressConfiguration : IEntityTypeConfiguration<GlossaryTermProgress>
{
    public void Configure(EntityTypeBuilder<GlossaryTermProgress> builder)
    {
        builder.ToTable("glossary_term_progress", table =>
        {
            table.HasCheckConstraint(
                "ck_glossary_term_progress_rating",
                "rating IS NULL OR rating IN ('needs-practice','got-it')");
            table.HasCheckConstraint(
                "ck_glossary_term_progress_rating_timestamp",
                "(rating IS NULL) = (rated_at IS NULL)");
        });
        builder.HasKey(progress => progress.Id);
        builder.Property(progress => progress.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(progress => progress.TermId).HasMaxLength(200);
        builder.Property(progress => progress.Rating).HasMaxLength(30);
        builder.Property(progress => progress.Saved).HasDefaultValue(false);
        builder.HasIndex(progress => new { progress.UserId, progress.TermId })
            .IsUnique()
            .HasDatabaseName("ux_glossary_term_progress_user_term");
    }
}
