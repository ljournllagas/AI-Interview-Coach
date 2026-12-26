using InterviewCoach.Domain.JobInterviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class JobInterviewQuestionConfiguration : IEntityTypeConfiguration<JobInterviewQuestion>
{
    public void Configure(EntityTypeBuilder<JobInterviewQuestion> builder)
    {
        builder.ToTable("job_interview_questions");
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(row => row.Question).HasMaxLength(1000);
        builder.Property(row => row.MyAnswer).HasMaxLength(2000);
        builder.Property(row => row.SelfRating).HasMaxLength(20);
        builder.Property(row => row.CompetencyKey).HasMaxLength(120);
        builder.Property(row => row.QuestionType).HasMaxLength(40);
        builder.HasOne<JobInterview>()
            .WithMany()
            .HasForeignKey(row => row.JobInterviewId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(row => new { row.JobInterviewId, row.Sequence });
    }
}
