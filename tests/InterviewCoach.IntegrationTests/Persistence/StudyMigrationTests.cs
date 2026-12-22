using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class StudyMigrationTests(ApiFactory factory)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Study_tables_have_columns_checks_indexes_and_delete_rules()
    {
        await using var db = factory.CreateDbContext();

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT table_name || '.' || column_name
            FROM information_schema.columns
            WHERE table_name LIKE 'study_%'
            """).ToListAsync(Ct);
        Assert.Contains("study_workspaces.topic", columns);
        Assert.Contains("study_workspaces.mission_markdown", columns);
        Assert.Contains("study_workspaces.notes_markdown", columns);
        Assert.Contains("study_workspaces.career_profile_id", columns);
        Assert.Contains("study_workspaces.competency_key", columns);
        Assert.Contains("study_resources.kind", columns);
        Assert.Contains("study_resources.url", columns);
        Assert.Contains("study_lessons.lesson_number", columns);
        Assert.Contains("study_lessons.primary_resource_id", columns);
        Assert.Contains("study_lessons.citations", columns);
        Assert.Contains("study_lessons.quiz", columns);
        Assert.Contains("study_lessons.explain_back", columns);
        Assert.Contains("study_lessons.input_hash", columns);
        Assert.Contains("study_reference_docs.body_markdown", columns);
        Assert.Contains("study_learning_records.body_markdown", columns);
        Assert.Contains("study_quiz_attempts.correct_count", columns);
        Assert.Contains("study_quiz_attempts.total_count", columns);

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT conname || ':' || pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname IN (
              'ck_study_resources_kind','ck_study_lessons_lesson_number','ck_study_quiz_attempts_counts')
            """).ToListAsync(Ct);
        Assert.Equal(3, checks.Count);
        var checksByKey = checks.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains("'knowledge'", checksByKey["ck_study_resources_kind"]);
        Assert.Contains("'community'", checksByKey["ck_study_resources_kind"]);
        Assert.Contains("lesson_number >= 1", checksByKey["ck_study_lessons_lesson_number"]);
        Assert.Contains("total_count > 0", checksByKey["ck_study_quiz_attempts_counts"]);
        Assert.Contains("correct_count <= total_count", checksByKey["ck_study_quiz_attempts_counts"]);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexname || ':' || indexdef FROM pg_indexes
            WHERE tablename LIKE 'study_%'
            """).ToListAsync(Ct);
        var indexesByKey = indexes.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains("UNIQUE", indexesByKey["ux_study_lessons_workspace_number"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("(study_workspace_id, lesson_number)", indexesByKey["ux_study_lessons_workspace_number"]);
        Assert.Contains("(study_lesson_id, created_at DESC, id DESC)", indexesByKey["ix_study_quiz_attempts_lesson_created_at"]);
        Assert.Contains("ix_study_resources_workspace_id", indexesByKey.Keys);
        Assert.Contains("ix_study_lessons_workspace_id", indexesByKey.Keys);
        Assert.Contains("ix_study_lessons_primary_resource_id", indexesByKey.Keys);
        Assert.Contains("ix_study_reference_docs_workspace_id", indexesByKey.Keys);
        Assert.Contains("ix_study_learning_records_workspace_id", indexesByKey.Keys);
        Assert.Contains("ix_study_workspaces_career_profile_id", indexesByKey.Keys);

        var fks = await db.Database.SqlQuery<string>($"""
            SELECT tc.table_name || '->' || ccu.table_name || ':' || rc.delete_rule
            FROM information_schema.referential_constraints rc
            JOIN information_schema.table_constraints tc
              ON tc.constraint_name = rc.constraint_name AND tc.constraint_schema = rc.constraint_schema
            JOIN information_schema.constraint_column_usage ccu
              ON ccu.constraint_name = tc.constraint_name AND ccu.constraint_schema = tc.constraint_schema
            WHERE tc.table_name LIKE 'study_%'
            """).ToListAsync(Ct);
        Assert.Contains("study_workspaces->career_profiles:SET NULL", fks);
        Assert.Contains("study_resources->study_workspaces:CASCADE", fks);
        Assert.Contains("study_lessons->study_workspaces:CASCADE", fks);
        Assert.Contains("study_lessons->study_resources:SET NULL", fks);
        Assert.Contains("study_reference_docs->study_workspaces:CASCADE", fks);
        Assert.Contains("study_learning_records->study_workspaces:CASCADE", fks);
        Assert.Contains("study_quiz_attempts->study_lessons:CASCADE", fks);
    }

    [Fact]
    public async Task Study_explain_back_column_default_is_empty_json_array()
    {
        await using var db = factory.CreateDbContext();
        await using var tx = await db.Database.BeginTransactionAsync(Ct);

        var column = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || is_nullable || ':' || data_type || ':' || coalesce(column_default, '')
            FROM information_schema.columns
            WHERE table_name = 'study_lessons' AND column_name = 'explain_back'
            """).ToListAsync(Ct);
        var definition = Assert.Single(column);
        Assert.StartsWith("explain_back:NO:jsonb:", definition, StringComparison.Ordinal);
        Assert.Contains("'[]'::jsonb", definition, StringComparison.Ordinal);

        var workspaceId = Guid.NewGuid();
        var lessonId = Guid.NewGuid();
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO study_workspaces (id, user_id, topic, mission_markdown, notes_markdown, created_at, updated_at)
            VALUES ({0}, '00000000-0000-0000-0000-000000000001', 'topic', 'mission', '', now(), now())
            """,
            [workspaceId],
            Ct);
        await db.Database.ExecuteSqlRawAsync(
            """
            INSERT INTO study_lessons (id, user_id, study_workspace_id, lesson_number, title, mission_tie, one_win,
                body_markdown, citations, follow_up_reminder, quiz, prompt_version, model_id, input_hash,
                created_at, updated_at)
            VALUES ({0}, '00000000-0000-0000-0000-000000000001', {1}, 1, 'Title', 'Tie', 'Win', 'Body',
                '[]'::jsonb, 'Reminder', '[]'::jsonb, 'study-lesson-3', 'test-model', repeat('a', 64), now(), now())
            """,
            [lessonId, workspaceId],
            Ct);

        var stored = await db.Database.SqlQuery<string>($"""
            SELECT explain_back::text FROM study_lessons WHERE id = {lessonId}
            """).ToListAsync(Ct);
        Assert.Equal("[]", Assert.Single(stored));

        await tx.RollbackAsync(Ct);
    }
}
