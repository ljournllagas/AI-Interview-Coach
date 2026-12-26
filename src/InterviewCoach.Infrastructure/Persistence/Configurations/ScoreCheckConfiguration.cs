using InterviewCoach.Domain.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class ScoreCheckConfiguration : IEntityTypeConfiguration<ScoreCheck>
{
    public void Configure(EntityTypeBuilder<ScoreCheck> builder)
    {
        builder.ToTable("score_checks", table =>
        {
            table.HasCheckConstraint(
                "ck_score_checks_reason", "reason IN ('too_low', 'too_high', 'not_what_i_said', 'other')");
            table.HasCheckConstraint(
                "ck_score_checks_agreement", "agreement IN ('agree', 'differ', 'not_comparable')");
        });
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(x => x.Reason).HasMaxLength(20);
        builder.Property(x => x.FirstScores).HasColumnType("jsonb");
        builder.Property(x => x.SecondScores).HasColumnType("jsonb");
        builder.Property(x => x.FirstModelId).HasMaxLength(120);
        builder.Property(x => x.FirstPromptVersion).HasMaxLength(40);
        builder.Property(x => x.FirstOverall).HasPrecision(4, 2);
        builder.Property(x => x.SecondOverall).HasPrecision(4, 2);
        builder.Property(x => x.Agreement).HasMaxLength(20);
        builder.Property(x => x.ModelId).HasMaxLength(120);
        builder.Property(x => x.PromptVersion).HasMaxLength(40);
        builder.HasIndex(x => x.TurnId).IsUnique();
        builder.HasOne<Interview>().WithMany().HasForeignKey(x => x.InterviewId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<InterviewTurn>().WithMany().HasForeignKey(x => x.TurnId).OnDelete(DeleteBehavior.Cascade);
    }
}
