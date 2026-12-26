using InterviewCoach.Domain.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class InterviewTurnConfiguration : IEntityTypeConfiguration<InterviewTurn>
{
    public void Configure(EntityTypeBuilder<InterviewTurn> builder)
    {
        builder.ToTable("interview_turns");

        builder.HasKey(turn => turn.Id);
        builder.Property(turn => turn.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(turn => turn.Question).HasColumnType("text");
        builder.Property(turn => turn.Answer).HasColumnType("text");
        builder.Property(turn => turn.CompetencyKey).HasMaxLength(120);
        builder.Property(turn => turn.IsFollowUp).HasDefaultValue(false);
        builder.Property(turn => turn.QuestionType).HasMaxLength(40);
        builder.Property(turn => turn.DesignStage).HasMaxLength(20);
        builder.Property(turn => turn.AnswerBoard).HasColumnType("jsonb");
        builder.HasIndex(turn => new { turn.InterviewId, turn.Sequence }).IsUnique();
        builder.HasIndex(turn => new { turn.InterviewId, turn.AnswerId })
            .IsUnique()
            .HasFilter("answer_id IS NOT NULL")
            .HasDatabaseName("ix_interview_turns_interview_id_answer_id");
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(turn => turn.InterviewId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
