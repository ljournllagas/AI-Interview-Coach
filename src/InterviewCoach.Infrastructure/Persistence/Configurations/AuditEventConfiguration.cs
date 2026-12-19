using InterviewCoach.Domain.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("audit_events");

        builder.HasKey(auditEvent => auditEvent.Id);
        builder.Property(auditEvent => auditEvent.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(auditEvent => auditEvent.EventType).HasMaxLength(80);
        builder.Property(auditEvent => auditEvent.SubjectType).HasMaxLength(80);
        builder.Property(auditEvent => auditEvent.SubjectId).HasMaxLength(160);
        builder.Property(auditEvent => auditEvent.Metadata).HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb");
        builder.Property(auditEvent => auditEvent.UserId);
        builder.Property(auditEvent => auditEvent.CreatedAt).HasDefaultValueSql("now()");
        builder.HasIndex(auditEvent => auditEvent.CreatedAt)
            .IsDescending()
            .HasDatabaseName("ix_audit_events_created");
    }
}
