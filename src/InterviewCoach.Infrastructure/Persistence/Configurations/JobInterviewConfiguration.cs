using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.JobInterviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class JobInterviewConfiguration : IEntityTypeConfiguration<JobInterview>
{
    public void Configure(EntityTypeBuilder<JobInterview> builder)
    {
        builder.ToTable("job_interviews");
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(row => row.CareerProfileKey).HasMaxLength(120);
        builder.Property(row => row.TargetLevel).HasMaxLength(20);
        builder.Property(row => row.Label).HasMaxLength(80);
        builder.Property(row => row.RoundType).HasMaxLength(20);
        builder.Property(row => row.Status).HasMaxLength(20);
        builder.Property(row => row.Result).HasMaxLength(20);
        builder.Property(row => row.Notes).HasMaxLength(2000);
        builder.HasOne<JobDescription>()
            .WithMany()
            .HasForeignKey(row => row.JobDescriptionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(row => new { row.UserId, row.InterviewDate })
            .HasDatabaseName("ix_job_interviews_user_date");
    }
}
