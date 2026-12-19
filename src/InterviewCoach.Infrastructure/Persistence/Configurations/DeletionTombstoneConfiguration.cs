using InterviewCoach.Domain.Deletion;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class DeletionTombstoneConfiguration : IEntityTypeConfiguration<DeletionTombstone>
{
    public void Configure(EntityTypeBuilder<DeletionTombstone> builder)
    {
        builder.ToTable("deletion_tombstones");

        builder.HasKey(tombstone => tombstone.Id);
        builder.Property(tombstone => tombstone.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(tombstone => tombstone.EntityType).HasMaxLength(80);
        builder.Property(tombstone => tombstone.EntityId).HasMaxLength(160);
        builder.Property(tombstone => tombstone.DeletedAt).HasDefaultValueSql("now()");
        builder.Property(tombstone => tombstone.UserId);
        builder.Property(tombstone => tombstone.R2LedgerKey).HasColumnName("r2_ledger_key").HasColumnType("text");
        builder.HasIndex(tombstone => new { tombstone.EntityType, tombstone.EntityId }).IsUnique();
    }
}
