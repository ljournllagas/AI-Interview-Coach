using InterviewCoach.Domain.Progress;
using InterviewCoach.Domain.Study;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class StudyExplainBackAttemptMigrationTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM study_explain_back_attempts;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM study_explain_back_attempts;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
    }

    [Fact]
    public async Task Table_has_expected_columns_checks_index_and_cascades()
    {
        await using var db = factory.CreateDbContext();

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'study_explain_back_attempts'
            """).ToListAsync(Ct);
        Assert.Equal(
            [
                "checked_count",
                "checked_key_points",
                "created_at",
                "explanation",
                "id",
                "key_point_count",
                "prompt_id",
                "study_lesson_id",
                "user_id",
            ],
            columns.Order(StringComparer.Ordinal));

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT conname || ':' || pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname IN (
                'ck_study_explain_back_attempts_counts',
                'ck_study_explain_back_attempts_explanation',
                'ck_review_completions_source')
            """).ToListAsync(Ct);
        var checksByKey = checks.ToDictionary(value => value.Split(':')[0], value => value);
        var countsCheck = checksByKey["ck_study_explain_back_attempts_counts"];
        Assert.Contains("key_point_count >= 2", countsCheck);
        Assert.Contains("key_point_count <= 5", countsCheck);
        Assert.Contains("checked_count <= key_point_count", countsCheck);
        Assert.Contains("char_length(explanation)", checksByKey["ck_study_explain_back_attempts_explanation"]);
        Assert.Contains("'explain_back'", checksByKey["ck_review_completions_source"]);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexname || ':' || indexdef FROM pg_indexes
            WHERE tablename = 'study_explain_back_attempts'
            """).ToListAsync(Ct);
        var indexesByKey = indexes.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains(
            "(study_lesson_id, prompt_id, created_at DESC, id DESC)",
            indexesByKey["ix_study_explain_back_attempts_lesson_prompt_created_at"]);
        Assert.Contains("ix_study_explain_back_attempts_user_id", indexesByKey.Keys);

        var fks = await db.Database.SqlQuery<string>($"""
            SELECT tc.table_name || '->' || ccu.table_name || ':' || rc.delete_rule
            FROM information_schema.referential_constraints rc
            JOIN information_schema.table_constraints tc
              ON tc.constraint_name = rc.constraint_name AND tc.constraint_schema = rc.constraint_schema
            JOIN information_schema.constraint_column_usage ccu
              ON ccu.constraint_name = tc.constraint_name AND ccu.constraint_schema = tc.constraint_schema
            WHERE tc.table_name = 'study_explain_back_attempts'
            """).ToListAsync(Ct);
        Assert.Equal(
            [
                "study_explain_back_attempts->study_lessons:CASCADE",
                "study_explain_back_attempts->users:CASCADE",
            ],
            fks.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Check_constraints_reject_bad_rows()
    {
        var workspaceId = Guid.NewGuid();
        var lessonId = Guid.NewGuid();
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.StudyWorkspaces.Add(new StudyWorkspace
            {
                Id = workspaceId,
                Topic = "Topic",
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            db.StudyLessons.Add(new StudyLesson
            {
                Id = lessonId,
                StudyWorkspaceId = workspaceId,
                LessonNumber = 1,
                Title = "Lesson",
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync(Ct);
        }

        foreach (var (keyPointCount, checkedCount, explanation) in new[]
                 {
                     (1, 0, "Valid text"),
                     (2, 3, "Valid text"),
                     (2, 0, ""),
                 })
        {
            await using var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId);
            db.StudyExplainBackAttempts.Add(new StudyExplainBackAttempt
            {
                Id = Guid.NewGuid(),
                StudyLessonId = lessonId,
                PromptId = "e1",
                Explanation = explanation,
                CheckedKeyPoints = "[]",
                CheckedCount = checkedCount,
                KeyPointCount = keyPointCount,
                CreatedAt = DateTimeOffset.UtcNow,
            });

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }

        await using (var cleanup = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            await cleanup.Database.ExecuteSqlAsync($"DELETE FROM study_explain_back_attempts;", Ct);
            await cleanup.Database.ExecuteSqlAsync($"DELETE FROM study_lessons WHERE id = {lessonId};", Ct);
            await cleanup.Database.ExecuteSqlAsync($"DELETE FROM study_workspaces WHERE id = {workspaceId};", Ct);
        }
    }

    [Fact]
    public async Task Down_migration_removes_explain_back_completions_restores_source_check_and_drops_table()
    {
        const string migrationName = "20261223063253_AddStudyExplainBackAttempts";
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        string previousMigration;
        string latestMigration;
        await using (var db = factory.CreateDbContext(connectionString))
        {
            var migrations = db.Database.GetMigrations().ToList();
            var migrationIndex = migrations.IndexOf(migrationName);
            Assert.True(migrationIndex > 0);
            previousMigration = migrations[migrationIndex - 1];
            latestMigration = migrations[^1];
        }

        var now = new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
        var lessonId = Guid.NewGuid();
        var explainBackCompletionId = Guid.NewGuid();
        var glossaryCompletionId = Guid.NewGuid();
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId, connectionString))
        {
            db.ReviewCompletions.AddRange(
                new ReviewCompletion
                {
                    Id = explainBackCompletionId,
                    Source = "explain_back",
                    ItemKey = $"{lessonId:D}:e1",
                    CompletedAt = now,
                    NextReviewAt = now.AddDays(2),
                },
                new ReviewCompletion
                {
                    Id = glossaryCompletionId,
                    Source = "glossary",
                    ItemKey = "async-await",
                    CompletedAt = now,
                    NextReviewAt = now.AddDays(2),
                });
            await db.SaveChangesAsync(Ct);
        }

        try
        {
            await using (var db = factory.CreateDbContext(connectionString))
            {
                var migrator = db.GetService<IMigrator>();
                await migrator.MigrateAsync(previousMigration, Ct);
            }

            await using (var db = factory.CreateDbContext(connectionString))
            {
                var explainBackRows = await db.Database
                    .SqlQuery<Guid>($"SELECT id FROM review_completions WHERE id = {explainBackCompletionId}")
                    .ToListAsync(Ct);
                Assert.Empty(explainBackRows);
                var glossaryRows = await db.Database
                    .SqlQuery<Guid>($"SELECT id FROM review_completions WHERE id = {glossaryCompletionId}")
                    .ToListAsync(Ct);
                Assert.Equal(new[] { glossaryCompletionId }, glossaryRows);
                var tables = await db.Database
                    .SqlQuery<string>(
                        $"SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'study_explain_back_attempts'")
                    .ToListAsync(Ct);
                Assert.Empty(tables);
                var checks = await db.Database
                    .SqlQuery<string>(
                        $"SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'ck_review_completions_source'")
                    .ToListAsync(Ct);
                var check = Assert.Single(checks);
                Assert.DoesNotContain("'explain_back'", check, StringComparison.Ordinal);
                Assert.Contains("'glossary'", check, StringComparison.Ordinal);
            }

            await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId, connectionString))
            {
                db.ReviewCompletions.Add(new ReviewCompletion
                {
                    Id = Guid.NewGuid(),
                    Source = "explain_back",
                    ItemKey = $"{Guid.NewGuid():D}:e1",
                    CompletedAt = now,
                    NextReviewAt = now.AddDays(2),
                });
                var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
                Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
            }
        }
        finally
        {
            await using (var db = factory.CreateDbContext(connectionString))
            {
                var migrator = db.GetService<IMigrator>();
                await migrator.MigrateAsync(latestMigration, Ct);
            }

            await using (var db = factory.CreateDbContext(connectionString))
            {
                await db.Database.ExecuteSqlAsync($"DELETE FROM study_explain_back_attempts;", Ct);
                await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
            }
        }
    }
}
