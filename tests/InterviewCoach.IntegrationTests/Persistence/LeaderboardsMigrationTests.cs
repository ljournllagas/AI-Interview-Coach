using InterviewCoach.Domain.Leaderboards;
using InterviewCoach.Domain.Users;
using InterviewCoach.IntegrationTests.Infrastructure;
using InterviewCoach.IntegrationTests.Interviews;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class LeaderboardsMigrationTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private static readonly string[] Tables =
    [
        "coding_solution_views",
        "leaderboard_members",
        "leaderboard_name_reports",
        "leaderboard_profile_visibility",
        "score_events",
    ];

    [Fact]
    public async Task Users_get_a_nullable_google_name()
    {
        await using var db = Factory.CreateDbContext();

        var column = await db.Database.SqlQuery<string>($"""
            SELECT is_nullable || ':' || character_maximum_length::text AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'users' AND column_name = 'google_name'
            """).ToListAsync(Ct);

        Assert.Equal(["YES:100"], column);
    }

    [Fact]
    public async Task Creates_the_five_tables()
    {
        await using var db = Factory.CreateDbContext();

        Assert.Equal(Tables, await ExistingTablesAsync(db.Database));
    }

    [Fact]
    public async Task Duplicate_score_event_source_throws()
    {
        var userId = await AddUserAsync();
        await using var db = Factory.CreateDbContextForUser(userId);
        db.ScoreEvents.Add(CodingPass());
        await db.SaveChangesAsync(Ct);

        db.ScoreEvents.Add(CodingPass());

        await AssertSqlStateAsync("23505", db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Coding_pass_with_interview_id_throws()
    {
        await using var db = Factory.CreateDbContextForUser(await AddUserAsync());
        var interview = await SeedInterviewAsync(db);
        var scoreEvent = CodingPass();
        scoreEvent.InterviewId = interview.Id;
        db.ScoreEvents.Add(scoreEvent);

        await AssertSqlStateAsync("23514", db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Interview_report_without_target_level_throws()
    {
        await using var db = Factory.CreateDbContextForUser(await AddUserAsync());
        var interview = await SeedInterviewAsync(db);
        var scoreEvent = InterviewReport(interview.Id);
        scoreEvent.TargetLevel = null;
        db.ScoreEvents.Add(scoreEvent);

        await AssertSqlStateAsync("23514", db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Zero_points_throws()
    {
        await using var db = Factory.CreateDbContextForUser(await AddUserAsync());
        var scoreEvent = CodingPass();
        scoreEvent.Points = 0;
        db.ScoreEvents.Add(scoreEvent);

        await AssertSqlStateAsync("23514", db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Nicknames_that_differ_only_in_case_throw()
    {
        await using (var db = Factory.CreateDbContextForUser(await AddUserAsync()))
        {
            db.LeaderboardMembers.Add(Member("Ada"));
            await db.SaveChangesAsync(Ct);
        }

        await using var other = Factory.CreateDbContextForUser(await AddUserAsync());
        other.LeaderboardMembers.Add(Member("ada"));

        await AssertSqlStateAsync("23505", other.SaveChangesAsync(Ct));
    }

    [Theory]
    [InlineData("generated_name", "ix_leaderboard_members_generated_name")]
    [InlineData("public_id", "ix_leaderboard_members_public_id")]
    [InlineData("name_option", "ck_leaderboard_members_name_option")]
    public async Task Member_constraints_reject_bad_rows(string field, string constraint)
    {
        var first = Member(null);
        await using (var db = Factory.CreateDbContextForUser(await AddUserAsync()))
        {
            db.LeaderboardMembers.Add(first);
            await db.SaveChangesAsync(Ct);
        }

        await using var other = Factory.CreateDbContextForUser(await AddUserAsync());
        var member = Member(null);
        if (field == "generated_name") member.GeneratedName = first.GeneratedName;
        if (field == "public_id") member.PublicId = first.PublicId;
        if (field == "name_option") member.NameOption = "other";
        other.LeaderboardMembers.Add(member);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => other.SaveChangesAsync(Ct));
        Assert.Equal(constraint, Assert.IsType<PostgresException>(exception.InnerException).ConstraintName);
    }

    [Fact]
    public async Task Unknown_score_source_throws()
    {
        await using var db = Factory.CreateDbContextForUser(await AddUserAsync());
        var scoreEvent = CodingPass();
        scoreEvent.Source = "kudos";
        db.ScoreEvents.Add(scoreEvent);

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        Assert.Equal("ck_score_events_source", Assert.IsType<PostgresException>(exception.InnerException).ConstraintName);
    }

    [Fact]
    public async Task Deleting_an_interview_deletes_its_score_event()
    {
        var userId = await AddUserAsync();
        await using var db = Factory.CreateDbContextForUser(userId);
        var interview = await SeedInterviewAsync(db);
        db.ScoreEvents.Add(InterviewReport(interview.Id));
        await db.SaveChangesAsync(Ct);

        await db.Database.ExecuteSqlAsync($"DELETE FROM interviews WHERE id = {interview.Id}", Ct);

        Assert.Equal(0, await db.ScoreEvents.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct));
    }

    [Fact]
    public async Task Deleting_a_user_deletes_rows_in_all_five_tables()
    {
        var userId = await AddUserAsync();
        var reportedId = await AddUserAsync();
        await using var db = Factory.CreateDbContextForUser(userId);
        db.LeaderboardMembers.Add(Member(null));
        db.LeaderboardProfileVisibility.Add(new LeaderboardProfileVisibility
        {
            CareerProfileKey = "ai-engineer",
            Visible = false,
        });
        db.ScoreEvents.Add(CodingPass());
        db.CodingSolutionOpens.Add(new CodingSolutionOpen
        {
            CareerProfileKey = "ai-engineer",
            ChallengeKey = "distinct-in-order",
            FirstViewedAt = DateTimeOffset.UtcNow,
        });
        db.LeaderboardNameReports.Add(new LeaderboardNameReport
        {
            ReportedUserId = reportedId,
            ReportedName = "Ada",
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(Ct);

        await db.Database.ExecuteSqlAsync($"DELETE FROM users WHERE id = {userId}", Ct);

        Assert.Equal(0, await db.LeaderboardMembers.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct));
        Assert.Equal(0, await db.LeaderboardProfileVisibility.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct));
        Assert.Equal(0, await db.ScoreEvents.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct));
        Assert.Equal(0, await db.CodingSolutionOpens.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct));
        Assert.Equal(0, await db.LeaderboardNameReports.IgnoreQueryFilters().CountAsync(row => row.UserId == userId, Ct));
    }

    [Fact]
    public async Task Deleting_a_reported_user_deletes_reports_about_them()
    {
        var reporterId = await AddUserAsync();
        var reportedId = await AddUserAsync();
        await using var db = Factory.CreateDbContextForUser(reporterId);
        db.LeaderboardNameReports.Add(new LeaderboardNameReport
        {
            ReportedUserId = reportedId,
            ReportedName = "Ada",
            CreatedAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync(Ct);

        await db.Database.ExecuteSqlAsync($"DELETE FROM users WHERE id = {reportedId}", Ct);

        Assert.Equal(0, await db.LeaderboardNameReports.IgnoreQueryFilters().CountAsync(row => row.UserId == reporterId, Ct));
    }

    [Fact]
    public async Task Score_event_for_another_users_interview_throws()
    {
        await using var owner = Factory.CreateDbContextForUser(await AddUserAsync());
        var interview = await SeedInterviewAsync(owner);
        await using var db = Factory.CreateDbContextForUser(await AddUserAsync());
        db.ScoreEvents.Add(InterviewReport(interview.Id));

        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Migrating_down_drops_the_five_tables_and_google_name()
    {
        var connectionString = await Factory.CreateIsolatedDatabaseAsync();
        await using var db = Factory.CreateDbContext(connectionString);

        await db.GetService<IMigrator>().MigrateAsync("20261223081353_AddWeakEvidenceReviewSources", Ct);

        Assert.Empty(await ExistingTablesAsync(db.Database));
        Assert.Equal(
            0,
            await db.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM information_schema.columns
                WHERE table_name = 'users' AND column_name = 'google_name'
                """).SingleAsync(Ct));
    }

    private static async Task<List<string>> ExistingTablesAsync(DatabaseFacade database)
    {
        var tables = await database.SqlQuery<string>($"""
            SELECT table_name AS "Value" FROM information_schema.tables
            WHERE table_schema = 'public' AND table_name = ANY({Tables})
            """).ToListAsync(Ct);
        return tables.Order(StringComparer.Ordinal).ToList();
    }

    private async Task<Guid> AddUserAsync()
    {
        await using var db = Factory.CreateDbContext();
        var now = DateTimeOffset.UtcNow;
        var user = new User { Id = Guid.NewGuid(), CreatedAt = now, UpdatedAt = now };
        db.Users.Add(user);
        await db.SaveChangesAsync(Ct);
        return user.Id;
    }

    private static ScoreEvent CodingPass() => new()
    {
        Id = Guid.NewGuid(),
        CareerProfileKey = "ai-engineer",
        Source = "coding_pass",
        SourceKey = "distinct-in-order",
        Points = 10,
        WeekStart = new DateOnly(2026, 12, 21),
        EarnedAt = DateTimeOffset.UtcNow,
    };

    private static ScoreEvent InterviewReport(Guid interviewId) => new()
    {
        Id = Guid.NewGuid(),
        CareerProfileKey = "ai-engineer",
        Source = "interview_report",
        SourceKey = interviewId.ToString(),
        InterviewId = interviewId,
        TargetLevel = "mid",
        Points = 75,
        WeekStart = new DateOnly(2026, 12, 21),
        EarnedAt = DateTimeOffset.UtcNow,
    };

    private static LeaderboardMember Member(string? nickname) => new()
    {
        PublicId = Guid.NewGuid(),
        NameOption = nickname is null ? "generated" : "nickname",
        GeneratedName = $"Learner {Guid.NewGuid():N}"[..20],
        Nickname = nickname,
        Visible = true,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    private static async Task AssertSqlStateAsync(string sqlState, Task<int> save)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => save);
        Assert.Equal(sqlState, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
    }
}
