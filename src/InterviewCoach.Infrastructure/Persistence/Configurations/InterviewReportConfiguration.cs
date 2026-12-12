using InterviewCoach.Domain.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class InterviewReportConfiguration : IEntityTypeConfiguration<InterviewReport>
{
    public void Configure(EntityTypeBuilder<InterviewReport> builder)
    {
        builder.ToTable("interview_reports", table => table.HasCheckConstraint(
            "ck_interview_reports_status",
            "status IN ('pending','completed','failed')"));

        builder.HasKey(report => report.Id);
        builder.Property(report => report.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(report => report.Status).HasMaxLength(20).HasDefaultValue(ReportStatuses.Pending);
        builder.Property(report => report.Report).HasColumnType("jsonb");
        builder.Property(report => report.CoveragePartial).HasDefaultValue(false);
        builder.Property(report => report.AssessedLevel).HasMaxLength(20);
        builder.Property(report => report.ModelId).HasMaxLength(120);
        builder.Property(report => report.PromptVersion).HasMaxLength(40);
        builder.HasIndex(report => new { report.InterviewId, report.Version }).IsUnique();
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(report => report.InterviewId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
