using InterviewCoach.Domain.Drills;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class InterviewDrillDraftConfiguration : IEntityTypeConfiguration<InterviewDrillDraft>
{
    public void Configure(EntityTypeBuilder<InterviewDrillDraft> builder)
    {
        builder.ToTable("interview_drill_drafts");
        builder.HasKey(draft => draft.Id);
        builder.Property(draft => draft.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(draft => draft.ProfileKey).HasMaxLength(80);
        builder.Property(draft => draft.DrillId).HasMaxLength(80);
        builder.Property(draft => draft.AnswerDraft).HasMaxLength(2000);
        builder.HasIndex(draft => new { draft.UserId, draft.ProfileKey, draft.DrillId })
            .IsUnique()
            .HasDatabaseName("ux_interview_drill_drafts_user_profile_drill");
    }
}
