using InterviewCoach.Domain.CareerProfiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class CareerCompetencyConfiguration : IEntityTypeConfiguration<CareerCompetency>
{
    public void Configure(EntityTypeBuilder<CareerCompetency> builder)
    {
        builder.ToTable("career_competencies");

        builder.HasKey(competency => competency.Id);
        builder.Property(competency => competency.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(competency => competency.CompetencyKey).HasMaxLength(120);
        builder.HasIndex(competency => competency.CompetencyKey).IsUnique();
        builder.Property(competency => competency.DisplayName).HasMaxLength(160);
        builder.Property(competency => competency.Category).HasMaxLength(120);
    }
}
