using InterviewCoach.Domain.Study;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class StudyLessonConfiguration : IEntityTypeConfiguration<StudyLesson>
{
    public void Configure(EntityTypeBuilder<StudyLesson> builder)
    {
        builder.ToTable("study_lessons", table =>
            table.HasCheckConstraint("ck_study_lessons_lesson_number", "lesson_number >= 1"));
        builder.HasKey(lesson => lesson.Id);
        builder.Property(lesson => lesson.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(lesson => lesson.Title).HasMaxLength(200);
        builder.Property(lesson => lesson.MissionTie).HasMaxLength(500);
        builder.Property(lesson => lesson.OneWin).HasMaxLength(500);
        builder.Property(lesson => lesson.BodyMarkdown).HasColumnType("text");
        builder.Property(lesson => lesson.Citations).HasColumnType("jsonb");
        builder.Property(lesson => lesson.FollowUpReminder).HasMaxLength(500);
        builder.Property(lesson => lesson.Quiz).HasColumnType("jsonb");
        builder.Property(lesson => lesson.ExplainBack).HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb");
        builder.Property(lesson => lesson.PromptVersion).HasMaxLength(40);
        builder.Property(lesson => lesson.ModelId).HasMaxLength(120);
        builder.Property(lesson => lesson.InputHash).HasColumnType("char(64)").HasMaxLength(64).IsFixedLength();
        builder.HasIndex(lesson => lesson.StudyWorkspaceId)
            .HasDatabaseName("ix_study_lessons_workspace_id");
        builder.HasIndex(lesson => new { lesson.StudyWorkspaceId, lesson.LessonNumber })
            .IsUnique()
            .HasDatabaseName("ux_study_lessons_workspace_number");
        builder.HasIndex(lesson => lesson.PrimaryResourceId)
            .HasDatabaseName("ix_study_lessons_primary_resource_id");
        builder.HasOne<StudyWorkspace>()
            .WithMany()
            .HasForeignKey(lesson => lesson.StudyWorkspaceId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<StudyResource>()
            .WithMany()
            .HasForeignKey(lesson => lesson.PrimaryResourceId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
