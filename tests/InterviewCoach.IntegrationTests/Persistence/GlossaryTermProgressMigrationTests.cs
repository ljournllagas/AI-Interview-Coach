using InterviewCoach.Application.Progress;
using InterviewCoach.Domain.Glossary;
using InterviewCoach.Domain.Progress;
using InterviewCoach.Infrastructure.Persistence;
using InterviewCoach.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace InterviewCoach.IntegrationTests.Persistence;

[Collection("api")]
public sealed class GlossaryTermProgressMigrationTests(ApiFactory factory) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM glossary_term_progress;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = factory.CreateDbContext();
        await db.Database.ExecuteSqlAsync($"DELETE FROM glossary_term_progress;", Ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
    }

    [Fact]
    public async Task Table_has_expected_columns_defaults_checks_indexes_and_delete_rules()
    {
        await using var db = factory.CreateDbContext();

        var columns = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || data_type || ':' || is_nullable
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'glossary_term_progress'
            """).ToListAsync(Ct);
        Assert.Equal(
            [
                "created_at:timestamp with time zone:NO",
                "id:uuid:NO",
                "rated_at:timestamp with time zone:YES",
                "rating:character varying:YES",
                "saved:boolean:NO",
                "term_id:character varying:NO",
                "updated_at:timestamp with time zone:NO",
                "user_id:uuid:NO",
            ],
            columns.Order(StringComparer.Ordinal));

        var deficits = await db.Database.SqlQuery<string>($"""
            SELECT column_name || ':' || COALESCE(column_default, '')
            FROM information_schema.columns
            WHERE table_schema = 'public' AND table_name = 'glossary_term_progress'
            """).ToListAsync(Ct);
        var defaultsByKey = deficits.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains("gen_random_uuid()", defaultsByKey["id"]);
        Assert.Contains("false", defaultsByKey["saved"], StringComparison.OrdinalIgnoreCase);
        foreach (var noDefault in new[] { "user_id", "term_id", "rating", "rated_at", "created_at", "updated_at" })
        {
            Assert.EndsWith(":", defaultsByKey[noDefault]);
        }

        var checks = await db.Database.SqlQuery<string>($"""
            SELECT conname || ':' || pg_get_constraintdef(oid)
            FROM pg_constraint
            WHERE conname IN ('ck_glossary_term_progress_rating', 'ck_glossary_term_progress_rating_timestamp')
            """).ToListAsync(Ct);
        var checksByKey = checks.ToDictionary(value => value.Split(':')[0], value => value);
        var ratingCheck = checksByKey["ck_glossary_term_progress_rating"];
        Assert.Contains("'needs-practice'", ratingCheck);
        Assert.Contains("'got-it'", ratingCheck);
        Assert.Contains("rating IS NULL", ratingCheck);
        var timestampCheck = checksByKey["ck_glossary_term_progress_rating_timestamp"];
        Assert.Contains("rating IS NULL", timestampCheck);
        Assert.Contains("rated_at IS NULL", timestampCheck);

        var indexes = await db.Database.SqlQuery<string>($"""
            SELECT indexname || ':' || indexdef FROM pg_indexes
            WHERE tablename = 'glossary_term_progress'
            """).ToListAsync(Ct);
        var indexesByKey = indexes.ToDictionary(value => value.Split(':')[0], value => value);
        Assert.Contains("UNIQUE", indexesByKey["ux_glossary_term_progress_user_term"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("(user_id, term_id)", indexesByKey["ux_glossary_term_progress_user_term"]);
        Assert.Contains("ix_glossary_term_progress_user_id", indexesByKey.Keys);

        var fks = await db.Database.SqlQuery<string>($"""
            SELECT tc.table_name || '->' || ccu.table_name || ':' || rc.delete_rule
            FROM information_schema.referential_constraints rc
            JOIN information_schema.table_constraints tc
              ON tc.constraint_name = rc.constraint_name AND tc.constraint_schema = rc.constraint_schema
            JOIN information_schema.constraint_column_usage ccu
              ON ccu.constraint_name = tc.constraint_name AND ccu.constraint_schema = tc.constraint_schema
            WHERE tc.table_name = 'glossary_term_progress'
            """).ToListAsync(Ct);
        Assert.Equal(["glossary_term_progress->users:CASCADE"], fks);
    }

    [Fact]
    public async Task Round_trip_persists_and_loads_progress()
    {
        var id = Guid.NewGuid();
        var seededAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.GlossaryTermProgresses.Add(new GlossaryTermProgress
            {
                Id = id,
                TermId = "async-await",
                Rating = GlossaryTermRatings.NeedsPractice,
                RatedAt = seededAt.AddMinutes(1),
                Saved = true,
                CreatedAt = seededAt,
                UpdatedAt = seededAt.AddMinutes(2),
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            var row = await db.GlossaryTermProgresses.SingleAsync(Ct);
            Assert.Equal(id, row.Id);
            Assert.Equal("async-await", row.TermId);
            Assert.Equal(GlossaryTermRatings.NeedsPractice, row.Rating);
            Assert.Equal(seededAt.AddMinutes(1), row.RatedAt);
            Assert.True(row.Saved);
            Assert.Equal(seededAt, row.CreatedAt);
            Assert.Equal(seededAt.AddMinutes(2), row.UpdatedAt);
        }
    }

    [Fact]
    public async Task Check_constraint_rejects_an_unknown_rating()
    {
        await using var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId);
        db.GlossaryTermProgresses.Add(new GlossaryTermProgress
        {
            Id = Guid.NewGuid(),
            TermId = "async-await",
            Rating = "solid",
            RatedAt = DateTimeOffset.UtcNow,
            Saved = false,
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
                     (GlossaryTermRatings.GotIt, null),
                     (null, now),
                 })
        {
            await using var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId);
            db.GlossaryTermProgresses.Add(new GlossaryTermProgress
            {
                Id = Guid.NewGuid(),
                TermId = $"term-{Guid.NewGuid():N}",
                Rating = rating,
                RatedAt = ratedAt,
                Saved = false,
                CreatedAt = now,
                UpdatedAt = now,
            });

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }

        await using var pairedDb = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId);
        pairedDb.GlossaryTermProgresses.Add(new GlossaryTermProgress
        {
            Id = Guid.NewGuid(),
            TermId = "paired-1",
            Rating = GlossaryTermRatings.GotIt,
            RatedAt = now,
            Saved = false,
            CreatedAt = now,
            UpdatedAt = now,
        });
        pairedDb.GlossaryTermProgresses.Add(new GlossaryTermProgress
        {
            Id = Guid.NewGuid(),
            TermId = "paired-2",
            Rating = null,
            RatedAt = null,
            Saved = true,
            CreatedAt = now,
            UpdatedAt = now,
        });
        await pairedDb.SaveChangesAsync(Ct);

        Assert.Equal(2, await pairedDb.GlossaryTermProgresses.CountAsync(Ct));
    }

    [Fact]
    public async Task Unique_index_rejects_duplicate_user_and_term()
    {
        var seededAt = new DateTimeOffset(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.GlossaryTermProgresses.Add(new GlossaryTermProgress
            {
                Id = Guid.NewGuid(),
                TermId = "async-await",
                Rating = GlossaryTermRatings.GotIt,
                RatedAt = seededAt,
                Saved = true,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.GlossaryTermProgresses.Add(new GlossaryTermProgress
            {
                Id = Guid.NewGuid(),
                TermId = "async-await",
                Rating = GlossaryTermRatings.NeedsPractice,
                RatedAt = seededAt,
                Saved = false,
                CreatedAt = seededAt,
                UpdatedAt = seededAt,
            });

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23505", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }
    }

    [Fact]
    public async Task Widened_review_source_check_accepts_glossary_and_rejects_invalid_values()
    {
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = "glossary",
                ItemKey = "async-await",
                CompletedAt = DateTimeOffset.UtcNow,
                NextReviewAt = DateTimeOffset.UtcNow.AddDays(2),
            });
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId))
        {
            db.ReviewCompletions.Add(new ReviewCompletion
            {
                Id = Guid.NewGuid(),
                Source = "unknown_source",
                ItemKey = "async-await",
                CompletedAt = DateTimeOffset.UtcNow,
                NextReviewAt = DateTimeOffset.UtcNow.AddDays(2),
            });

            var exception = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));
            Assert.Equal("23514", Assert.IsType<PostgresException>(exception.InnerException).SqlState);
        }

        await using var modelDb = factory.CreateDbContext();
        var model = modelDb.GetService<IDesignTimeModel>().Model;
        var entity = model.FindEntityType(typeof(ReviewCompletion));
        Assert.NotNull(entity);
        var check = entity!.GetCheckConstraints()
            .Single(constraint => constraint.Name == "ck_review_completions_source");
        Assert.Contains("'glossary'", check.Sql);
        Assert.Contains("'explain_back'", check.Sql);
    }

    [Fact]
    public async Task Down_migration_removes_glossary_completions_restores_source_check_and_drops_table()
    {
        const string glossaryMigration = "20261222003230_AddGlossaryTermProgress";
        var connectionString = await factory.CreateIsolatedDatabaseAsync();
        string previousMigration;
        string latestMigration;
        await using (var db = factory.CreateDbContext(connectionString))
        {
            var migrations = db.Database.GetMigrations().ToList();
            var glossaryIndex = migrations.IndexOf(glossaryMigration);
            Assert.True(glossaryIndex > 0);
            previousMigration = migrations[glossaryIndex - 1];
            latestMigration = migrations[^1];
        }

        var now = new DateTimeOffset(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);
        var glossaryCompletionId = Guid.NewGuid();
        var drillCompletionId = Guid.NewGuid();
        await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId, connectionString))
        {
            db.ReviewCompletions.AddRange(
                new ReviewCompletion
                {
                    Id = glossaryCompletionId,
                    Source = "glossary",
                    ItemKey = "async-await",
                    CompletedAt = now,
                    NextReviewAt = now.AddDays(2),
                },
                new ReviewCompletion
                {
                    Id = drillCompletionId,
                    Source = "drill",
                    ItemKey = "ai-engineer:ai-rag-retrieval-quality",
                    CompletedAt = now,
                    NextReviewAt = now.AddDays(2),
                });
            db.GlossaryTermProgresses.Add(new GlossaryTermProgress
            {
                Id = Guid.NewGuid(),
                TermId = "async-await",
                Rating = GlossaryTermRatings.NeedsPractice,
                RatedAt = now,
                Saved = true,
                CreatedAt = now,
                UpdatedAt = now,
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
                var glossaryRows = await db.Database
                    .SqlQuery<Guid>($"SELECT id FROM review_completions WHERE id = {glossaryCompletionId}")
                    .ToListAsync(Ct);
                Assert.Empty(glossaryRows);
                var drillRows = await db.Database
                    .SqlQuery<Guid>($"SELECT id FROM review_completions WHERE id = {drillCompletionId}")
                    .ToListAsync(Ct);
                Assert.Equal(new[] { drillCompletionId }, drillRows);
                var tables = await db.Database
                    .SqlQuery<string>(
                        $"SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'glossary_term_progress'")
                    .ToListAsync(Ct);
                Assert.Empty(tables);
                var checks = await db.Database
                    .SqlQuery<string>(
                        $"SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'ck_review_completions_source'")
                    .ToListAsync(Ct);
                var check = Assert.Single(checks);
                Assert.DoesNotContain("'glossary'", check, StringComparison.Ordinal);
                Assert.Contains("'learning_plan'", check, StringComparison.Ordinal);
                Assert.Contains("'prep_bank'", check, StringComparison.Ordinal);
            }

            await using (var db = factory.CreateDbContextForUser(AppDbContext.LegacyOwnerId, connectionString))
            {
                db.ReviewCompletions.Add(new ReviewCompletion
                {
                    Id = Guid.NewGuid(),
                    Source = "glossary",
                    ItemKey = "second-term",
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
                await db.Database.ExecuteSqlAsync($"DELETE FROM glossary_term_progress;", Ct);
                await db.Database.ExecuteSqlAsync($"DELETE FROM review_completions;", Ct);
            }
        }

        await using (var restored = factory.CreateDbContext(connectionString))
        {
            var tables = await restored.Database
                .SqlQuery<string>(
                    $"SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' AND table_name = 'glossary_term_progress'")
                .ToListAsync(Ct);
            Assert.Single(tables);
            var checks = await restored.Database
                .SqlQuery<string>(
                    $"SELECT pg_get_constraintdef(oid) FROM pg_constraint WHERE conname = 'ck_review_completions_source'")
                .ToListAsync(Ct);
            Assert.Contains("'glossary'", Assert.Single(checks), StringComparison.Ordinal);
            var history = await restored.Database
                .SqlQuery<string>(
                    $"SELECT migration_id FROM \"__EFMigrationsHistory\" ORDER BY migration_id DESC LIMIT 1")
                .ToListAsync(Ct);
            Assert.Equal(latestMigration, Assert.Single(history));
        }
    }
}
