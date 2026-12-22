using System.Text.Json.Nodes;
using InterviewCoach.Domain.AnswerCoach;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class AnswerCoachMigrationTests(ApiFactory factory) : IAsyncLifetime
{
    private const string ValidEvaluation =
        "{\"dimensions\":[{\"key\":\"technical_accuracy\",\"displayName\":\"Technical Accuracy\",\"score\":8,\"assessed\":true,\"evidence\":\"Evidence.\"}],"
        + "\"strengths\":[\"Strong.\"],\"weaknesses\":[\"Weak.\"],\"improvedAnswer\":\"Better.\"}";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM answer_coach_evaluations;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM answer_coach_evaluations;", Ct);
    }

    [Fact]
    public async Task Table_has_expected_columns_defaults_checks_indexes_and_delete_rules()
    {
        await using var db = factory.CreateDbContext();

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || data_type || ':' || is_nullable
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'answer_coach_evaluations'
            """).ToListAsync(Ct);
        Assert.Equal(
            [
                "answer:character varying:NO",
                "answer_id:uuid:NO",
                "competency_display_name:character varying:NO",
                "competency_key:character varying:NO",
                "created_at:timestamp with time zone:NO",
                "evaluated_at:timestamp with time zone:NO",
                "evaluation:jsonb:NO",
                "id:uuid:NO",
                "judged_level:character varying:NO",
                "model_id:character varying:NO",
                "profile_key:character varying:NO",
                "profile_version:integer:NO",
                "prompt_version:character varying:NO",
                "question:character varying:NO",
                "source:character varying:NO",
                "source_item_id:character varying:NO",
                "target_level:character varying:NO",
                "updated_at:timestamp with time zone:NO",
                "user_id:uuid:NO",
            ],
            columns.Order(StringComparer.Ordinal));

        var lengths = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || COALESCE(character_maximum_length::text, '')
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'answer_coach_evaluations'
            """).ToListAsync(Ct);
        var lengthByKey = lengths.ToDictionary(value => value.Split(':')[0], value => value);
        foreach (var (column, length) in new (string Column, string Length)[]
                 {
                     ("source", "30"),
                     ("profile_key", "80"),
                     ("source_item_id", "200"),
                     ("competency_key", "120"),
                     ("competency_display_name", "200"),
                     ("question", "2000"),
                     ("target_level", "20"),
                     ("judged_level", "20"),
                     ("answer", "2000"),
                     ("model_id", "120"),
                     ("prompt_version", "40"),
                 })
        {
            Assert.Equal($"{column}:{length}", lengthByKey[column]);
        }

        var defaults = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || COALESCE(column_default, '')
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'answer_coach_evaluations'
            """).ToListAsync(Ct);
        var defaultsByKey = defaults.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains("gen_random_uuid()", defaultsByKey["id"]);
        foreach (var noDefault in new[]
                 {
                     "user_id", "source", "profile_key", "profile_version", "source_item_id",
                     "competency_key", "competency_display_name", "question", "target_level",
                     "judged_level", "answer", "answer_id", "evaluation", "model_id",
                     "prompt_version", "evaluated_at", "created_at", "updated_at",
                 })
        {
            Assert.EndsWith(":", defaultsByKey[noDefault]);
        }

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT conname || ':' || pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname IN (
                'ck_answer_coach_evaluations_source',
                'ck_answer_coach_evaluations_target_level',
                'ck_answer_coach_evaluations_judged_level')
            """).ToListAsync(Ct);
        var checksByKey = checks.ToDictionary(value => value.Split(':')[0], value => value);
        var sourceCheck = checksByKey["ck_answer_coach_evaluations_source"];
        Assert.Contains("'prep_bank'", sourceCheck);
        Assert.Contains("'interview_drill'", sourceCheck);
        var targetCheck = checksByKey["ck_answer_coach_evaluations_target_level"];
        foreach (var level in new[] { "junior", "mid", "senior", "architect", "ai_assessed" })
        {
            Assert.Contains($"'{level}'", targetCheck);
        }

        var judgedCheck = checksByKey["ck_answer_coach_evaluations_judged_level"];
        foreach (var level in new[] { "junior", "mid", "senior", "architect" })
        {
            Assert.Contains($"'{level}'", judgedCheck);
        }

        Assert.DoesNotContain("'ai_assessed'", judgedCheck);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexname || ':' || indexdef FROM pg_indexes
            WHERE tablename = 'answer_coach_evaluations'
            """).ToListAsync(Ct);
        var indexesByKey = indexes.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains(
            "UNIQUE",
            indexesByKey["ux_answer_coach_evaluations_user_source_profile_item"],
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            "(user_id, source, profile_key, source_item_id)",
            indexesByKey["ux_answer_coach_evaluations_user_source_profile_item"]);
        Assert.Contains("ix_answer_coach_evaluations_user_id", indexesByKey.Keys);

        var fks = await db.Database.SqlQuery<string>($"""
            SELECT tc.table_name || '->' || ccu.table_name || ':' || rc.delete_rule
            FROM information_schema.referential_constraints rc
            JOIN information_schema.table_constraints tc
              ON tc.constraint_name = rc.constraint_name AND tc.constraint_schema = rc.constraint_schema
            JOIN information_schema.constraint_column_usage ccu
              ON ccu.constraint_name = tc.constraint_name AND ccu.constraint_schema = tc.constraint_schema
            WHERE tc.table_name = 'answer_coach_evaluations'
            """).ToListAsync(Ct);
        Assert.Equal(["answer_coach_evaluations->users:CASCADE"], fks);
    }

    [Fact]
    public async Task Round_trip_persists_and_loads_evaluation()
    {
        var id = Guid.NewGuid();
        var answerId = Guid.NewGuid();
        var seededAt = new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.AnswerCoachEvaluations.Add(new AnswerCoachEvaluation
            {
                Id = id,
                Source = "prep_bank",
                ProfileKey = "dotnet-backend-engineer",
                ProfileVersion = 3,
                SourceItemId = "dotnet-backend-engineer:dotnet.csharp-type-system:junior:1",
                CompetencyKey = "dotnet.csharp-type-system",
                CompetencyDisplayName = "C# Type System",
                Question = "Explain boxing and unboxing.",
                TargetLevel = "junior",
                JudgedLevel = "junior",
                Answer = "Boxing wraps a value type on the heap.",
                AnswerId = answerId,
                Evaluation = ValidEvaluation,
                ModelId = "test-reasoning",
                PromptVersion = "answer-eval-6",
                EvaluatedAt = seededAt.AddMinutes(1),
                CreatedAt = seededAt,
                UpdatedAt = seededAt.AddMinutes(1),
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            var row = await db.AnswerCoachEvaluations.SingleAsync(Ct);
            Assert.Equal(id, row.Id);
            Assert.Equal(AppDbContext.LegacyOwnerId, row.UserId);
            Assert.Equal("prep_bank", row.Source);
            Assert.Equal("dotnet-backend-engineer", row.ProfileKey);
            Assert.Equal(3, row.ProfileVersion);
            Assert.Equal("dotnet-backend-engineer:dotnet.csharp-type-system:junior:1", row.SourceItemId);
            Assert.Equal("dotnet.csharp-type-system", row.CompetencyKey);
            Assert.Equal("C# Type System", row.CompetencyDisplayName);
            Assert.Equal("Explain boxing and unboxing.", row.Question);
            Assert.Equal("junior", row.TargetLevel);
            Assert.Equal("junior", row.JudgedLevel);
            Assert.Equal("Boxing wraps a value type on the heap.", row.Answer);
            Assert.Equal(answerId, row.AnswerId);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(ValidEvaluation), JsonNode.Parse(row.Evaluation)));
            Assert.Equal("test-reasoning", row.ModelId);
            Assert.Equal("answer-eval-6", row.PromptVersion);
            Assert.Equal(seededAt.AddMinutes(1), row.EvaluatedAt);
            Assert.Equal(seededAt, row.CreatedAt);
            Assert.Equal(seededAt.AddMinutes(1), row.UpdatedAt);
        }
    }

    [Fact]
    public async Task Check_constraints_reject_invalid_levels_and_source()
    {
        var cases = new (string Source, string TargetLevel, string JudgedLevel)[]
        {
            ("unknown", "junior", "junior"),
            ("prep_bank", "expert", "junior"),
            ("prep_bank", "junior", "ai_assessed"),
        };
        foreach (var (source, targetLevel, judgedLevel) in cases)
        {
            await using var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId);
            db.AnswerCoachEvaluations.Add(Row(
                Guid.NewGuid(),
                source,
                targetLevel,
                judgedLevel,
                Guid.NewGuid().ToString("N")));
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
    }

    [Fact]
    public async Task Unique_index_rejects_duplicate_user_source_profile_item()
    {
        var now = new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.AnswerCoachEvaluations.Add(Row(Guid.NewGuid(), "prep_bank", "junior", "junior", "same"));
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.AnswerCoachEvaluations.Add(Row(Guid.NewGuid(), "prep_bank", "junior", "junior", "same"));
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23505", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
    }

    private static AnswerCoachEvaluation Row(
        Guid id,
        string source,
        string targetLevel,
        string judgedLevel,
        string suffix)
    {
        var now = new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
        return new AnswerCoachEvaluation
        {
            Id = id,
            Source = source,
            ProfileKey = "dotnet-backend-engineer",
            ProfileVersion = 3,
            SourceItemId = $"item-{suffix}",
            CompetencyKey = "dotnet.csharp-type-system",
            CompetencyDisplayName = "C# Type System",
            Question = "Question?",
            TargetLevel = targetLevel,
            JudgedLevel = judgedLevel,
            Answer = "Answer.",
            AnswerId = Guid.NewGuid(),
            Evaluation = ValidEvaluation,
            ModelId = "test-reasoning",
            PromptVersion = "answer-eval-6",
            EvaluatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }
}
