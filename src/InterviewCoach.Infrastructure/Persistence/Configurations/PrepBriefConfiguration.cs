using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.PrepBriefs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class PrepBriefConfiguration : IEntityTypeConfiguration<PrepBrief>
{
    public void Configure(EntityTypeBuilder<PrepBrief> builder)
    {
        builder.ToTable("prep_briefs");

        builder.HasKey(brief => brief.Id);
        builder.Property(brief => brief.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(brief => brief.InputHash).HasColumnType("char(64)").HasMaxLength(64).IsFixedLength();
        builder.Property(brief => brief.PromptVersion).HasMaxLength(40);
        builder.Property(brief => brief.ModelId).HasMaxLength(120);
        builder.Property(brief => brief.Content).HasColumnType("jsonb");

        builder.HasIndex(brief => brief.JobDescriptionVersionId)
            .HasDatabaseName("ix_prep_briefs_job_description_version_id");
        builder.HasIndex(brief => brief.ResumeVersionId)
            .HasDatabaseName("ix_prep_briefs_resume_version_id");
        builder.HasIndex(brief => brief.CareerProfileId)
            .HasDatabaseName("ix_prep_briefs_career_profile_id");
        builder.HasIndex(brief => new
            {
                brief.JobDescriptionVersionId,
                brief.CareerProfileId,
                brief.InputHash,
            })
            .HasDatabaseName("ix_prep_briefs_lookup");

        builder.HasOne<JobDescriptionVersion>()
            .WithMany()
            .HasForeignKey(brief => brief.JobDescriptionVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<ResumeVersion>()
            .WithMany()
            .HasForeignKey(brief => brief.ResumeVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CareerProfile>()
            .WithMany()
            .HasForeignKey(brief => brief.CareerProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
