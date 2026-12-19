using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class LearningRecommendationConfiguration : IEntityTypeConfiguration<LearningRecommendation>
{
    public void Configure(EntityTypeBuilder<LearningRecommendation> builder)
    {
        builder.ToTable("learning_recommendations", table =>
        {
            table.HasCheckConstraint("ck_learning_recommendations_recurrence_count", "recurrence_count >= 1");
            table.HasCheckConstraint(
                "ck_learning_recommendations_status",
                "status IN ('active','completed')");
        });

        builder.HasKey(recommendation => recommendation.Id);
        builder.Property(recommendation => recommendation.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(recommendation => recommendation.CompetencyKey).HasMaxLength(120);
        builder.Property(recommendation => recommendation.DedupeKey).HasMaxLength(64).IsFixedLength();
        builder.Property(recommendation => recommendation.Title).HasMaxLength(160);
        builder.Property(recommendation => recommendation.Activity).HasColumnType("text");
        builder.Property(recommendation => recommendation.Rationale).HasColumnType("text");
        builder.Property(recommendation => recommendation.RecurrenceCount).HasDefaultValue(1);
        builder.Property(recommendation => recommendation.Status).HasMaxLength(20).HasDefaultValue("active");
        builder.HasIndex(recommendation => new { recommendation.UserId, recommendation.CareerProfileId, recommendation.DedupeKey })
            .IsUnique()
            .HasDatabaseName("ux_learning_recommendations_profile_dedupe");
        builder.HasIndex(recommendation => new
            {
                recommendation.CareerProfileId,
                recommendation.Status,
                recommendation.RecurrenceCount,
                recommendation.UpdatedAt,
            })
            .IsDescending(false, false, true, true)
            .HasDatabaseName("ix_learning_recommendations_profile_status");
        builder.HasOne<CareerProfile>()
            .WithMany()
            .HasForeignKey(recommendation => recommendation.CareerProfileId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<SkillCatalogEntry>()
            .WithMany()
            .HasForeignKey(recommendation => recommendation.SkillId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(recommendation => recommendation.SourceInterviewId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(recommendation => recommendation.LastSourceInterviewId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
