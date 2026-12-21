using InterviewCoach.Domain.PrepBank;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class PrepBankProgressMigrationTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM prep_bank_progress;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM prep_bank_progress;", Ct);
    }

    [Fact]
    public async Task Table_has_expected_columns_checks_indexes_and_delete_rules()
    {
        await using var db = factory.CreateDbContext();

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'prep_bank_progress'
            """).ToListAsync(Ct);
        Assert.Equal(
            [
                "answer_draft",
                "competency_key",
                "created_at",
                "id",
                "profile_key",
                "profile_version",
                "question_id",
                "rated_at",
                "rating",
                "saved",
                "updated_at",
                "user_id",
            ],
            columns.Order(StringComparer.Ordinal));

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT conname || ':' || pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname IN ('ck_prep_bank_progress_rating', 'ck_prep_bank_progress_rating_timestamp')
            """).ToListAsync(Ct);
        var checksByKey = checks.ToDictionary(value => value.Split(':')[0], value => value);
        var ratingCheck = checksByKey["ck_prep_bank_progress_rating"];
        Assert.Contains("'needs-practice'", ratingCheck);
        Assert.Contains("'got-it'", ratingCheck);
        Assert.Contains("rating IS NULL", ratingCheck);
        var timestampCheck = checksByKey["ck_prep_bank_progress_rating_timestamp"];
        Assert.Contains("rating IS NULL", timestampCheck);
        Assert.Contains("rated_at IS NULL", timestampCheck);
        Assert.Contains("rating IS NOT NULL", timestampCheck);
        Assert.Contains("rated_at IS NOT NULL", timestampCheck);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexname || ':' || indexdef FROM pg_indexes
            WHERE tablename = 'prep_bank_progress'
            """).ToListAsync(Ct);
        var indexesByKey = indexes.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains(
            "UNIQUE",
            indexesByKey["ux_prep_bank_progress_user_profile_question"],
            StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            "(user_id, profile_key, question_id)",
            indexesByKey["ux_prep_bank_progress_user_profile_question"]);
        Assert.Contains("ix_prep_bank_progress_user_id", indexesByKey.Keys);

        var fks = await db.Database.SqlQuery<string>($"""
            SELECT tc.table_name || '->' || ccu.table_name || ':' || rc.delete_rule
            FROM information_schema.referential_constraints rc
            JOIN information_schema.table_constraints tc
              ON tc.constraint_name = rc.constraint_name AND tc.constraint_schema = rc.constraint_schema
            JOIN information_schema.constraint_column_usage ccu
              ON ccu.constraint_name = tc.constraint_name AND ccu.constraint_schema = tc.constraint_schema
            WHERE tc.table_name = 'prep_bank_progress'
            """).ToListAsync(Ct);
        Assert.Equal(["prep_bank_progress->users:CASCADE"], fks);
    }

    [Fact]
    public async Task Round_trip_persists_and_loads_progress()
    {
        var id = Guid.NewGuid();
        var seededAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = id,
                ProfileKey = "dotnet-backend-engineer",
                ProfileVersion = 3,
                QuestionId = "dotnet-backend-engineer:dotnet.async-concurrency:junior:1",
                CompetencyKey = "dotnet.async-concurrency",
                Rating = PrepBankRatings.NeedsPractice,
                AnswerDraft = "Use a bounded queue.\nThen drain it.",
                Saved = true,
                RatedAt = seededAt.AddMinutes(1),
                CreatedAt = seededAt,
                UpdatedAt = seededAt.AddMinutes(2),
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            var row = await db.PrepBankProgress.SingleAsync(Ct);
            Assert.Equal(id, row.Id);
            Assert.Equal("dotnet-backend-engineer", row.ProfileKey);
            Assert.Equal(3, row.ProfileVersion);
            Assert.Equal("dotnet-backend-engineer:dotnet.async-concurrency:junior:1", row.QuestionId);
            Assert.Equal("dotnet.async-concurrency", row.CompetencyKey);
            Assert.Equal(PrepBankRatings.NeedsPractice, row.Rating);
            Assert.Equal("Use a bounded queue.\nThen drain it.", row.AnswerDraft);
            Assert.True(row.Saved);
            Assert.Equal(seededAt.AddMinutes(1), row.RatedAt);
            Assert.Equal(seededAt, row.CreatedAt);
            Assert.Equal(seededAt.AddMinutes(2), row.UpdatedAt);
        }
    }

    [Fact]
    public async Task Check_constraint_rejects_an_unknown_rating()
    {
        await using var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId);
        db.PrepBankProgress.Add(new PrepBankProgress
        {
            Id = Guid.NewGuid(),
            ProfileKey = "ai-engineer",
            ProfileVersion = 2,
            QuestionId = "ai-engineer:ai.llm-mechanics:junior:1",
            CompetencyKey = "ai.llm-mechanics",
            Rating = "amazing",
            Saved = false,
            RatedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
    }

    [Fact]
    public async Task Rating_timestamp_check_rejects_mismatched_pairs()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var (rating, ratedAt) in new (string?, DateTimeOffset?)[]
                 {
                     (PrepBankRatings.GotIt, null),
                     (null, now),
                 })
        {
            await using var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId);
            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = "ai-engineer",
                ProfileVersion = 2,
                QuestionId = $"ai-engineer:ai.llm-mechanics:junior:{Guid.NewGuid():N}",
                CompetencyKey = "ai.llm-mechanics",
                Rating = rating,
                Saved = false,
                RatedAt = ratedAt,
                CreatedAt = now,
                UpdatedAt = now,
            });

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }

        await using var pairedDb = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId);
        pairedDb.PrepBankProgress.Add(new PrepBankProgress
        {
            Id = Guid.NewGuid(),
            ProfileKey = "ai-engineer",
            ProfileVersion = 2,
            QuestionId = "ai-engineer:ai.llm-mechanics:junior:1",
            CompetencyKey = "ai.llm-mechanics",
            Rating = PrepBankRatings.GotIt,
            Saved = false,
            RatedAt = now,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await pairedDb.SaveChangesAsync(Ct);

        pairedDb.PrepBankProgress.Add(new PrepBankProgress
        {
            Id = Guid.NewGuid(),
            ProfileKey = "ai-engineer",
            ProfileVersion = 2,
            QuestionId = "ai-engineer:ai.llm-mechanics:junior:2",
            CompetencyKey = "ai.llm-mechanics",
            Rating = null,
            Saved = false,
            RatedAt = null,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await pairedDb.SaveChangesAsync(Ct);

        Assert.Equal(2, await pairedDb.PrepBankProgress.CountAsync(Ct));
    }

    [Fact]
    public async Task Unique_index_rejects_duplicate_user_profile_and_question()
    {
        var seededAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = "ai-engineer",
                ProfileVersion = 2,
                QuestionId = "ai-engineer:ai.llm-mechanics:junior:1",
                CompetencyKey = "ai.llm-mechanics",
                Rating = PrepBankRatings.GotIt,
                Saved = true,
                RatedAt = seededAt,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.PrepBankProgress.Add(new PrepBankProgress
            {
                Id = Guid.NewGuid(),
                ProfileKey = "ai-engineer",
                ProfileVersion = 2,
                QuestionId = "ai-engineer:ai.llm-mechanics:junior:1",
                CompetencyKey = "ai.llm-mechanics",
                Rating = PrepBankRatings.NeedsPractice,
                Saved = false,
                RatedAt = seededAt,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23505", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
    }
}
