using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class ReviewCompletionMigrationTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
    }

    [Fact]
    public async Task Table_has_expected_columns_check_indexes_and_delete_rules()
    {
        await using var db = factory.CreateDbContext();

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'review_completions'
            """).ToListAsync(Ct);
        Assert.Equal(
            [
                "completed_at",
                "id",
                "item_key",
                "next_review_at",
                "source",
                "step",
                "user_id",
            ],
            columns.Order(StringComparer.Ordinal));

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT conname || ':' || pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname = 'ck_review_completions_source'
            """).ToListAsync(Ct);
        var check = Assert.Single(checks);
        Assert.Contains("'learning_plan'", check);
        Assert.Contains("'quiz_miss'", check);
        Assert.Contains("'drill'", check);
        Assert.Contains("'prep_bank'", check);
        Assert.Contains("'glossary'", check);
        Assert.Contains("'explain_back'", check);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexname || ':' || indexdef FROM pg_indexes
            WHERE tablename = 'review_completions'
            """).ToListAsync(Ct);
        var indexesByKey = indexes.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains("UNIQUE", indexesByKey["ux_review_completions_user_source_item_key"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("(user_id, source, item_key)", indexesByKey["ux_review_completions_user_source_item_key"]);
        Assert.Contains("ix_review_completions_user_id", indexesByKey.Keys);

        var fks = await db.Database.SqlQuery<string>($"""
            SELECT tc.table_name || '->' || ccu.table_name || ':' || rc.delete_rule
            FROM information_schema.referential_constraints rc
            JOIN information_schema.table_constraints tc
              ON tc.constraint_name = rc.constraint_name AND tc.constraint_schema = rc.constraint_schema
            JOIN information_schema.constraint_column_usage ccu
              ON ccu.constraint_name = tc.constraint_name AND ccu.constraint_schema = tc.constraint_schema
            WHERE tc.table_name = 'review_completions'
            """).ToListAsync(Ct);
        Assert.Equal(["review_completions->users:CASCADE"], fks);
    }

    [Fact]
    public async Task Round_trip_persists_and_loads_a_review_completion()
    {
        var id = Guid.NewGuid();
        var completedAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        var nextReviewAt = completedAt.AddDays(2);
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = id,
                Source = ReviewQueueRules.SourceDrill,
                ItemKey = "ai-engineer:ai-rag-retrieval-quality",
                CompletedAt = completedAt,
                NextReviewAt = nextReviewAt,
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            var row = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal(id, row.Id);
            Assert.Equal(ReviewQueueRules.SourceDrill, row.Source);
            Assert.Equal("ai-engineer:ai-rag-retrieval-quality", row.ItemKey);
            Assert.Equal(completedAt, row.CompletedAt);
            Assert.Equal(nextReviewAt, row.NextReviewAt);
        }
    }

    [Fact]
    public async Task Prep_bank_source_is_accepted_and_round_trips()
    {
        var id = Guid.NewGuid();
        var completedAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        var nextReviewAt = completedAt.AddDays(2);
        const string itemKey = "dotnet-backend-engineer:dotnet.async-concurrency:junior:1";
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = id,
                Source = "prep_bank",
                ItemKey = itemKey,
                CompletedAt = completedAt,
                NextReviewAt = nextReviewAt,
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            var row = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal(id, row.Id);
            Assert.Equal("prep_bank", row.Source);
            Assert.Equal(itemKey, row.ItemKey);
            Assert.Equal(completedAt, row.CompletedAt);
            Assert.Equal(nextReviewAt, row.NextReviewAt);
        }
    }

    [Fact]
    public async Task Glossary_source_is_accepted_and_round_trips()
    {
        var id = Guid.NewGuid();
        var completedAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        var nextReviewAt = completedAt.AddDays(2);
        const string itemKey = "async-await";
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = id,
                Source = "glossary",
                ItemKey = itemKey,
                CompletedAt = completedAt,
                NextReviewAt = nextReviewAt,
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            var row = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal(id, row.Id);
            Assert.Equal("glossary", row.Source);
            Assert.Equal(itemKey, row.ItemKey);
            Assert.Equal(completedAt, row.CompletedAt);
            Assert.Equal(nextReviewAt, row.NextReviewAt);
        }
    }

    [Fact]
    public async Task Step_defaults_to_zero_for_rows_written_without_it_and_rejects_out_of_range_steps()
    {
        var id = Guid.NewGuid();
        var userId = AppDbContext.LegacyOwnerId;
        var completedAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        var nextReviewAt = completedAt.AddDays(2);
        await using (var db = factory.CreateDbContextForUser(userId))
        {
            await db.Database.ExecuteSqlAsync($"""
                INSERT INTO review_completions (id, user_id, source, item_key, completed_at, next_review_at)
                VALUES ({id}, {userId}, 'drill', 'ai-engineer:ai-rag-retrieval-quality', {completedAt}, {nextReviewAt})
                """, Ct);
        }

        await using (var db = factory.CreateDbContextForUser(userId))
        {
            var row = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal(id, row.Id);
            Assert.Equal(0, row.Step);
            Assert.Equal(nextReviewAt, row.NextReviewAt);
            row.Step = 4;
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(userId))
        {
            var row = await db.ReviewCompletions.SingleAsync(Ct);
            Assert.Equal(4, row.Step);
            row.Step = 5;
            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
    }

    [Fact]
    public async Task Check_constraint_rejects_an_unknown_source()
    {
        await using var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId);
        db.ReviewCompletions.Add(new ReviewCompletion
        {
            Id = Guid.NewGuid(),
            Source = "study_miss",
            ItemKey = "a:b",
            CompletedAt = DateTimeOffset.UtcNow,
            NextReviewAt = DateTimeOffset.UtcNow.AddDays(2),
        });

        var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
        Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
    }

    [Fact]
    public async Task Unique_index_rejects_duplicate_user_source_and_item_key()
    {
        var completedAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        var itemKey = Guid.NewGuid().ToString("D");
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = ReviewQueueRules.SourceLearningPlan,
                ItemKey = itemKey,
                CompletedAt = completedAt,
                NextReviewAt = completedAt.AddDays(1),
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = ReviewQueueRules.SourceLearningPlan,
                ItemKey = itemKey,
                CompletedAt = completedAt.AddDays(1),
                NextReviewAt = completedAt.AddDays(2),
            });

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23505", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
    }
}
