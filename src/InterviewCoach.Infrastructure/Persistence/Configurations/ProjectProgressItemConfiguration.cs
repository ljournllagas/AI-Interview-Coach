using InterviewCoach.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class ProjectProgressItemConfiguration : IEntityTypeConfiguration<ProjectProgressItem>
{
    public void Configure(EntityTypeBuilder<ProjectProgressItem> builder)
    {
        builder.ToTable("project_progress_items", table =>
        {
            table.HasCheckConstraint("ck_project_progress_items_kind", "kind IN ('check', 'answer')");
            table.HasCheckConstraint("ck_project_progress_items_answer", "(kind = 'answer') = (answer_text IS NOT NULL)");
        });
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(item => item.ProjectKey).HasMaxLength(80);
        builder.Property(item => item.ItemId).HasMaxLength(40);
        builder.Property(item => item.Kind).HasMaxLength(10);
        builder.Property(item => item.AnswerText).HasMaxLength(2000);
        builder.HasIndex(item => new { item.UserId, item.ProjectKey, item.ItemId })
            .IsUnique()
            .HasDatabaseName("ux_project_progress_items_user_project_item");
    }
}
