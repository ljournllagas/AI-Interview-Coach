using InterviewCoach.Domain.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class InterviewTurnHintConfiguration : IEntityTypeConfiguration<InterviewTurnHint>
{
    public void Configure(EntityTypeBuilder<InterviewTurnHint> builder)
    {
        builder.ToTable("interview_turn_hints", table =>
            table.HasCheckConstraint("ck_interview_turn_hints_level", "level BETWEEN 1 AND 3"));

        builder.HasKey(hint => hint.Id);
        builder.Property(hint => hint.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(hint => hint.HintId).HasColumnType("uuid");
        builder.Property(hint => hint.Level).HasColumnType("smallint");
        builder.Property(hint => hint.Text).HasMaxLength(1600);
        builder.Property(hint => hint.PromptVersion).HasMaxLength(40);
        builder.Property(hint => hint.ModelId).HasMaxLength(120);
        builder.HasIndex(hint => new { hint.TurnId, hint.HintId })
            .IsUnique()
            .HasDatabaseName("ux_interview_turn_hints_turn_id_hint_id");
        builder.HasIndex(hint => new { hint.TurnId, hint.Level })
            .IsUnique()
            .HasDatabaseName("ux_interview_turn_hints_turn_id_level");
        builder.HasIndex(hint => hint.InterviewId)
            .HasDatabaseName("ix_interview_turn_hints_interview_id");
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(hint => hint.InterviewId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<InterviewTurn>()
            .WithMany()
            .HasForeignKey(hint => hint.TurnId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
