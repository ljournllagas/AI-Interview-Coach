using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class VoiceMigrationTests(ApiFactory factory)
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;

    [Fact]
    public async Task Voice_sessions_have_table_columns_indexes_and_cascade()
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        var tables = await db.Database.SqlQuery<string>($"""
            SELECT table_name FROM information_schema.tables
            WHERE table_name = 'interview_transcript_segments'
            """).ToListAsync(Ct);
        Assert.Single(tables);

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name FROM information_schema.columns
            WHERE (table_name = 'interviews' AND column_name IN
                    ('voice_prompt_version','live_model_id','voice_next_competency','voice_summary'))
               OR (table_name = 'app_settings' AND column_name IN
                    ('voice_consent_at','voice_consent_version','voice_consent_withdrawn_at'))
               OR (table_name = 'interview_transcript_segments' AND column_name IN
                    ('segment_id','turn_index','direction','sequence','is_final'))
            """).ToListAsync(Ct);
        Assert.Equal(12, columns.Count);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexname FROM pg_indexes
            WHERE tablename = 'interview_transcript_segments'
              AND indexname IN ('ux_interview_transcript_segments_interview_segment',
                                'ix_interview_transcript_segments_lookup')
            """).ToListAsync(Ct);
        Assert.Equal(2, indexes.Count);

        // Cascade: deleting the interview deletes its segments.
        await db.Database.ExecuteSqlRawAsync("DELETE FROM interview_turns; DELETE FROM interviews;", Ct);
        var profileId = Guid.Parse("0a1b2c3d-0000-0000-0000-000000000021");
        var versionId = Guid.Parse("1b2c3d4e-0000-0000-0000-000000000021");
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO career_profiles (id, profile_key, display_name, description, lifecycle_status, current_version_number, created_at, updated_at)
            VALUES ('0a1b2c3d-0000-0000-0000-000000000021', 'voice-migration-profile', 'P', 'A', 'active', 1, now(), now());
            INSERT INTO career_profile_versions (id, career_profile_id, version_number, status, display_name, description, question_blueprint, rubric_definition, rubric_version, coding_capabilities, content_hash, published_at, created_at)
            VALUES ('1b2c3d4e-0000-0000-0000-000000000021', '0a1b2c3d-0000-0000-0000-000000000021', 1, 'published', 'P', 'A', '{{}}', '{{}}', 'r1', '[]', 'a', now(), now());
            """, [], Ct);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO interviews (user_id, id, career_profile_key, career_profile_id, career_profile_version_id,
                profile_version_number, rubric_version, mode, channel, target_level, starting_level,
                target_role_title, duration_limit_minutes, plan, last_checkpoint_at, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', {profileId}, 'voice-migration-profile', {profileId}, {versionId}, 1, 'r1',
                'interview', 'voice', 'mid', 'mid', 'Engineer', 30, 'null'::jsonb, now(), now(), now())
            """, Ct);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO interview_transcript_segments (user_id, id, interview_id, segment_id, turn_index, direction, sequence, text, is_final, created_at, updated_at)
            VALUES ('00000000-0000-0000-0000-000000000001', gen_random_uuid(), {profileId}, gen_random_uuid(), 1, 'output', 1, 'Hello', true, now(), now())
            """, Ct);

        await db.Database.ExecuteSqlAsync($"DELETE FROM interviews WHERE id = {profileId}", Ct);

        var remaining = await db.Database.SqlQuery<int>($"""
            SELECT count(*)::int FROM interview_transcript_segments WHERE interview_id = {profileId}
            """).ToListAsync(Ct);
        Assert.Equal([0], remaining);
    }
}
