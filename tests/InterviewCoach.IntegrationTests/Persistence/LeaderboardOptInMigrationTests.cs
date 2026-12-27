using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class LeaderboardOptInMigrationTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Listed_members_choose_again_and_keep_their_name_points_and_social_rows()
    {
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        await using var db = factory.CreateDbContext(connectionString);
        var migrations = db.Database.GetMigrations().ToList();
        var migration = migrations.Single(name => name.EndsWith("_LeaderboardOptIn", StringComparison.Ordinal));
        await db.GetService<IMigrator>().MigrateAsync(migrations[migrations.IndexOf(migration) - 1], Ct);
        Assert.Equal("true", await VisibleDefaultAsync(db));
        var listed = Guid.NewGuid();
        var hidden = Guid.NewGuid();
        await SeedAsync(db, listed, hidden);
        var kept = await KeptRowsAsync(db);

        await db.GetService<IMigrator>().MigrateAsync(migration, Ct);

        Assert.Equal("false", await VisibleDefaultAsync(db));
        Assert.Equal("False:False:nickname:Ada L:Learner 1111", await MemberAsync(db, listed));
        // This member turned the switch off, so there is nothing to ask again.
        Assert.Equal("False:True:generated::Learner 2222", await MemberAsync(db, hidden));
        Assert.Equal(kept, await KeptRowsAsync(db));
        Assert.Equal(
            ["completed:true", "declined:true", "expired:true"],
            await db.Database.SqlQuery<string>($"""
                SELECT status || ':' || (resolved_at IS NOT NULL)::text AS "Value" FROM rival_challenges ORDER BY status
                """).ToListAsync(Ct));
    }

    private static Task<string> VisibleDefaultAsync(AppDbContext db) =>
        db.Database.SqlQuery<string>($"""
            SELECT column_default AS "Value" FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'leaderboard_members' AND column_name = 'visible'
            """).SingleAsync(Ct);

    private static async Task<string> MemberAsync(AppDbContext db, Guid userId)
    {
        var row = await db.LeaderboardMembers.IgnoreQueryFilters().AsNoTracking()
            .SingleAsync(member => member.UserId == userId, Ct);
        return $"{row.Visible}:{row.NoticeSeenAt is not null}:{row.NameOption}:{row.Nickname}:{row.GeneratedName}";
    }

    private static Task<string> KeptRowsAsync(AppDbContext db) =>
        db.Database.SqlQuery<string>($"""
            SELECT concat_ws('|',
              (SELECT string_agg(row_to_json(e)::text, ',' ORDER BY e.id) FROM score_events e),
              (SELECT string_agg(row_to_json(k)::text, ',') FROM leaderboard_kudos k),
              (SELECT string_agg(row_to_json(f)::text, ',') FROM leaderboard_follows f),
              (SELECT string_agg(row_to_json(b)::text, ',') FROM leaderboard_blocks b),
              (SELECT string_agg(row_to_json(v)::text, ',') FROM leaderboard_profile_visibility v)) AS "Value"
            """).SingleAsync(Ct);

    private static Task<int> SeedAsync(AppDbContext db, Guid listed, Guid hidden) =>
        db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO users (id, created_at, updated_at) VALUES ({listed}, now(), now()), ({hidden}, now(), now());
            INSERT INTO leaderboard_members
                (user_id, public_id, name_option, generated_name, nickname, visible, notice_seen_at, name_change_count,
                 blocked_nicknames, google_name_blocked, email_blocked, name_reset_pending, created_at, updated_at)
            VALUES
                ({listed}, gen_random_uuid(), 'nickname', 'Learner 1111', 'Ada L', TRUE, now(), 0,
                 ARRAY[]::text[], FALSE, FALSE, FALSE, now(), now()),
                ({hidden}, gen_random_uuid(), 'generated', 'Learner 2222', NULL, FALSE, now(), 0,
                 ARRAY[]::text[], FALSE, FALSE, FALSE, now(), now());
            INSERT INTO leaderboard_profile_visibility (user_id, career_profile_key, visible)
            VALUES ({listed}, 'ai-engineer', FALSE);
            INSERT INTO score_events (user_id, career_profile_key, source, source_key, points, week_start, earned_at)
            VALUES ({listed}, 'ai-engineer', 'coding_pass', 'distinct-in-order', 10, DATE '2026-12-21', now());
            INSERT INTO leaderboard_kudos (giver_user_id, receiver_user_id, career_profile_key, week_start, created_at)
            VALUES ({hidden}, {listed}, 'ai-engineer', DATE '2026-12-21', now());
            INSERT INTO leaderboard_follows (follower_user_id, followed_user_id, created_at)
            VALUES ({hidden}, {listed}, now());
            INSERT INTO leaderboard_blocks (blocker_user_id, blocked_user_id, created_at)
            VALUES ({listed}, {hidden}, now());
            INSERT INTO rival_challenges
                (sender_user_id, receiver_user_id, career_profile_key, challenge_key, status, created_at, expires_at, resolved_at)
            VALUES
                ({listed}, {hidden}, 'ai-engineer', 'one', 'open', now(), now() + interval '7 days', NULL),
                ({listed}, {hidden}, 'ai-engineer', 'two', 'completed', now(), now() + interval '7 days', now()),
                ({listed}, {hidden}, 'ai-engineer', 'three', 'declined', now(), now() + interval '7 days', now());
            """,
            Ct);
}
