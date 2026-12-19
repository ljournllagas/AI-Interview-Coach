using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class LearningPlanItemConfiguration : IEntityTypeConfiguration<LearningPlanItem>
{
    public void Configure(EntityTypeBuilder<LearningPlanItem> builder)
    {
        builder.ToTable("learning_plan_items", table =>
            table.HasCheckConstraint(
                "ck_learning_plan_items_status",
                "status IN ('active','completed')"));

        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(item => item.CompetencyKey).HasMaxLength(120);
        builder.Property(item => item.Status).HasMaxLength(20).HasDefaultValue("active");
        builder.HasIndex(item => new { item.UserId, item.CareerProfileId, item.CompetencyKey })
            .IsUnique()
            .HasDatabaseName("ux_learning_plan_items_profile_competency");
        builder.HasIndex(item => new { item.CareerProfileId, item.Status })
            .HasDatabaseName("ix_learning_plan_items_profile_status");
        builder.HasOne<CareerProfile>()
            .WithMany()
            .HasForeignKey(item => item.CareerProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
