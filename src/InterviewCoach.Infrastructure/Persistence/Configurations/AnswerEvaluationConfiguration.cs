using InterviewCoach.Domain.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class AnswerEvaluationConfiguration : IEntityTypeConfiguration<AnswerEvaluation>
{
    public void Configure(EntityTypeBuilder<AnswerEvaluation> builder)
    {
        builder.ToTable("answer_evaluations");

        builder.HasKey(evaluation => evaluation.Id);
        builder.Property(evaluation => evaluation.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(evaluation => evaluation.JudgedLevel).HasMaxLength(20);
        builder.Property(evaluation => evaluation.RubricVersion).HasMaxLength(40);
        builder.Property(evaluation => evaluation.Scores).HasColumnType("jsonb").HasDefaultValue("{}");
        builder.Property(evaluation => evaluation.Directive).HasColumnType("jsonb");
        builder.Property(evaluation => evaluation.ModelId).HasMaxLength(120);
        builder.Property(evaluation => evaluation.PromptVersion).HasMaxLength(40);
        builder.HasIndex(evaluation => evaluation.TurnId).IsUnique();
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(evaluation => evaluation.InterviewId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<InterviewTurn>()
            .WithMany()
            .HasForeignKey(evaluation => evaluation.TurnId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
