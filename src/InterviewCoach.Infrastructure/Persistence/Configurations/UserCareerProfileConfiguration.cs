using InterviewCoach.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

public sealed class UserCareerProfileConfiguration : IEntityTypeConfiguration<UserCareerProfile>
{
    public void Configure(EntityTypeBuilder<UserCareerProfile> builder)
    {
        builder.ToTable("user_career_profiles");
        builder.HasKey(row => new { row.UserId, row.CareerProfileId });
        builder.HasIndex(row => row.UserId)
            .IsUnique()
            .HasFilter("is_primary")
            .HasDatabaseName("ux_user_career_profiles_primary");
        builder.HasOne<Domain.CareerProfiles.CareerProfile>()
            .WithMany()
            .HasForeignKey(row => row.CareerProfileId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
