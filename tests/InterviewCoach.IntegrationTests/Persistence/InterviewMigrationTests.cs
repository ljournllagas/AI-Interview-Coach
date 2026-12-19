using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class InterviewMigrationTests(ApiFactory factory)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Interviews_have_columns_indexes_checks_and_settings_defaults()
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name FROM information_schema.columns
            WHERE table_name = 'interviews' AND column_name IN
              ('status','paused_reason','career_profile_id','reservation_spend_baseline_php','last_seen_at','expired_at')
            """).ToListAsync(Ct);
        Assert.Equal(6, columns.Count);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexdef FROM pg_indexes
            WHERE tablename IN ('interviews','interview_turns')
              AND indexname IN ('ux_interviews_one_open','ix_interview_turns_interview_id_sequence','ix_interview_turns_interview_id_answer_id')
            """).ToListAsync(Ct);
        Assert.Equal(3, indexes.Count);
        Assert.Contains(indexes, def =>
            def.Contains("ux_interviews_one_open") &&
            def.Contains("WHERE") && def.Contains("'ready'") && def.Contains("'active'") &&
            def.Contains("'paused'") && def.Contains("'interrupted'"));

        var defaults = await db.Database.SqlQuery<string>($"""
            SELECT column_default FROM information_schema.columns
            WHERE table_name = 'app_settings' AND column_name IN ('monthly_budget_php','default_duration_minutes')
            """).ToListAsync(Ct);
        Assert.Contains(defaults, value => value.Contains("1000"));
        Assert.Contains(defaults, value => value.Contains("30"));
    }

    [Fact]
    public async Task Rejects_invalid_status_and_settings_values()
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM interview_turns; DELETE FROM interviews;", Ct);

        var interview = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO interviews (user_id, id, career_profile_key, career_profile_id, career_profile_version_id,
                profile_version_number, rubric_version, mode, channel, target_level, starting_level,
                target_role_title, duration_limit_minutes, plan, last_checkpoint_at, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', gen_random_uuid(), 'p', gen_random_uuid(), gen_random_uuid(), 1, 'r1',
                'interview', 'text', 'mid', 'bogus', 'Engineer', 30, 'null'::jsonb, now(), now(), now())
            """, [], Ct));
        Assert.Equal("23514", interview.SqlState);

        await using var db2 = factory.CreateDbContext();
        await using var tx2 = await db2.Database.BeginTransactionAsync(Ct);
        var settings = await Assert.ThrowsAsync<PostgresException>(() =>
            db2.Database.ExecuteSqlRawAsync(
                "UPDATE app_settings SET monthly_budget_php = 499 ", [], Ct));
        Assert.Equal("23514", settings.SqlState);
    }

    [Fact]
    public async Task Rejects_mismatched_profile_and_version_pair()
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        await db.Database.ExecuteSqlRawAsync(
            // Raw SQL braces are format tokens: '{{}}' becomes '{}' for jsonb.
            """
            INSERT INTO career_profiles (id, profile_key, display_name, description, lifecycle_status, current_version_number, created_at, updated_at)
            VALUES
              ('0a1b2c3d-0000-0000-0000-000000000011', 'test-migration-profile-a', 'Profile A', 'A', 'active', 1, now(), now()),
              ('0a1b2c3d-0000-0000-0000-000000000012', 'test-migration-profile-b', 'Profile B', 'B', 'active', 1, now(), now());

            INSERT INTO career_profile_versions (id, career_profile_id, version_number, status, display_name, description, question_blueprint, rubric_definition, rubric_version, coding_capabilities, content_hash, published_at, created_at)
            VALUES
              ('1b2c3d4e-0000-0000-0000-000000000011', '0a1b2c3d-0000-0000-0000-000000000011', 1, 'published', 'Profile A', 'A', '{{}}', '{{}}', 'r1', '[]', 'a', now(), now()),
              ('1b2c3d4e-0000-0000-0000-000000000012', '0a1b2c3d-0000-0000-0000-000000000012', 1, 'published', 'Profile B', 'B', '{{}}', '{{}}', 'r1', '[]', 'b', now(), now())
            """, [], Ct);

        var exception = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(
            """
            DELETE FROM interview_turns;
            DELETE FROM interviews;

            INSERT INTO interviews (user_id, id, career_profile_key, career_profile_id, career_profile_version_id,
                profile_version_number, rubric_version, mode, channel, target_level, starting_level,
                target_role_title, duration_limit_minutes, plan, last_checkpoint_at, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', gen_random_uuid(), 'test-migration-profile-a', '0a1b2c3d-0000-0000-0000-000000000011',
                '1b2c3d4e-0000-0000-0000-000000000012', 1, 'r1', 'interview', 'text', 'mid', 'mid',
                'Engineer', 30, '{{}}', now(), now(), now())
            """, [], Ct));

        Assert.Equal("23503", exception.SqlState);
    }
}

