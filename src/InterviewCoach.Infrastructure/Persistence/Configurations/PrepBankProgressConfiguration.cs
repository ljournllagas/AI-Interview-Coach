using InterviewCoach.Domain.PrepBank;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class PrepBankProgressConfiguration : IEntityTypeConfiguration<PrepBankProgress>
{
    public void Configure(EntityTypeBuilder<PrepBankProgress> builder)
    {
        builder.ToTable("prep_bank_progress", table =>
        {
            table.HasCheckConstraint(
                "ck_prep_bank_progress_rating",
                "rating IS NULL OR rating IN ('needs-practice','got-it')");
            table.HasCheckConstraint(
                "ck_prep_bank_progress_rating_timestamp",
                "(rating IS NULL AND rated_at IS NULL) OR (rating IS NOT NULL AND rated_at IS NOT NULL)");
        });
        builder.HasKey(progress => progress.Id);
        builder.Property(progress => progress.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(progress => progress.ProfileKey).HasMaxLength(80);
        builder.Property(progress => progress.QuestionId).HasMaxLength(200);
        builder.Property(progress => progress.CompetencyKey).HasMaxLength(120);
        builder.Property(progress => progress.Rating).HasMaxLength(20);
        builder.Property(progress => progress.AnswerDraft).HasMaxLength(2000);
        builder.HasIndex(progress => new { progress.UserId, progress.ProfileKey, progress.QuestionId })
            .IsUnique()
            .HasDatabaseName("ux_prep_bank_progress_user_profile_question");
    }
}
