using InterviewCoach.Domain.Drills;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class InterviewDrillProgressConfiguration : IEntityTypeConfiguration<InterviewDrillProgress>
{
    public void Configure(EntityTypeBuilder<InterviewDrillProgress> builder)
    {
        builder.ToTable("interview_drill_progress", table =>
            table.HasCheckConstraint(
                "ck_interview_drill_progress_rating",
                "rating IN ('needs-practice','solid','strong')"));
        builder.HasKey(progress => progress.Id);
        builder.Property(progress => progress.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(progress => progress.ProfileKey).HasMaxLength(80);
        builder.Property(progress => progress.DrillId).HasMaxLength(80);
        builder.Property(progress => progress.CompetencyKey).HasMaxLength(120);
        builder.Property(progress => progress.Rating).HasMaxLength(20);
        builder.HasIndex(progress => new { progress.UserId, progress.ProfileKey, progress.DrillId })
            .IsUnique()
            .HasDatabaseName("ux_interview_drill_progress_user_profile_drill");
    }
}
