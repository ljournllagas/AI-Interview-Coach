using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class LearningRecommendationSourceConfiguration : IEntityTypeConfiguration<LearningRecommendationSource>
{
    public void Configure(EntityTypeBuilder<LearningRecommendationSource> builder)
    {
        builder.ToTable("learning_recommendation_sources");

        builder.HasKey(source => new { source.RecommendationId, source.InterviewId });
        builder.HasOne<LearningRecommendation>()
            .WithMany()
            .HasForeignKey(source => source.RecommendationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(source => source.InterviewId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
