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
public sealed class LeaderboardSocialMigrationTests(ApiFactory factory) : InterviewTestBase(factory)
{
    private static readonly string[] Tables =
    [
        "leaderboard_blocks",
        "leaderboard_follows",
        "leaderboard_kudos",
        "rival_challenges",
    ];

    [Fact]
    public async Task Creates_the_four_tables()
    {
        await using var db = Factory.CreateDbContext();

        Assert.Equal(Tables, await ExistingTablesAsync(db.Database));
    }

    [Fact]
    public async Task Duplicate_kudos_for_the_same_week_throws()
    {
        var giver = await AddUserAsync();
        var receiver = await AddUserAsync();
        await AddAsync(giver, Kudos(receiver));
        var nextWeek = Kudos(receiver);
        nextWeek.WeekStart = nextWeek.WeekStart.AddDays(7);
        await AddAsync(giver, nextWeek);
        var otherProfile = Kudos(receiver);
        otherProfile.CareerProfileKey = "software-architect";
        await AddAsync(giver, otherProfile);

        await AssertSqlStateAsync("23505", AddAsync(giver, Kudos(receiver)));
    }

    [Fact]
    public async Task Duplicate_challenge_for_the_same_pair_and_key_throws()
    {
        var sender = await AddUserAsync();
        var receiver = await AddUserAsync();
        await AddAsync(sender, Challenge(receiver));
        var otherKey = Challenge(receiver);
        otherKey.ChallengeKey = "another-challenge";
        await AddAsync(sender, otherKey);

        await AssertSqlStateAsync("23505", AddAsync(sender, Challenge(receiver)));
    }

    [Fact]
    public async Task Unknown_challenge_status_throws()
    {
        var sender = await AddUserAsync();
        var challenge = Challenge(await AddUserAsync());
        challenge.Status = "won";

        await AssertSqlStateAsync("23514", AddAsync(sender, challenge));
    }

    [Fact]
    public async Task Rival_bonus_score_event_without_interview_saves()
    {
        var userId = await AddUserAsync();

        await AddAsync(userId, RivalBonus());

        await using var db = Factory.CreateDbContext();
        var saved = await db.ScoreEvents.IgnoreQueryFilters().SingleAsync(row => row.UserId == userId, Ct);
        Assert.Equal("rival_bonus", saved.Source);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Deleting_either_user_deletes_the_rows_in_all_four_tables(bool deleteActor)
    {
        var actor = await AddUserAsync();
        var other = await AddUserAsync();
        await AddAsync(actor, Kudos(other));
        await AddAsync(actor, new LeaderboardFollow { FollowedUserId = other, CreatedAt = DateTimeOffset.UtcNow });
        await AddAsync(actor, new LeaderboardBlock { BlockedUserId = other, CreatedAt = DateTimeOffset.UtcNow });
        await AddAsync(actor, Challenge(other));
        var deleted = deleteActor ? actor : other;

        await using var db = Factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM users WHERE id = {deleted}", Ct);

        Assert.Equal(0, await db.LeaderboardKudos.IgnoreQueryFilters().CountAsync(row => row.UserId == actor, Ct));
        Assert.Equal(0, await db.LeaderboardFollows.IgnoreQueryFilters().CountAsync(row => row.UserId == actor, Ct));
        Assert.Equal(0, await db.LeaderboardBlocks.IgnoreQueryFilters().CountAsync(row => row.UserId == actor, Ct));
        Assert.Equal(0, await db.RivalChallenges.IgnoreQueryFilters().CountAsync(row => row.UserId == actor, Ct));
    }

    [Fact]
    public async Task Migrating_down_with_a_rival_bonus_row_succeeds()
    {
        var connectionString = await Factory.CreateIsolatedDatabaseAsync();
        await using var db = Factory.CreateDbContext(connectionString);
        var userId = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO users (id, created_at, updated_at) VALUES ({userId}, now(), now());
            INSERT INTO score_events (user_id, career_profile_key, source, source_key, points, week_start, earned_at)
            VALUES ({userId}, 'ai-engineer', 'rival_bonus', 'challenge-1', 5, DATE '2026-12-21', now()),
              ({userId}, 'ai-engineer', 'coding_pass', 'distinct-in-order', 10, DATE '2026-12-21', now());
            """,
            Ct);

        await db.GetService<IMigrator>().MigrateAsync("20261224094010_AddLeaderboards", Ct);

        Assert.Empty(await ExistingTablesAsync(db.Database));
        Assert.Equal(
            ["coding_pass"],
            await db.Database.SqlQuery<string>($"""SELECT source AS "Value" FROM score_events""").ToListAsync(Ct));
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

    // A new context each time, so that a duplicate key reaches the database.
    private async Task<int> AddAsync(Guid userId, object row)
    {
        await using var db = Factory.CreateDbContextForUser(userId);
        db.Add(row);
        return await db.SaveChangesAsync(Ct);
    }

    private static LeaderboardKudos Kudos(Guid receiver) => new()
    {
        ReceiverUserId = receiver,
        CareerProfileKey = "ai-engineer",
        WeekStart = new DateOnly(2026, 12, 21),
        CreatedAt = DateTimeOffset.UtcNow,
    };

    private static RivalChallenge Challenge(Guid receiver) => new()
    {
        Id = Guid.NewGuid(),
        ReceiverUserId = receiver,
        CareerProfileKey = "ai-engineer",
        ChallengeKey = "distinct-in-order",
        Status = "open",
        CreatedAt = DateTimeOffset.UtcNow,
        ExpiresAt = DateTimeOffset.UtcNow.AddDays(7),
    };

    private static ScoreEvent RivalBonus() => new()
    {
        Id = Guid.NewGuid(),
        CareerProfileKey = "ai-engineer",
        Source = "rival_bonus",
        SourceKey = Guid.NewGuid().ToString(),
        Points = 5,
        WeekStart = new DateOnly(2026, 12, 21),
        EarnedAt = DateTimeOffset.UtcNow,
    };

    private static async Task AssertSqlStateAsync(string sqlState, Task<int> save)
    {
        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => save);
        Assert.Equal(sqlState, Assert.IsType<PostgresException>(exception.InnerException).SqlState);
    }
}
