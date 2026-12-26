using System.Text.Json.Nodes;
using InterviewCoach.Domain.AnswerCoach;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class AnswerCoachAttemptMigrationTests(ApiFactory factory)
{
    private const string Evaluation =
        "{\"dimensions\":[{\"key\":\"technical_accuracy\",\"displayName\":\"Technical Accuracy\",\"score\":8,\"assessed\":true,\"evidence\":\"Evidence.\"}],"
        + "\"strengths\":[],\"weaknesses\":[],\"improvedAnswer\":\"Better.\"}";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Migration_copies_the_latest_rows_as_first_tries_and_down_drops_the_table()
    {
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        string migration;
        string previous;
        await using (var db = factory.CreateDbContext(connectionString))
        {
            var migrations = db.Database.GetMigrations().ToList();
            migration = migrations.Single(name => name.EndsWith("_AddAnswerCoachAttempts", StringComparison.Ordinal));
            previous = migrations[migrations.IndexOf(migration) - 1];
            await db.GetService<IMigrator>().MigrateAsync(previous, Ct);
            Assert.Empty(await ColumnsAsync(db, "answer_coach_attempts"));
        }

        var at = new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId, connectionString))
        {
            db.AnswerCoachEvaluations.Add(new AnswerCoachEvaluation
            {
                Id = Guid.NewGuid(),
                Source = "interview_drill",
                ProfileKey = "ai-engineer",
                ProfileVersion = 3,
                SourceItemId = "ai-rag-retrieval-quality",
                CompetencyKey = "ai.retrieval-search",
                CompetencyDisplayName = "Retrieval",
                Question = "Question?",
                TargetLevel = "ai_assessed",
                JudgedLevel = "mid",
                Answer = "Old answer.",
                AnswerId = Guid.NewGuid(),
                Evaluation = Evaluation,
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-6",
                EvaluatedAt = at,
                CreatedAt = at,
                UpdatedAt = at,
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContext(connectionString))
        {
            await db.GetService<IMigrator>().MigrateAsync(migration, Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId, connectionString))
        {
            var attempt = await db.AnswerCoachAttempts.SingleAsync(Ct);
            Assert.NotEqual(Guid.Empty, attempt.Id);
            Assert.Equal(AppDbContext.LegacyOwnerId, attempt.UserId);
            Assert.Equal("interview_drill", attempt.Source);
            Assert.Equal("ai-engineer", attempt.ProfileKey);
            Assert.Equal("ai-rag-retrieval-quality", attempt.SourceItemId);
            Assert.Equal(3, attempt.ProfileVersion);
            Assert.Equal("ai_assessed", attempt.TargetLevel);
            Assert.Equal("mid", attempt.JudgedLevel);
            Assert.Equal("Old answer.", attempt.Answer);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Evaluation), JsonNode.Parse(attempt.Evaluation)));
            Assert.Null(attempt.WeightedScore);
            Assert.Equal("test-reasoning", attempt.ModelId);
            Assert.Equal("answer-eval-6", attempt.PromptVersion);
            Assert.Equal(at, attempt.EvaluatedAt);
        }

        await using (var db = factory.CreateDbContext(connectionString))
        {
            await db.GetService<IMigrator>().MigrateAsync(previous, Ct);
            Assert.Empty(await ColumnsAsync(db, "answer_coach_attempts"));
            Assert.NotEmpty(await ColumnsAsync(db, "answer_coach_evaluations"));
        }
    }

    [Fact]
    public async Task Table_matches_the_latest_row_types_checks_index_and_cascade()
    {
        await using var db = factory.CreateDbContext();

        var attempts = await ColumnsAsync(db, "answer_coach_attempts");
        Assert.Equal(
            [
                "answer", "evaluated_at", "evaluation", "id", "judged_level", "model_id", "profile_key",
                "profile_version", "prompt_version", "source", "source_item_id", "target_level", "user_id",
                "weighted_score",
            ],
            attempts.Select(column => column.Split(':')[0]));
        var latest = await ColumnsAsync(db, "answer_coach_evaluations");
        Assert.All(
            attempts.Where(column => !column.StartsWith("weighted_score:", StringComparison.Ordinal)),
            column => Assert.Contains(column, latest));
        Assert.Contains("weighted_score:numeric:YES::4,2", attempts);

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT replace(c.conname, t.relname, '') || ' ' || pg_get_constraintdef(c.oid) AS "Value"
            FROM pg_constraint c JOIN pg_class t ON t.oid = c.conrelid
            WHERE c.contype = 'c' AND t.relname = 'answer_coach_attempts'
            """).ToListAsync(Ct);
        var latestChecks = await db.Database.SqlQuery<string>($"""
            SELECT replace(c.conname, t.relname, '') || ' ' || pg_get_constraintdef(c.oid) AS "Value"
            FROM pg_constraint c JOIN pg_class t ON t.oid = c.conrelid
            WHERE c.contype = 'c' AND t.relname = 'answer_coach_evaluations'
            """).ToListAsync(Ct);
        Assert.Equal(3, checks.Count);
        Assert.Equal(latestChecks.Order(StringComparer.Ordinal), checks.Order(StringComparer.Ordinal));

        var index = await db.Database.SqlQuery<string>($"""
            SELECT indexdef AS "Value" FROM pg_indexes
            WHERE tablename = 'answer_coach_attempts' AND indexname = 'ix_answer_coach_attempts_user_item_evaluated_at'
            """).SingleAsync(Ct);
        Assert.Contains("(user_id, source, profile_key, source_item_id, evaluated_at DESC)", index);

        var deleteRule = await db.Database.SqlQuery<string>($"""
            SELECT pg_get_constraintdef(c.oid) AS "Value"
            FROM pg_constraint c JOIN pg_class t ON t.oid = c.conrelid
            WHERE c.contype = 'f' AND t.relname = 'answer_coach_attempts'
            """).SingleAsync(Ct);
        Assert.Contains("REFERENCES users(id) ON DELETE CASCADE", deleteRule);
    }

    private static async Task<List<string>> ColumnsAsync(AppDbContext db, string table) =>
        (await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || data_type || ':' || is_nullable || ':' ||
                COALESCE(character_maximum_length::text, '') || ':' ||
                CASE WHEN data_type = 'numeric' THEN numeric_precision || ',' || numeric_scale ELSE '' END AS "Value"
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = {table}
            """).ToListAsync(Ct)).Order(StringComparer.Ordinal).ToList();
}
