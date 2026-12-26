using InterviewCoach.Domain.Ai;
using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Documents;
using InterviewCoach.Domain.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class InterviewConfiguration : IEntityTypeConfiguration<Interview>
{
    public void Configure(EntityTypeBuilder<Interview> builder)
    {
        builder.ToTable("interviews", table =>
        {
            table.HasCheckConstraint(
                "ck_interviews_status",
                "status IN ('ready','active','paused','interrupted','expired','ended','abandoned')");
            table.HasCheckConstraint("ck_interviews_paused_reason", "paused_reason IN ('budget')");
            table.HasCheckConstraint("ck_interviews_mode", "mode IN ('interview','learning')");
            table.HasCheckConstraint("ck_interviews_channel", "channel IN ('text','voice')");
            table.HasCheckConstraint("ck_interviews_format", "format IN ('standard','design_round')");
            table.HasCheckConstraint(
                "ck_interviews_target_level",
                "target_level IN ('junior','mid','senior','architect','ai_assessed')");
            table.HasCheckConstraint(
                "ck_interviews_starting_level",
                "starting_level IN ('junior','mid','senior','architect')");
            table.HasCheckConstraint(
                "ck_interviews_duration_limit_minutes",
                "duration_limit_minutes IN (15,30,45,60,90,120)");
            table.HasCheckConstraint("ck_interviews_active_seconds", "active_seconds >= 0");
        });

        builder.HasKey(interview => interview.Id);
        builder.Property(interview => interview.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(interview => interview.Status).HasMaxLength(20).HasDefaultValue("ready");
        builder.Property(interview => interview.PausedReason).HasMaxLength(20);
        builder.Property(interview => interview.CareerProfileKey).HasMaxLength(100);
        builder.Property(interview => interview.RubricVersion).HasMaxLength(40);
        builder.Property(interview => interview.Mode).HasMaxLength(20);
        builder.Property(interview => interview.Channel).HasMaxLength(20);
        builder.Property(interview => interview.Format).HasMaxLength(20).HasDefaultValue("standard");
        builder.Property(interview => interview.TargetLevel).HasMaxLength(20);
        builder.Property(interview => interview.StartingLevel).HasMaxLength(20);
        builder.Property(interview => interview.TargetRoleTitle).HasMaxLength(200);
        builder.Property(interview => interview.Plan).HasColumnType("jsonb");
        builder.Property(interview => interview.ActiveSeconds).HasDefaultValue(0);
        builder.Property(interview => interview.ReservationSpendBaselinePhp).HasPrecision(12, 4).HasDefaultValue(0m);
        builder.Property(interview => interview.VoicePromptVersion).HasMaxLength(40);
        builder.Property(interview => interview.LiveModelId).HasMaxLength(100);
        builder.Property(interview => interview.VoiceNextCompetency).HasMaxLength(120);
        builder.Property(interview => interview.VoiceSummary).HasColumnType("text");
        builder.HasOne<CareerProfileVersion>()
            .WithMany()
            .HasForeignKey(interview => new { interview.CareerProfileVersionId, interview.CareerProfileId })
            .HasPrincipalKey(version => new { version.Id, version.CareerProfileId })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<JobDescriptionVersion>()
            .WithMany()
            .HasForeignKey(interview => interview.JobDescriptionVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<ResumeVersion>()
            .WithMany()
            .HasForeignKey(interview => interview.ResumeVersionId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<AiUsageLedgerEntry>()
            .WithMany()
            .HasForeignKey(interview => interview.ReservationLedgerEntryId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
