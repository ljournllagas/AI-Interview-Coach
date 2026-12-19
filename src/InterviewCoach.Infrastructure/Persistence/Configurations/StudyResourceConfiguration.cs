using InterviewCoach.Domain.Study;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class StudyResourceConfiguration : IEntityTypeConfiguration<StudyResource>
{
    public void Configure(EntityTypeBuilder<StudyResource> builder)
    {
        builder.ToTable("study_resources", table =>
            table.HasCheckConstraint(
                "ck_study_resources_kind",
                "kind IN ('knowledge','community')"));
        builder.HasKey(resource => resource.Id);
        builder.Property(resource => resource.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(resource => resource.Kind).HasMaxLength(20);
        builder.Property(resource => resource.Title).HasMaxLength(200);
        builder.Property(resource => resource.Url).HasMaxLength(2000);
        builder.Property(resource => resource.Notes).HasColumnType("text");
        builder.HasIndex(resource => resource.StudyWorkspaceId)
            .HasDatabaseName("ix_study_resources_workspace_id");
        builder.HasOne<StudyWorkspace>()
            .WithMany()
            .HasForeignKey(resource => resource.StudyWorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
