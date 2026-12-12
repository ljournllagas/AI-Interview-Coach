using InterviewCoach.Domain.CareerProfiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class SkillCatalogEntryConfiguration : IEntityTypeConfiguration<SkillCatalogEntry>
{
    public void Configure(EntityTypeBuilder<SkillCatalogEntry> builder)
    {
        builder.ToTable("skill_catalog", table =>
        {
            table.HasCheckConstraint("ck_skill_catalog_origin", "origin IN ('predefined','ai_discovered','user_added')");
            table.HasCheckConstraint("ck_skill_catalog_status", "status IN ('active','merged','archived')");
        });

        builder.HasKey(skill => skill.Id);
        builder.Property(skill => skill.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(skill => skill.SkillKey).HasMaxLength(120);
        builder.HasIndex(skill => skill.SkillKey).IsUnique();
        builder.Property(skill => skill.DisplayName).HasMaxLength(160);
        builder.Property(skill => skill.Category).HasMaxLength(120);
        builder.Property(skill => skill.Origin).HasMaxLength(20);
        builder.Property(skill => skill.Status).HasMaxLength(20).HasDefaultValue("active");
    }
}
