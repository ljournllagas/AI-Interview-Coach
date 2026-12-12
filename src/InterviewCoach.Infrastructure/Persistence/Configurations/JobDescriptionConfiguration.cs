using InterviewCoach.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class JobDescriptionConfiguration : IEntityTypeConfiguration<JobDescription>
{
    public void Configure(EntityTypeBuilder<JobDescription> builder)
    {
        builder.ToTable("job_descriptions", table => table.HasCheckConstraint(
            "ck_job_descriptions_status",
            "status IN ('active','archived')"));

        builder.HasKey(job => job.Id);
        builder.Property(job => job.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(job => job.Title).HasMaxLength(200);
        builder.Property(job => job.TitleIsUserSet).HasDefaultValue(false);
        builder.Property(job => job.Company).HasMaxLength(200);
        builder.Property(job => job.Status).HasMaxLength(20).HasDefaultValue("active");
        builder.Property(job => job.LatestVersionNumber).HasDefaultValue(1);
        builder.Property(job => job.CreatedAt).HasDefaultValueSql("now()");
    }
}
