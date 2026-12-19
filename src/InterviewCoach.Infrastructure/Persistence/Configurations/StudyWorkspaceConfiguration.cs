using InterviewCoach.Domain.CareerProfiles;
using InterviewCoach.Domain.Study;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class StudyWorkspaceConfiguration : IEntityTypeConfiguration<StudyWorkspace>
{
    public void Configure(EntityTypeBuilder<StudyWorkspace> builder)
    {
        builder.ToTable("study_workspaces");
        builder.HasKey(workspace => workspace.Id);
        builder.Property(workspace => workspace.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(workspace => workspace.Topic).HasMaxLength(200);
        builder.Property(workspace => workspace.MissionMarkdown).HasColumnType("text");
        builder.Property(workspace => workspace.NotesMarkdown).HasColumnType("text");
        builder.Property(workspace => workspace.CompetencyKey).HasMaxLength(120);
        builder.HasIndex(workspace => workspace.CareerProfileId)
            .HasDatabaseName("ix_study_workspaces_career_profile_id");
        builder.HasOne<CareerProfile>()
            .WithMany()
            .HasForeignKey(workspace => workspace.CareerProfileId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
