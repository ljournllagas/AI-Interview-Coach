using InterviewCoach.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class ContentReportConfiguration : IEntityTypeConfiguration<ContentReport>
{
    public void Configure(EntityTypeBuilder<ContentReport> builder)
    {
        builder.ToTable("content_reports", table =>
        {
            table.HasCheckConstraint(
                "ck_content_reports_content_type",
                "content_type IN ('prep_bank', 'interview_drill', 'coding_challenge', 'glossary_term')");
            table.HasCheckConstraint(
                "ck_content_reports_reason", "reason IN ('wrong', 'unclear', 'out_of_date', 'broken_link')");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.ContentType).HasMaxLength(30);
        builder.Property(x => x.ContentId).HasMaxLength(200);
        builder.Property(x => x.Reason).HasMaxLength(20);
        builder.Property(x => x.Note).HasMaxLength(500);
        builder.HasIndex(x => new { x.UserId, x.ContentType, x.ContentId }).IsUnique();
    }
}
