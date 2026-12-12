using InterviewCoach.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class ResumeConfiguration : IEntityTypeConfiguration<Resume>
{
    public void Configure(EntityTypeBuilder<Resume> builder)
    {
        builder.ToTable("resumes", table => table.HasCheckConstraint(
            "ck_resumes_status",
            "status IN ('active','archived')"));

        builder.HasKey(resume => resume.Id);
        builder.Property(resume => resume.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(resume => resume.DisplayName).HasMaxLength(200);
        builder.Property(resume => resume.Status).HasMaxLength(20).HasDefaultValue("active");
        builder.Property(resume => resume.LatestVersionNumber).HasDefaultValue(1);
        builder.Property(resume => resume.CreatedAt).HasDefaultValueSql("now()");
    }
}
