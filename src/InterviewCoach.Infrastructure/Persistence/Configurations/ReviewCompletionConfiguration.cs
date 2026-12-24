using InterviewCoach.Domain.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class ReviewCompletionConfiguration : IEntityTypeConfiguration<ReviewCompletion>
{
    public void Configure(EntityTypeBuilder<ReviewCompletion> builder)
    {
        builder.ToTable("review_completions", table =>
        {
            table.HasCheckConstraint(
                "ck_review_completions_source",
                "source IN ('learning_plan','quiz_miss','drill','prep_bank','glossary','explain_back','coding_attempt','practice_drill')");
            table.HasCheckConstraint("ck_review_completions_step", "step BETWEEN 0 AND 4");
        });
        builder.HasKey(completion => completion.Id);
        builder.Property(completion => completion.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(completion => completion.Source).HasMaxLength(30);
        builder.Property(completion => completion.ItemKey).HasMaxLength(200);
        builder.HasIndex(completion => new { completion.UserId, completion.Source, completion.ItemKey })
            .IsUnique()
            .HasDatabaseName("ux_review_completions_user_source_item_key");
    }
}
