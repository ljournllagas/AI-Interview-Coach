using InterviewCoach.Domain.Ai;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class AiUsageLedgerEntryConfiguration : IEntityTypeConfiguration<AiUsageLedgerEntry>
{
    public void Configure(EntityTypeBuilder<AiUsageLedgerEntry> builder)
    {
        builder.ToTable("ai_usage_ledger", table => table.HasCheckConstraint(
            "ck_ai_usage_ledger_reservation_status",
            "reservation_status IN ('reserved','reconciled','released','failed')"));

        builder.HasKey(entry => entry.Id);
        builder.Property(entry => entry.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(entry => entry.OperationId).HasMaxLength(160);
        builder.HasIndex(entry => new { entry.UserId, entry.OperationId })
            .IsUnique()
            .HasDatabaseName("ux_ai_usage_ledger_user_operation");
        builder.Property(entry => entry.TaskAlias).HasMaxLength(80);
        builder.Property(entry => entry.Provider).HasMaxLength(40).HasDefaultValue("google_gemini");
        builder.Property(entry => entry.ModelId).HasMaxLength(120);
        builder.Property(entry => entry.InputTokens).HasDefaultValue(0L);
        builder.Property(entry => entry.OutputTokens).HasDefaultValue(0L);
        builder.Property(entry => entry.InputAudioSeconds).HasPrecision(14, 3).HasDefaultValue(0m);
        builder.Property(entry => entry.OutputAudioSeconds).HasPrecision(14, 3).HasDefaultValue(0m);
        builder.Property(entry => entry.ThinkingTokens).HasDefaultValue(0L);
        builder.Property(entry => entry.EstimatedCostUsd).HasPrecision(14, 8).HasDefaultValue(0m);
        builder.Property(entry => entry.ActualCostUsd).HasPrecision(14, 8);
        builder.Property(entry => entry.FxPhpPerUsd).HasPrecision(10, 4);
        builder.Property(entry => entry.EstimatedCostPhp).HasPrecision(12, 4).HasDefaultValue(0m);
        builder.Property(entry => entry.ActualCostPhp).HasPrecision(12, 4);
        builder.Property(entry => entry.ReservationStatus).HasMaxLength(20);
        builder.Property(entry => entry.RateCardVersion).HasMaxLength(40);
        builder.Property(entry => entry.UsageMetadata).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb");
        builder.Property(entry => entry.CreatedAt).HasDefaultValueSql("now()");
        builder.HasIndex(entry => entry.CreatedAt).HasDatabaseName("ix_ai_usage_period");
    }
}
