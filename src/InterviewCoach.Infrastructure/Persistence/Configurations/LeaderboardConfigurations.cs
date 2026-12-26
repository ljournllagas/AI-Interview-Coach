using InterviewCoach.Domain.Interviews;
using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InterviewCoach.Infrastructure.Persistence.Configurations;

// The user_id column, its foreign key and the owner filter come from AppDbContext for every IUserOwned entity.
public sealed class LeaderboardMemberConfiguration : IEntityTypeConfiguration<LeaderboardMember>
{
    public void Configure(EntityTypeBuilder<LeaderboardMember> builder)
    {
        builder.ToTable("leaderboard_members", table => table.HasCheckConstraint(
            "ck_leaderboard_members_name_option",
            "name_option IN ('generated','nickname','google_name','email')"));
        builder.HasKey(member => member.UserId);
        builder.Property(member => member.NameOption).HasMaxLength(20);
        builder.Property(member => member.GeneratedName).HasMaxLength(24);
        builder.Property(member => member.Nickname).HasMaxLength(24);
        builder.Property(member => member.Visible).HasDefaultValue(false).ValueGeneratedNever();
        builder.HasIndex(member => member.PublicId).IsUnique();
        builder.HasIndex(member => member.GeneratedName).IsUnique();
        // The unique index on lower(nickname) is raw SQL in the migration, because EF cannot model it.
    }
}

public sealed class LeaderboardProfileVisibilityConfiguration : IEntityTypeConfiguration<LeaderboardProfileVisibility>
{
    public void Configure(EntityTypeBuilder<LeaderboardProfileVisibility> builder)
    {
        builder.ToTable("leaderboard_profile_visibility");
        builder.HasKey(row => new { row.UserId, row.CareerProfileKey });
        builder.Property(row => row.CareerProfileKey).HasMaxLength(80);
    }
}

public sealed class ScoreEventConfiguration : IEntityTypeConfiguration<ScoreEvent>
{
    public void Configure(EntityTypeBuilder<ScoreEvent> builder)
    {
        builder.ToTable("score_events", table =>
        {
            table.HasCheckConstraint("ck_score_events_source", "source IN ('coding_pass','interview_report','rival_bonus')");
            table.HasCheckConstraint("ck_score_events_points", "points > 0");
            table.HasCheckConstraint(
                "ck_score_events_interview",
                "(source = 'interview_report' AND interview_id IS NOT NULL AND target_level IS NOT NULL)"
                + " OR (source <> 'interview_report' AND interview_id IS NULL AND target_level IS NULL)");
        });
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(row => row.CareerProfileKey).HasMaxLength(80);
        builder.Property(row => row.Source).HasMaxLength(20);
        builder.Property(row => row.SourceKey).HasMaxLength(200);
        builder.Property(row => row.TargetLevel).HasMaxLength(20);
        builder.HasIndex(row => new { row.UserId, row.CareerProfileKey, row.Source, row.SourceKey })
            .IsUnique()
            .HasDatabaseName("ux_score_events_source");
        builder.HasIndex(row => new { row.CareerProfileKey, row.WeekStart });
        builder.HasOne<Interview>()
            .WithMany()
            .HasForeignKey(row => row.InterviewId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CodingSolutionOpenConfiguration : IEntityTypeConfiguration<CodingSolutionOpen>
{
    public void Configure(EntityTypeBuilder<CodingSolutionOpen> builder)
    {
        builder.ToTable("coding_solution_views");
        builder.HasKey(row => new { row.UserId, row.CareerProfileKey, row.ChallengeKey });
        builder.Property(row => row.CareerProfileKey).HasMaxLength(80);
        builder.Property(row => row.ChallengeKey).HasMaxLength(80);
    }
}

public sealed class LeaderboardNameReportConfiguration : IEntityTypeConfiguration<LeaderboardNameReport>
{
    public void Configure(EntityTypeBuilder<LeaderboardNameReport> builder)
    {
        builder.ToTable("leaderboard_name_reports");
        builder.HasKey(row => new { row.UserId, row.ReportedUserId, row.ReportedName });
        builder.Property(row => row.UserId).HasColumnName("reporter_user_id");
        // A reported name can be a full email address.
        builder.Property(row => row.ReportedName).HasMaxLength(320);
        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(row => row.ReportedUserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LeaderboardKudosConfiguration : IEntityTypeConfiguration<LeaderboardKudos>
{
    public void Configure(EntityTypeBuilder<LeaderboardKudos> builder)
    {
        builder.ToTable("leaderboard_kudos");
        builder.HasKey(row => new { row.UserId, row.ReceiverUserId, row.CareerProfileKey, row.WeekStart });
        builder.Property(row => row.UserId).HasColumnName("giver_user_id");
        builder.Property(row => row.CareerProfileKey).HasMaxLength(80);
        builder.HasIndex(row => new { row.ReceiverUserId, row.CareerProfileKey, row.WeekStart });
        builder.HasIndex(row => new { row.UserId, row.CreatedAt });
        builder.HasOne<User>().WithMany().HasForeignKey(row => row.ReceiverUserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LeaderboardFollowConfiguration : IEntityTypeConfiguration<LeaderboardFollow>
{
    public void Configure(EntityTypeBuilder<LeaderboardFollow> builder)
    {
        builder.ToTable("leaderboard_follows");
        builder.HasKey(row => new { row.UserId, row.FollowedUserId });
        builder.Property(row => row.UserId).HasColumnName("follower_user_id");
        builder.HasOne<User>().WithMany().HasForeignKey(row => row.FollowedUserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class LeaderboardBlockConfiguration : IEntityTypeConfiguration<LeaderboardBlock>
{
    public void Configure(EntityTypeBuilder<LeaderboardBlock> builder)
    {
        builder.ToTable("leaderboard_blocks");
        builder.HasKey(row => new { row.UserId, row.BlockedUserId });
        builder.Property(row => row.UserId).HasColumnName("blocker_user_id");
        builder.HasIndex(row => row.BlockedUserId);
        builder.HasOne<User>().WithMany().HasForeignKey(row => row.BlockedUserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class RivalChallengeConfiguration : IEntityTypeConfiguration<RivalChallenge>
{
    public void Configure(EntityTypeBuilder<RivalChallenge> builder)
    {
        builder.ToTable("rival_challenges", table => table.HasCheckConstraint(
            "ck_rival_challenges_status",
            "status IN ('open','completed','declined','expired')"));
        builder.HasKey(row => row.Id);
        builder.Property(row => row.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(row => row.UserId).HasColumnName("sender_user_id");
        builder.Property(row => row.CareerProfileKey).HasMaxLength(80);
        builder.Property(row => row.ChallengeKey).HasMaxLength(80);
        builder.Property(row => row.Status).HasMaxLength(20);
        builder.HasIndex(row => new { row.UserId, row.ReceiverUserId, row.ChallengeKey })
            .IsUnique()
            .HasDatabaseName("ux_rival_challenges_once");
        builder.HasIndex(row => new { row.ReceiverUserId, row.Status });
        builder.HasOne<User>().WithMany().HasForeignKey(row => row.ReceiverUserId).OnDelete(DeleteBehavior.Cascade);
    }
}
