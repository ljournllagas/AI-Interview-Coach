using InterviewCoach.Domain.Certificates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class CertificateConfiguration : IEntityTypeConfiguration<Certificate>
{
    // The unique key for one certificate per track is raw SQL in the migration, because it uses coalesce.
    public void Configure(EntityTypeBuilder<Certificate> builder)
    {
        builder.ToTable("certificates", table =>
        {
            table.HasCheckConstraint("ck_certificates_kind", "kind IN ('coding_track', 'practice_interview', 'knowledge_check')");
            table.HasCheckConstraint(
                "ck_certificates_target_level",
                "(kind = 'practice_interview') = (target_level IS NOT NULL)");
        });
        builder.HasKey(certificate => certificate.Id);
        builder.Property(certificate => certificate.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(certificate => certificate.Kind).HasMaxLength(30);
        builder.Property(certificate => certificate.CareerProfileKey).HasMaxLength(80);
        builder.Property(certificate => certificate.TargetLevel).HasMaxLength(20);
        builder.Property(certificate => certificate.HolderName).HasMaxLength(60);
        builder.Property(certificate => certificate.Code).HasMaxLength(19);
        builder.Property(certificate => certificate.Facts).HasColumnType("jsonb");
        builder.HasIndex(certificate => certificate.Code).IsUnique().HasDatabaseName("ux_certificates_code");
    }
}
