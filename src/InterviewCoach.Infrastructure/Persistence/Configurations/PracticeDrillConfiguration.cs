using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.JobInterviews;
using InterviewCoach.Domain.PrepBriefs;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class PracticeDrillConfiguration : IEntityTypeConfiguration<PracticeDrill>
{
    public void Configure(EntityTypeBuilder<PracticeDrill> builder)
    {
        builder.ToTable("practice_drills", table =>
        {
            table.HasCheckConstraint(
                "ck_practice_drills_status",
                "status IN ('ready','answered','evaluated')");
            table.HasCheckConstraint(
                "ck_practice_drills_target_level",
                "target_level IN ('junior','mid','senior','architect','ai_assessed')");
            table.HasCheckConstraint(
                "ck_practice_drills_judged_level",
                "judged_level IN ('junior','mid','senior','architect')");
            table.HasCheckConstraint(
                "ck_practice_drills_source",
                "((source_interview_id IS NOT NULL AND source_turn_id IS NOT NULL AND source_prep_brief_id IS NULL AND source_question_index IS NULL AND source_job_interview_question_id IS NULL) OR (source_interview_id IS NULL AND source_turn_id IS NULL AND source_prep_brief_id IS NOT NULL AND source_question_index IS NOT NULL AND source_job_interview_question_id IS NULL) OR (source_job_interview_question_id IS NOT NULL AND source_interview_id IS NULL AND source_turn_id IS NULL AND source_prep_brief_id IS NULL AND source_question_index IS NULL))");
        });

        builder.HasKey(drill => drill.Id);
        builder.Property(drill => drill.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(drill => drill.Question).HasColumnType("text");
        builder.Property(drill => drill.CompetencyKey).HasMaxLength(120);
        builder.Property(drill => drill.QuestionType).HasMaxLength(40);
        builder.Property(drill => drill.TargetLevel).HasMaxLength(20);
        builder.Property(drill => drill.JudgedLevel).HasMaxLength(20);
        builder.Property(drill => drill.Status).HasMaxLength(20).HasDefaultValue("ready");
        builder.Property(drill => drill.Answer).HasColumnType("text");
        builder.Property(drill => drill.Evaluation).HasColumnType("jsonb");
        builder.Property(drill => drill.ModelId).HasMaxLength(120);
        builder.Property(drill => drill.PromptVersion).HasMaxLength(40);
        builder.HasIndex(drill => drill.SourceInterviewId);
        builder.HasIndex(drill => drill.SourceTurnId);
        builder.HasIndex(drill => drill.SourcePrepBriefId);
        builder.HasIndex(drill => drill.SourceJobInterviewQuestionId);
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(drill => drill.SourceInterviewId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<InterviewTurn>()
            .WithMany()
            .HasForeignKey(drill => drill.SourceTurnId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<PrepBrief>()
            .WithMany()
            .HasForeignKey(drill => drill.SourcePrepBriefId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<JobInterviewQuestion>()
            .WithMany()
            .HasForeignKey(drill => drill.SourceJobInterviewQuestionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<CareerProfileVersion>()
            .WithMany()
            .HasForeignKey(drill => new { drill.CareerProfileVersionId, drill.CareerProfileId })
            .HasPrincipalKey(version => new { version.Id, version.CareerProfileId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
